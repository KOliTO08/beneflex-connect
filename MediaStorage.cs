using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;

namespace BeneflexConnect
{
    /// <summary>
    /// PROBLEM F: one central place for all photos, plans and videos.
    /// Every project has its own folder inside Settings.StoragePath:
    ///     StoragePath\Project_0003\IMG_2041.jpg
    /// If StoragePath is a OneDrive / SharePoint / NAS folder, every laptop, tablet and phone of the
    /// company sees the same files - nobody has to move photos from one device to another.
    ///
    /// PROBLEM D: builds a browser presentation (HTML) with large zoomable images and video.
    /// </summary>
    public static class MediaStorage
    {
        public static readonly string[] ImageExt = { ".jpg", ".jpeg", ".png", ".bmp", ".gif", ".webp", ".heic" };
        public static readonly string[] VideoExt = { ".mp4", ".webm", ".mov", ".m4v", ".avi", ".wmv" };
        public static readonly string[] PlanExt  = { ".pdf", ".dwg", ".dxf", ".skp" };
        public const long MaxFileSize = 2L * 1024 * 1024 * 1024;   // 2 GB per file

        private static readonly Dictionary<int, Image> thumbCache = new Dictionary<int, Image>();

        public static string Root
        {
            get
            {
                Directory.CreateDirectory(Database.Settings.StoragePath);
                return Database.Settings.StoragePath;
            }
        }

        public static string ProjectFolder(int projectId)
        {
            string dir = Path.Combine(Root, $"Project_{projectId:0000}");
            Directory.CreateDirectory(dir);
            return dir;
        }

        public static string FullPath(MediaFile m) => Path.Combine(ProjectFolder(m.ProjectId), m.StoredName);

        public static bool IsImage(string fileName) => ImageExt.Contains(Path.GetExtension(fileName).ToLowerInvariant());
        public static bool IsVideo(string fileName) => VideoExt.Contains(Path.GetExtension(fileName).ToLowerInvariant());
        public static bool IsSupported(string fileName) =>
            IsImage(fileName) || IsVideo(fileName) || PlanExt.Contains(Path.GetExtension(fileName).ToLowerInvariant());

        /// <summary>Guesses the kind from the extension and the file name ("plan", "render"...).</summary>
        public static MediaKind DetectKind(string fileName)
        {
            string name = Path.GetFileName(fileName).ToLowerInvariant();
            if (IsVideo(name)) return MediaKind.Video;
            if (PlanExt.Contains(Path.GetExtension(name)) || name.Contains("plan") || name.Contains("floor")) return MediaKind.Plan;
            if (name.Contains("render") || name.Contains("3d")) return MediaKind.Render;
            if (IsImage(name)) return MediaKind.Photo;
            return MediaKind.Document;
        }

        /// <summary>
        /// Copies files into the project folder and registers them in the database.
        /// Returns how many files were imported and a list of skipped files with the reason.
        /// </summary>
        public static (int imported, List<string> skipped) Import(int projectId, IEnumerable<string> paths)
        {
            var skipped = new List<string>();
            int imported = 0;
            string folder = ProjectFolder(projectId);

            foreach (string src in paths)
            {
                string name = Path.GetFileName(src);
                try
                {
                    if (!File.Exists(src)) { skipped.Add($"{name} - not found"); continue; }
                    if (!IsSupported(name)) { skipped.Add($"{name} - file type not supported"); continue; }
                    var info = new FileInfo(src);
                    if (info.Length > MaxFileSize) { skipped.Add($"{name} - larger than 2 GB"); continue; }

                    // the same file (name + size) must not be imported twice in one project
                    if (Database.Media.Any(m => m.ProjectId == projectId && m.OriginalName.Equals(name, StringComparison.OrdinalIgnoreCase) && m.SizeBytes == info.Length))
                    { skipped.Add($"{name} - already in this project"); continue; }

                    string stored = UniqueName(folder, name);
                    File.Copy(src, Path.Combine(folder, stored));

                    Database.Media.Add(new MediaFile
                    {
                        Id = Database.NextId(Database.Media, m => m.Id),
                        ProjectId = projectId,
                        StoredName = stored,
                        OriginalName = name,
                        Kind = DetectKind(name),
                        SizeBytes = info.Length,
                        UploadedByUserId = Database.CurrentUser?.Id ?? 0,
                        UploadedAt = DateTime.Now
                    });
                    imported++;
                }
                catch (Exception ex) { skipped.Add($"{name} - {ex.Message}"); }
            }

            if (imported > 0)
            {
                Database.SaveData();
                Database.Log($"Uploaded {imported} file(s) to project #{projectId}");
            }
            return (imported, skipped);
        }

