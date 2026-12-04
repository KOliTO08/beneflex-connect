using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows.Forms;

namespace BeneflexConnect
{
    /// <summary>
    /// The data layer. Every form talks to the data ONLY through this class.
    /// Data is kept in memory and saved ENCRYPTED to beneflex_data.dat next to the .exe.
    /// </summary>
    public static class Database
    {
        private static readonly string BaseDir = AppDomain.CurrentDomain.BaseDirectory;
        private static readonly string DataPath = Path.Combine(BaseDir, "beneflex_data.dat");
        private static readonly string SettingsPath = Path.Combine(BaseDir, "settings.json");

        public static List<User> Users { get; private set; } = new List<User>();
        public static List<Client> Clients { get; private set; } = new List<Client>();
        public static List<Enquiry> Enquiries { get; private set; } = new List<Enquiry>();
        public static List<Appointment> Appointments { get; private set; } = new List<Appointment>();
        public static List<Project> Projects { get; private set; } = new List<Project>();
        public static List<MediaFile> Media { get; private set; } = new List<MediaFile>();
        public static List<ChatMessage> Messages { get; private set; } = new List<ChatMessage>();
        public static List<AuditEntry> Audit { get; private set; } = new List<AuditEntry>();
        public static AppSettings Settings { get; private set; } = new AppSettings();
        public static User? CurrentUser { get; set; }

        /// <summary>Called once from Program.Main, AFTER the settings / setup screen.</summary>
        public static void Initialize()
        {
            LoadData();
        }

        // ---------------- Settings (not secret, plain JSON) ----------------
        public static void LoadSettings()
        {
            try
            {
                if (File.Exists(SettingsPath))
                    Settings = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(SettingsPath)) ?? new AppSettings();
            }
            catch { Settings = new AppSettings(); }

            if (string.IsNullOrWhiteSpace(Settings.StoragePath))
                Settings.StoragePath = Path.Combine(BaseDir, "BeneflexStorage");
        }

        public static void SaveSettings()
        {
            File.WriteAllText(SettingsPath, JsonSerializer.Serialize(Settings, new JsonSerializerOptions { WriteIndented = true }));
        }

