using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BeneflexConnect
{
    /// <summary>
    /// PROBLEM F (Sales representative): "we take a lot of photographs ... If we can upload them to somewhere
    /// that we can access easily ... we won't have to move photos from one program to another or one device to another."
    ///  - Upload files / import a whole camera SD card or phone folder / drag &amp; drop
    ///  - all files go to the shared project folder (OneDrive / SharePoint / NAS)
    ///  - thumbnails, filter by kind, description, "visible to customer"
    /// PROBLEM D: click a picture -> big zoomable viewer; videos play in the browser presentation.
    /// </summary>
    public class MediaGalleryForm : Form
    {
        private readonly Project project;
        private readonly FlowLayoutPanel tiles;
        private readonly ComboBox cmbKind;
        private readonly Label lblInfo;
        private List<MediaFile> shown = new List<MediaFile>();

        public MediaGalleryForm(Project p)
        {
            project = p;
            Text = $"Media - {p.Name}";
            Size = new Size(1180, 760);
            MinimumSize = new Size(900, 560);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Theme.Background;
            Font = Theme.Body;
            ShowInTaskbar = false;
            AllowDrop = true;

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 4, Margin = Padding.Empty };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 56));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 34));

            var client = Database.GetClient(p.ClientId);
            var header = Theme.CreateHeader(p.Name, $"{client?.FullName} · {p.Address}, {p.City} · architect {Database.UserName(p.ArchitectId)}", out _);

            var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(16, 10, 0, 0), Margin = Padding.Empty };
            var btnUpload = Theme.CreateButton("Upload files", Theme.Primary, 130, 38);
            var btnImport = Theme.CreateButton("Import camera / phone folder", Theme.Info, 240, 38);
            var btnPresent = Theme.CreateButton("Customer presentation", Theme.Warning, 200, 38);
            var btnFolder = Theme.CreateButton("Open folder", Theme.Neutral, 120, 38);
            bar.Controls.AddRange(new Control[] { btnUpload, btnImport, btnPresent, btnFolder });
            bar.Controls.Add(Theme.CreateFieldLabel("Show"));
            cmbKind = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 110, Font = Theme.Body, Margin = new Padding(0, 8, 0, 0) };
            cmbKind.Items.Add("All");
            foreach (var k in Enum.GetValues<MediaKind>()) cmbKind.Items.Add(k);
            cmbKind.SelectedIndex = 0;
            bar.Controls.Add(cmbKind);

            tiles = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoScroll = true, Padding = new Padding(16, 8, 8, 8), BackColor = Theme.Background, AllowDrop = true };

            lblInfo = new Label { Dock = DockStyle.Fill, Font = Theme.Small, ForeColor = Theme.TextMuted, Padding = new Padding(16, 8, 0, 0) };

            root.Controls.Add(header, 0, 0);
            root.Controls.Add(bar, 0, 1);
            root.Controls.Add(tiles, 0, 2);
            root.Controls.Add(lblInfo, 0, 3);
            Controls.Add(root);

            btnUpload.Click += (s, e) => Upload();
            btnImport.Click += (s, e) => ImportFolder();
            btnPresent.Click += (s, e) => MediaStorage.OpenWithShell(MediaStorage.BuildPresentation(project));
            btnFolder.Click += (s, e) => MediaStorage.OpenWithShell(MediaStorage.ProjectFolder(project.Id));
            cmbKind.SelectedIndexChanged += (s, e) => LoadTiles();

            // drag & drop from Explorer / camera / phone
            foreach (Control c in new Control[] { this, tiles })
            {
                c.DragEnter += (s, e) => e.Effect = e.Data?.GetDataPresent(DataFormats.FileDrop) == true ? DragDropEffects.Copy : DragDropEffects.None;
                c.DragDrop += (s, e) => { if (e.Data?.GetData(DataFormats.FileDrop) is string[] files) DoImport(files); };
            }

            LoadTiles();
        }

        private void LoadTiles()
        {
            tiles.SuspendLayout();
            foreach (Control c in tiles.Controls) c.Dispose();
            tiles.Controls.Clear();

            shown = Database.Media.Where(m => m.ProjectId == project.Id &&
                                              (cmbKind.SelectedIndex == 0 || m.Kind == (MediaKind)cmbKind.SelectedItem!))
                                  .OrderBy(m => m.Kind).ThenByDescending(m => m.UploadedAt).ToList();
            foreach (var m in shown) tiles.Controls.Add(CreateTile(m));

            if (shown.Count == 0)
                tiles.Controls.Add(new Label { Text = "No files yet. Click \"Upload files\" or drag photos, plans and videos here.", AutoSize = true, Font = Theme.Body, ForeColor = Theme.TextMuted, Margin = new Padding(4, 20, 0, 0) });
            tiles.ResumeLayout();

            var all = Database.Media.Where(m => m.ProjectId == project.Id).ToList();
            lblInfo.Text = $"{all.Count} file(s) · {MediaStorage.SizeText(all.Sum(m => m.SizeBytes))} · stored in {MediaStorage.ProjectFolder(project.Id)}";
        }

        private Control CreateTile(MediaFile m)
        {
            var card = Theme.CreateCard();
            card.Size = new Size(212, 214);
            card.Margin = new Padding(0, 0, 14, 14);
            card.Cursor = Cursors.Hand;

            var pic = new PictureBox { Image = MediaStorage.Thumbnail(m), Left = 6, Top = 6, Width = 200, Height = 140, SizeMode = PictureBoxSizeMode.Normal };
            var title = new Label { Text = string.IsNullOrWhiteSpace(m.Description) ? m.OriginalName : m.Description, Left = 6, Top = 150, Width = 200, Height = 20, Font = Theme.BodyBold, ForeColor = Theme.TextDark, AutoEllipsis = true };
            var meta = new Label
            {
                Text = $"{m.Kind} · {MediaStorage.SizeText(m.SizeBytes)} · {(m.VisibleToClient ? "customer can see" : "internal")}\n{Database.UserName(m.UploadedByUserId)}, {m.UploadedAt:dd MMM HH:mm}",
                Left = 6, Top = 172, Width = 200, Height = 36, Font = Theme.Small, ForeColor = Theme.TextMuted
            };
            card.Controls.AddRange(new Control[] { pic, title, meta });

            var menu = new ContextMenuStrip();
            menu.Items.Add("Open", null, (s, e) => Open(m));
            menu.Items.Add("Edit details", null, (s, e) => EditDetails(m));
            menu.Items.Add("Open with Windows", null, (s, e) => MediaStorage.OpenWithShell(MediaStorage.FullPath(m)));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Delete", null, (s, e) => Delete(m));

            foreach (Control c in new Control[] { card, pic, title, meta })
            {
                c.Click += (s, e) => Open(m);          // one tap is enough on a tablet
                c.ContextMenuStrip = menu;
            }
            return card;
        }

        private void Open(MediaFile m)
        {
            string path = MediaStorage.FullPath(m);
            if (!File.Exists(path))
            {
                MessageBox.Show("The file is missing from the shared folder (maybe it is still synchronising).", "Missing file", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (MediaStorage.IsImage(m.StoredName))
            {
                var images = shown.Where(x => MediaStorage.IsImage(x.StoredName)).ToList();
                using var v = new MediaViewerForm(images, images.IndexOf(m));
                v.ShowDialog(this);
            }
            else MediaStorage.OpenWithShell(path);   // video -> default player, PDF -> PDF reader, DWG -> CAD program
        }

        private void Upload()
        {
            using var dlg = new OpenFileDialog
            {
                Title = "Choose photos, plans or videos",
                Multiselect = true,
                Filter = "Photos, plans and video|" + string.Join(";", MediaStorage.ImageExt.Concat(MediaStorage.VideoExt).Concat(MediaStorage.PlanExt).Select(x => "*" + x)) + "|All files|*.*"
            };
            if (dlg.ShowDialog(this) == DialogResult.OK) DoImport(dlg.FileNames);
        }

        /// <summary>Takes every photo / video from a camera card or phone folder (also sub-folders, e.g. DCIM\100CANON).</summary>
        private void ImportFolder()
        {
            using var dlg = new FolderBrowserDialog { Description = "Choose the camera card / phone folder (e.g. E:\\DCIM)" };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            var files = Directory.EnumerateFiles(dlg.SelectedPath, "*.*", SearchOption.AllDirectories).Where(MediaStorage.IsSupported).ToList();
            if (files.Count == 0) { MessageBox.Show("No photos or videos were found in this folder.", "Import"); return; }
            if (MessageBox.Show($"Import {files.Count} file(s) into \"{project.Name}\"?", "Import", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
                DoImport(files);
        }

        private void DoImport(IEnumerable<string> paths)
        {
            // dropped folders -> take their files
            var files = paths.SelectMany(p => Directory.Exists(p) ? Directory.EnumerateFiles(p, "*.*", SearchOption.AllDirectories) : new[] { p }).ToList();
            Cursor = Cursors.WaitCursor;
            var (imported, skipped) = MediaStorage.Import(project.Id, files);
            Cursor = Cursors.Default;
            LoadTiles();

            string msg = $"{imported} file(s) uploaded to the shared project folder.";
            if (skipped.Count > 0) msg += "\n\nSkipped:\n• " + string.Join("\n• ", skipped.Take(15)) + (skipped.Count > 15 ? $"\n... and {skipped.Count - 15} more" : "");
            MessageBox.Show(msg, "Upload", MessageBoxButtons.OK, skipped.Count > 0 ? MessageBoxIcon.Warning : MessageBoxIcon.Information);

            if (imported > 0)
                Database.SendToChannel("General", $"{Database.CurrentUser!.FullName} uploaded {imported} new file(s) to \"{project.Name}\".", system: true);
        }

        private void EditDetails(MediaFile m)
        {
            using var f = new MediaEditForm(m);
            if (f.ShowDialog(this) == DialogResult.OK) LoadTiles();
        }

        private void Delete(MediaFile m)
        {
            var me = Database.CurrentUser!;
            if (!me.CanManage && m.UploadedByUserId != me.Id)
            {
                MessageBox.Show("You can delete only files that you uploaded.", "Delete", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (MessageBox.Show($"Delete \"{m.OriginalName}\"?", "Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            MediaStorage.Delete(m);
            LoadTiles();
        }
    }

    /// <summary>Description, kind and "show to the customer" for one file.</summary>
    public class MediaEditForm : EditDialog
    {
        private readonly MediaFile media;
        private readonly TextBox txtDescription;
        private readonly ComboBox cmbKind;
        private readonly CheckBox chkVisible;

        public MediaEditForm(MediaFile m) : base("File details", 500)
        {
            media = m;
            AddNote(m.OriginalName);
            txtDescription = AddField("Description", NewTextBox("e.g. Living room - view to the sea", maxLength: 100));
            cmbKind = AddField("Kind", new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Body });
            foreach (var k in Enum.GetValues<MediaKind>()) cmbKind.Items.Add(k);
            chkVisible = AddField("Customer", NewCheckBox("Show in the customer presentation"));

            txtDescription.Text = m.Description;
            cmbKind.SelectedItem = m.Kind;
            chkVisible.Checked = m.VisibleToClient;
        }

        protected override List<string> Save()
        {
            var errors = new List<string>();
            Check(errors, Validation.Text(txtDescription.Text, "Description", 100, required: false));
            if (errors.Count > 0) return errors;
            media.Description = txtDescription.Text.Trim();
            media.Kind = (MediaKind)cmbKind.SelectedItem!;
            media.VisibleToClient = chkVisible.Checked;
            Database.SaveData();
            return errors;
        }
    }

    /// <summary>
    /// PROBLEM D (Marketing manager): "Customers want to see the plans and images of their new home in much greater detail."
    /// Big viewer: mouse wheel / pinch = zoom, drag = move, arrows = previous / next, F11 = full screen for showing on a tablet.
    /// </summary>
    public class MediaViewerForm : Form
    {
        private readonly List<MediaFile> files;
        private int index;
        private Image? image;
        private float zoom = 1f;
        private PointF offset;
        private Point dragStart;
        private bool dragging;
        private readonly Panel canvas;
        private readonly Label lblCaption;

        public MediaViewerForm(List<MediaFile> files, int startIndex)
        {
            this.files = files;
            index = Math.Max(0, startIndex);
            Text = "Viewer";
            Size = new Size(1200, 800);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(17, 24, 39);
            KeyPreview = true;
            ShowInTaskbar = false;

            var bar = new FlowLayoutPanel { Dock = DockStyle.Top, Height = 54, Padding = new Padding(10, 8, 0, 0), BackColor = Theme.Sidebar };
            Button B(string t, int w, EventHandler h) { var b = Theme.CreateButton(t, Theme.SidebarHover, w, 38); b.Click += h; bar.Controls.Add(b); return b; }
            B("◀ Previous", 110, (s, e) => ShowImage(index - 1));
            B("Next ▶", 100, (s, e) => ShowImage(index + 1));
            B("Zoom +", 90, (s, e) => ZoomAt(1.25f, CenterOfCanvas));
            B("Zoom −", 90, (s, e) => ZoomAt(0.8f, CenterOfCanvas));
            B("Fit", 70, (s, e) => Fit());
            B("100 %", 80, (s, e) => { zoom = 1f; CenterImage(); });
            B("Full screen (F11)", 160, (s, e) => ToggleFullScreen());
            lblCaption = new Label { ForeColor = Color.White, Font = Theme.BodyBold, AutoSize = true, Margin = new Padding(14, 10, 0, 0) };
            bar.Controls.Add(lblCaption);

            canvas = new DoubleBufferedPanel { Dock = DockStyle.Fill, BackColor = BackColor };
            canvas.Paint += Canvas_Paint;
            canvas.MouseWheel += (s, e) => ZoomAt(e.Delta > 0 ? 1.15f : 1 / 1.15f, e.Location);
            canvas.MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) { dragging = true; dragStart = e.Location; canvas.Cursor = Cursors.SizeAll; } };
            canvas.MouseUp += (s, e) => { dragging = false; canvas.Cursor = Cursors.Default; };
            canvas.MouseMove += (s, e) =>
            {
                if (!dragging) return;
                offset.X += e.X - dragStart.X;
                offset.Y += e.Y - dragStart.Y;
                dragStart = e.Location;
                canvas.Invalidate();
            };
            canvas.DoubleClick += (s, e) => { if (zoom < 1.5f) ZoomAt(2f, canvas.PointToClient(Cursor.Position)); else Fit(); };
            canvas.Resize += (s, e) => Fit();

            Controls.Add(canvas);
            Controls.Add(bar);

            KeyDown += (s, e) =>
            {
                switch (e.KeyCode)
                {
                    case Keys.Right: ShowImage(index + 1); break;
                    case Keys.Left: ShowImage(index - 1); break;
                    case Keys.Add: case Keys.Oemplus: ZoomAt(1.25f, CenterOfCanvas); break;
                    case Keys.Subtract: case Keys.OemMinus: ZoomAt(0.8f, CenterOfCanvas); break;
                    case Keys.F11: ToggleFullScreen(); break;
                    case Keys.Escape: if (FormBorderStyle == FormBorderStyle.None) ToggleFullScreen(); else Close(); break;
                }
            };
            FormClosed += (s, e) => image?.Dispose();
            Shown += (s, e) => ShowImage(index);
        }

        private Point CenterOfCanvas => new Point(canvas.Width / 2, canvas.Height / 2);

        private void ShowImage(int i)
        {
            if (files.Count == 0) return;
            index = (i + files.Count) % files.Count;     // wrap around
            image?.Dispose();
            var m = files[index];
            image = MediaStorage.LoadImage(MediaStorage.FullPath(m));
            lblCaption.Text = $"{index + 1} / {files.Count}   {(string.IsNullOrWhiteSpace(m.Description) ? m.OriginalName : m.Description)}" +
                              (image != null ? $"   ({image.Width} × {image.Height})" : "   (cannot open)");
            Fit();
        }

        private void Fit()
        {
            if (image == null) { canvas.Invalidate(); return; }
            zoom = Math.Min((canvas.Width - 20f) / image.Width, (canvas.Height - 20f) / image.Height);
            zoom = Math.Max(0.02f, zoom);
            CenterImage();
        }

        private void CenterImage()
        {
            if (image == null) return;
            offset = new PointF((canvas.Width - image.Width * zoom) / 2, (canvas.Height - image.Height * zoom) / 2);
            canvas.Invalidate();
        }

        /// <summary>Zooms keeping the point under the mouse in place.</summary>
        private void ZoomAt(float factor, Point p)
        {
            if (image == null) return;
            float newZoom = Math.Clamp(zoom * factor, 0.02f, 16f);
            offset.X = p.X - (p.X - offset.X) * (newZoom / zoom);
            offset.Y = p.Y - (p.Y - offset.Y) * (newZoom / zoom);
            zoom = newZoom;
            canvas.Invalidate();
        }

        private void Canvas_Paint(object? sender, PaintEventArgs e)
        {
            if (image == null) return;
            e.Graphics.InterpolationMode = zoom < 1 ? System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic
                                                    : System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor;   // sharp details when zoomed in
            e.Graphics.DrawImage(image, offset.X, offset.Y, image.Width * zoom, image.Height * zoom);
            TextRenderer.DrawText(e.Graphics, $"{zoom * 100:0} %", Theme.Small, new Point(10, canvas.Height - 24), Color.Gainsboro);
        }

        private void ToggleFullScreen()
        {
            if (FormBorderStyle == FormBorderStyle.None)
            {
                FormBorderStyle = FormBorderStyle.Sizable;
                WindowState = FormWindowState.Normal;
            }
            else
            {
                FormBorderStyle = FormBorderStyle.None;
                WindowState = FormWindowState.Maximized;
            }
        }
    }

    /// <summary>Panel without flickering while painting big images.</summary>
    public class DoubleBufferedPanel : Panel
    {
        public DoubleBufferedPanel() { DoubleBuffered = true; ResizeRedraw = true; }
    }
}