        private static string UniqueName(string folder, string name)
        {
            string baseName = Path.GetFileNameWithoutExtension(name), ext = Path.GetExtension(name);
            string candidate = name;
            for (int i = 2; File.Exists(Path.Combine(folder, candidate)); i++)
                candidate = $"{baseName} ({i}){ext}";
            return candidate;
        }

        public static void Delete(MediaFile m)
        {
            try { if (File.Exists(FullPath(m))) File.Delete(FullPath(m)); } catch { /* file in use - remove the record anyway */ }
            if (thumbCache.Remove(m.Id, out var img)) img.Dispose();
            Database.Media.Remove(m);
            Database.SaveData();
            Database.Log($"Deleted file '{m.OriginalName}' from project #{m.ProjectId}");
        }

        /// <summary>Opens an image WITHOUT locking the file on disk.</summary>
        public static Image? LoadImage(string path)
        {
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                using var tmp = Image.FromStream(fs);
                return new Bitmap(tmp);
            }
            catch { return null; }
        }

        /// <summary>Small preview picture for the gallery (cached in memory).</summary>
        public static Image Thumbnail(MediaFile m, int w = 200, int h = 140)
        {
            if (thumbCache.TryGetValue(m.Id, out var cached)) return cached;

            var thumb = new Bitmap(w, h);
            using (var g = Graphics.FromImage(thumb))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.Clear(Color.FromArgb(31, 41, 55));

                Image? img = IsImage(m.StoredName) ? LoadImage(FullPath(m)) : null;
                if (img != null)
                {
                    // "cover" the tile, keep proportions
                    float scale = Math.Max((float)w / img.Width, (float)h / img.Height);
                    int dw = (int)(img.Width * scale), dh = (int)(img.Height * scale);
                    g.DrawImage(img, (w - dw) / 2, (h - dh) / 2, dw, dh);
                    img.Dispose();
                }
                else
                {
                    // placeholder for video / pdf / dwg
                    string icon = m.Kind == MediaKind.Video ? "▶" : "▤";
                    using var big = new Font("Segoe UI Symbol", 30f);
                    using var small = new Font("Segoe UI Semibold", 9f);
                    var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
                    g.DrawString(icon, big, Brushes.White, new RectangleF(0, 0, w, h - 24), sf);
                    g.DrawString(Path.GetExtension(m.StoredName).ToUpperInvariant().TrimStart('.') + (m.Kind == MediaKind.Video ? "  VIDEO" : "  FILE"),
                        small, Brushes.Gainsboro, new RectangleF(0, h - 40, w, 30), sf);
                }
            }
            thumbCache[m.Id] = thumb;
            return thumb;
        }

        /// <summary>Opens a file / folder / web page with the default Windows program.</summary>
        public static void OpenWithShell(string path)
        {
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
        }

        /// <summary>
        /// PROBLEM D: creates "presentation.html" in the project folder.
        /// The customer sees big images (click = full screen, zoom with the browser), the plans and
        /// the videos play directly in the browser with the HTML5 &lt;video&gt; player - no extra program.
        /// The same folder can be shared with the customer as a OneDrive / SharePoint link.
        /// </summary>
        public static string BuildPresentation(Project p)
        {
            string folder = ProjectFolder(p.Id);
            var client = Database.GetClient(p.ClientId);
            var architect = Database.GetUser(p.ArchitectId);
            var files = Database.Media.Where(m => m.ProjectId == p.Id && m.VisibleToClient).OrderBy(m => m.Kind).ThenBy(m => m.UploadedAt).ToList();

            static string E(string s) => WebUtility.HtmlEncode(s);
            static string U(string s) => Uri.EscapeDataString(s);

            var sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE html><html lang=\"en\"><head><meta charset=\"utf-8\">");
            sb.AppendLine("<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">");
            sb.AppendLine($"<title>{E(p.Name)} - Beneflex Architects</title><style>");
            sb.AppendLine("body{margin:0;font-family:Segoe UI,Arial,sans-serif;background:#f3f4f6;color:#111827}");
            sb.AppendLine("header{background:#b45309;color:#fff;padding:28px 40px}header h1{margin:0 0 6px;font-size:30px}");
            sb.AppendLine("main{max-width:1200px;margin:auto;padding:24px}h2{border-bottom:2px solid #f59e0b;padding-bottom:6px}");
            sb.AppendLine(".grid{display:grid;grid-template-columns:repeat(auto-fill,minmax(320px,1fr));gap:18px}");
            sb.AppendLine(".card{background:#fff;border-radius:10px;overflow:hidden;box-shadow:0 2px 8px #0002}");
            sb.AppendLine(".card img{width:100%;height:240px;object-fit:cover;cursor:zoom-in;display:block}");
            sb.AppendLine(".card video{width:100%;display:block;background:#000}.card p{margin:0;padding:10px 14px;font-size:14px}");
            sb.AppendLine("#big{display:none;position:fixed;inset:0;background:#000e;align-items:center;justify-content:center;z-index:9}");
            sb.AppendLine("#big img{max-width:100vw;max-height:100vh;cursor:zoom-out}a{color:#b45309}");
            sb.AppendLine("</style></head><body>");
            sb.AppendLine($"<header><h1>{E(p.Name)}</h1><div>{E(p.Address)}, {E(p.City)} &middot; stage: {E(Theme.StageName(p.Stage))}</div>");
            sb.AppendLine($"<div>Prepared for {E(client?.FullName ?? "")} by {E(architect?.FullName ?? "")} &middot; {DateTime.Now:dd MMM yyyy}</div></header><main>");

            foreach (var group in files.GroupBy(f => f.Kind))
            {
                sb.AppendLine($"<h2>{E(Theme.KindName(group.Key))}s</h2><div class=\"grid\">");
                foreach (var f in group)
                {
                    string src = U(f.StoredName);
                    string caption = E(string.IsNullOrWhiteSpace(f.Description) ? f.OriginalName : f.Description);
                    if (IsImage(f.StoredName))
                        sb.AppendLine($"<div class=\"card\"><img src=\"{src}\" alt=\"{caption}\" onclick=\"show(this.src)\"><p>{caption}</p></div>");
                    else if (IsVideo(f.StoredName))
                        sb.AppendLine($"<div class=\"card\"><video src=\"{src}\" controls preload=\"metadata\"></video><p>{caption}</p></div>");
                    else
                        sb.AppendLine($"<div class=\"card\"><p>&#128196; <a href=\"{src}\" target=\"_blank\">{caption}</a></p></div>");
                }
                sb.AppendLine("</div>");
            }
            if (files.Count == 0) sb.AppendLine("<p>No files have been shared yet.</p>");

            sb.AppendLine("</main><div id=\"big\" onclick=\"this.style.display='none'\"><img id=\"bigImg\" alt=\"\"></div>");
            sb.AppendLine("<script>function show(s){bigImg.src=s;big.style.display='flex';}</script></body></html>");

            string path = Path.Combine(folder, "presentation.html");
            File.WriteAllText(path, sb.ToString(), Encoding.UTF8);
            Database.Log($"Created customer presentation for project #{p.Id}");
            return path;
        }

        public static string SizeText(long bytes) =>
            bytes >= 1024 * 1024 ? $"{bytes / 1024d / 1024d:0.0} MB" : $"{Math.Max(1, bytes / 1024)} KB";
    }
}