        // ---------------- Save / Load (encrypted) ----------------
        public static void SaveData()
        {
            try
            {
                var data = new AppData
                {
                    Users = Users, Clients = Clients, Enquiries = Enquiries, Appointments = Appointments,
                    Projects = Projects, Media = Media, Messages = Messages, Audit = Audit
                };
                SecureStore.WriteEncrypted(DataPath, JsonSerializer.Serialize(data));
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error saving data: {ex.Message}", "Save Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        public static void LoadData()
        {
            if (File.Exists(DataPath))
            {
                try
                {
                    var data = JsonSerializer.Deserialize<AppData>(SecureStore.ReadEncrypted(DataPath));
                    if (data != null && data.Users.Count > 0)
                    {
                        Users = data.Users;
                        Clients = data.Clients;
                        Enquiries = data.Enquiries;
                        Appointments = data.Appointments;
                        Projects = data.Projects;
                        Media = data.Media;
                        Messages = data.Messages;
                        Audit = data.Audit;
                        return;
                    }
                }
                catch (Exception ex)
                {
                    // wrong key / file changed by someone -> do NOT overwrite it silently
                    MessageBox.Show("The data file cannot be decrypted (it was copied from another Windows account or it was modified).\n\n" +
                                    ex.Message + "\n\nThe application will start with demo data; the old file is kept as beneflex_data.bak.",
                        "Security", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    File.Copy(DataPath, DataPath + ".bak", true);
                }
            }
            DemoData.Fill();
            SaveData();
        }

        /// <summary>Called by DemoData to set all lists at once.</summary>
        internal static void SetAll(AppData d)
        {
            Users = d.Users; Clients = d.Clients; Enquiries = d.Enquiries; Appointments = d.Appointments;
            Projects = d.Projects; Media = d.Media; Messages = d.Messages; Audit = d.Audit;
        }

        /// <summary>Returns the next free Id for a list (max + 1).</summary>
        public static int NextId<T>(IEnumerable<T> list, Func<T, int> id) => list.Any() ? list.Max(id) + 1 : 1;

        // ---------------- Lookups ----------------
        public static User? GetUser(int id) => Users.FirstOrDefault(u => u.Id == id);
        public static Client? GetClient(int id) => Clients.FirstOrDefault(c => c.Id == id);
        public static Project? GetProject(int id) => Projects.FirstOrDefault(p => p.Id == id);
        public static string UserName(int? id) => id == null ? "-" : GetUser(id.Value)?.FullName ?? "(deleted)";

        /// <summary>Active people who visit customers (shown in the team locator and the calendar).</summary>
        public static IEnumerable<User> SalesTeam => Users.Where(u => u.IsActive && u.IsSales).OrderBy(u => u.FirstName);

        // ---------------- Audit log (problem C) ----------------
        public static void Log(string action, string? username = null)
        {
            Audit.Add(new AuditEntry { Id = NextId(Audit, a => a.Id), Time = DateTime.Now, Username = username ?? CurrentUser?.Username ?? "-", Action = action });
            if (Audit.Count > 5000) Audit.RemoveRange(0, Audit.Count - 5000);   // keep the file small
            SaveData();
        }

        // ---------------- Calendar helpers (problem B) ----------------
        public static IEnumerable<Appointment> AppointmentsOf(int userId, DateTime day) =>
            Appointments.Where(a => a.UserId == userId && a.Start.Date <= day.Date && a.End.Date >= day.Date).OrderBy(a => a.Start);

        public static Appointment? CurrentAppointment(int userId, DateTime at) =>
            Appointments.Where(a => a.UserId == userId && a.Start <= at && a.End > at).OrderBy(a => a.End).FirstOrDefault();

        /// <summary>When will the person be free (back-to-back meetings are joined together)?</summary>
        public static DateTime FreeFrom(int userId, DateTime at)
        {
            DateTime t = at;
            Appointment? a;
            while ((a = Appointments.Where(x => x.UserId == userId && x.DoNotDisturb && x.Start <= t && x.End > t)
                                    .OrderByDescending(x => x.End).FirstOrDefault()) != null)
                t = a.End;
            return t;
        }

        /// <summary>True if the person can be phoned now without interrupting a meeting with a customer.</summary>
        public static bool CanCallNow(User u)
        {
            if (u.Status is WorkStatus.OffDuty or WorkStatus.WithCustomer) return false;
            var a = CurrentAppointment(u.Id, DateTime.Now);
            return a == null || !a.DoNotDisturb;
        }

        /// <summary>Text for the "Call?" column: "Yes - free" / "After 11:30".</summary>
        public static string CallAdvice(User u)
        {
            if (u.Status == WorkStatus.OffDuty) return "No - off duty";
            if (CanCallNow(u)) return "Yes - free now";
            DateTime free = FreeFrom(u.Id, DateTime.Now);
            return free > DateTime.Now ? $"After {free:HH:mm}" : "Wait - with customer";
        }

        /// <summary>True if the time range overlaps another appointment of the same person.</summary>
        public static Appointment? FindClash(int userId, DateTime start, DateTime end, int ignoreId = 0) =>
            Appointments.FirstOrDefault(a => a.UserId == userId && a.Id != ignoreId && a.Start < end && start < a.End);

        // ---------------- Enquiry assignment (problem A) ----------------
        public record Suggestion(User User, int Score, string Reason);

        /// <summary>
        /// Ranks the architects for a new enquiry: free now + same city first,
        /// then the one with the fewest open enquiries and appointments today.
        /// </summary>
        public static List<Suggestion> SuggestArchitects(Enquiry e)
        {
            var list = new List<Suggestion>();
            foreach (var u in Users.Where(u => u.IsActive && u.Role == Role.SalesArchitect && u.Status != WorkStatus.OffDuty))
            {
                int score = 0;
                var reasons = new List<string>();

                bool freeNow = CurrentAppointment(u.Id, DateTime.Now) == null && u.Status != WorkStatus.WithCustomer;
                if (freeNow) { score += 50; reasons.Add("free now"); }
                else reasons.Add($"busy until {FreeFrom(u.Id, DateTime.Now):HH:mm}");

                if (!string.IsNullOrWhiteSpace(e.City) && u.City.Equals(e.City.Trim(), StringComparison.OrdinalIgnoreCase))
                { score += 40; reasons.Add($"is in {u.City}"); }

                if (u.Status == WorkStatus.Available) { score += 10; reasons.Add("status Available"); }

                int open = Enquiries.Count(x => x.AssignedUserId == u.Id && x.Status == EnquiryStatus.Assigned);
                int today = AppointmentsOf(u.Id, DateTime.Today).Count();
                score -= open * 5 + today * 3;
                reasons.Add($"{open} open enquir{(open == 1 ? "y" : "ies")}, {today} appointment{(today == 1 ? "" : "s")} today");

                list.Add(new Suggestion(u, score, string.Join(" · ", reasons)));
            }
            return list.OrderByDescending(s => s.Score).ToList();
        }

        // ---------------- Messages (problem E) ----------------
        public static readonly string[] Channels = { "General", "Sales", "Announcements" };

        public static void SendDirect(int toUserId, string text, bool system = false)
        {
            var from = CurrentUser?.Id ?? 0;
            Messages.Add(new ChatMessage
            {
                Id = NextId(Messages, m => m.Id), FromUserId = from, ToUserId = toUserId, Text = text,
                IsSystem = system, SentAt = DateTime.Now, ReadByUserIds = new List<int> { from }
            });
            SaveData();
        }

        public static void SendToChannel(string channel, string text, bool system = false)
        {
            var from = CurrentUser?.Id ?? 0;
            Messages.Add(new ChatMessage
            {
                Id = NextId(Messages, m => m.Id), FromUserId = from, Channel = channel, Text = text,
                IsSystem = system, SentAt = DateTime.Now, ReadByUserIds = new List<int> { from }
            });
            SaveData();
        }

        /// <summary>Messages the user can see: all channels + direct messages to / from him.</summary>
        public static bool IsVisibleTo(ChatMessage m, int userId) =>
            m.ToUserId == null || m.ToUserId == userId || m.FromUserId == userId;

        public static int UnreadCount(int userId) =>
            Messages.Count(m => IsVisibleTo(m, userId) && !m.ReadByUserIds.Contains(userId));
    }
}
