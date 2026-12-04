using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;

namespace BeneflexConnect
{
    /// <summary>
    /// Demo data created on the first start (delete beneflex_data.dat + beneflex.key to reset).
    /// Also draws a few demo pictures (site photo, floor plan, 3D render) so the gallery is not empty.
    /// </summary>
    public static class DemoData
    {
        public static void Fill()
        {
            DateTime t = DateTime.Today;
            var d = new AppData();

            User U(int id, string user, string pass, string first, string last, Role role, string city, WorkStatus st, string loc, string phone) => new User
            {
                Id = id, Username = user, PasswordHash = PasswordHasher.Hash(pass), FirstName = first, LastName = last,
                Role = role, City = city, Status = st, Location = loc, Phone = phone,
                Email = $"{user}@beneflex.com", StatusUpdatedAt = DateTime.Now.AddMinutes(-id * 7)
            };

            d.Users = new List<User>
            {
                U(1, "admin",   "admin123",     "Ivan",   "Ivanov",   Role.Administrator,  "Varna", WorkStatus.InOffice,    "Office - IT room",        "0888100001"),
                U(2, "gm",      "manager123",   "Petya",  "Georgieva",Role.GeneralManager, "Varna", WorkStatus.InOffice,    "Office",                  "0888100002"),
                U(3, "sales",   "sales123",     "Kalin",  "Marinov",  Role.SalesManager,   "Varna", WorkStatus.InOffice,    "Office",                  "0888100003"),
                U(4, "support", "support123",   "Mira",   "Koleva",   Role.SalesSupport,   "Varna", WorkStatus.InOffice,    "Office - front desk",     "0888100004"),
                U(5, "anna",    "architect123", "Anna",   "Stoyanova",Role.SalesArchitect, "Varna", WorkStatus.WithCustomer,"Site: 14 Primorski Blvd", "0888100005"),
                U(6, "boris",   "architect123", "Boris",  "Petrov",   Role.SalesArchitect, "Varna", WorkStatus.Available,   "Office",                  "0888100006"),
                U(7, "dimitar", "architect123", "Dimitar","Nikolov",  Role.SalesArchitect, "Burgas",WorkStatus.OnSiteVisit, "Site: Sarafovo plot 22",  "0888100007"),
                U(8, "elena",   "architect123", "Elena",  "Todorova", Role.SalesArchitect, "Sofia", WorkStatus.Travelling,  "On the road to Plovdiv",  "0888100008"),
                U(9, "former",  "former123",    "Georgi", "Kolev",    Role.SalesArchitect, "Varna", WorkStatus.OffDuty,     "-",                       "0888100009")
            };
            d.Users[8].IsActive = false;   // left the company -> cannot log in, stays in history

            d.Clients = new List<Client>
            {
                new Client { Id = 1, FirstName = "Petar",  LastName = "Dimitrov", Phone = "0899200001", Email = "petar@mail.bg",  City = "Varna",  Address = "14 Primorski Blvd" },
                new Client { Id = 2, FirstName = "Silvia", LastName = "Ilieva",   Phone = "0899200002", Email = "silvia@mail.bg", City = "Burgas", Address = "Sarafovo plot 22" },
                new Client { Id = 3, FirstName = "Todor",  LastName = "Vasilev",  Phone = "0899200003", Email = "todor@mail.bg",  City = "Sofia",  Address = "5 Vitosha St." }
            };

            d.Projects = new List<Project>
            {
                new Project { Id = 1, Name = "Family house by the sea", ClientId = 1, ArchitectId = 5, City = "Varna",  Address = "14 Primorski Blvd", Stage = ProjectStage.Design,  CreatedAt = t.AddDays(-40) },
                new Project { Id = 2, Name = "Villa Sarafovo",          ClientId = 2, ArchitectId = 7, City = "Burgas", Address = "Sarafovo plot 22",  Stage = ProjectStage.Concept, CreatedAt = t.AddDays(-12) },
                new Project { Id = 3, Name = "Loft renovation",         ClientId = 3, ArchitectId = 8, City = "Sofia",  Address = "5 Vitosha St.",     Stage = ProjectStage.FirstVisit, CreatedAt = t.AddDays(-3) }
            };

            int aid = 1;
            Appointment A(int user, int h1, int m1, int h2, int m2, string title, string loc, AppointmentType type, int? project = null) => new Appointment
            {
                Id = aid++, UserId = user, Title = title, Location = loc, Type = type, ProjectId = project, CreatedByUserId = 4,
                Start = t.AddHours(h1).AddMinutes(m1), End = t.AddHours(h2).AddMinutes(m2)
            };
            d.Appointments = new List<Appointment>
            {
                A(5, 9, 0, 10, 30,  "Design review with Petar Dimitrov", "14 Primorski Blvd", AppointmentType.CustomerMeeting, 1),
                A(5, 10, 30, 12, 0, "Site measurements",                 "14 Primorski Blvd", AppointmentType.SiteVisit, 1),
                A(5, 14, 0, 15, 0,  "Team meeting",                      "Office",            AppointmentType.InternalMeeting),
                A(6, 13, 0, 14, 30, "New customer - first visit",        "Varna, Asparuhovo", AppointmentType.SiteVisit),
                A(6, 14, 0, 15, 0,  "Team meeting",                      "Office",            AppointmentType.InternalMeeting),
                A(7, 8, 30, 12, 30, "Plot inspection Villa Sarafovo",    "Sarafovo plot 22",  AppointmentType.SiteVisit, 2),
                A(7, 15, 0, 16, 0,  "Concept presentation",              "Burgas office",     AppointmentType.CustomerMeeting, 2),
                A(8, 9, 0, 11, 0,   "Drive to Plovdiv",                  "Road",              AppointmentType.Travel),
                A(8, 11, 0, 12, 30, "Meeting with Todor Vasilev",        "5 Vitosha St.",     AppointmentType.CustomerMeeting, 3),
                A(3, 16, 0, 17, 0,  "Weekly sales review",               "Office",            AppointmentType.InternalMeeting)
            };

            d.Enquiries = new List<Enquiry>
            {
                new Enquiry { Id = 1, ReceivedAt = DateTime.Now.AddMinutes(-25), CustomerName = "Nadia Ruseva", Phone = "0877300001", Email = "nadia@mail.bg",
                              City = "Varna", Address = "Vinitsa, 7 Lilac St.", Description = "Wants a two-storey house on a 600 m² plot." },
                new Enquiry { Id = 2, ReceivedAt = DateTime.Now.AddHours(-3), CustomerName = "Hristo Yanev", Phone = "0877300002", Email = "hristo@mail.bg",
                              City = "Burgas", Address = "Meden Rudnik", Description = "Extension of an existing house.",
                              Status = EnquiryStatus.Assigned, AssignedUserId = 7, AssignedAt = DateTime.Now.AddHours(-2) },
                new Enquiry { Id = 3, ReceivedAt = DateTime.Now.AddDays(-5), CustomerName = "Petar Dimitrov", Phone = "0899200001", Email = "petar@mail.bg",
                              City = "Varna", Address = "14 Primorski Blvd", Description = "House by the sea.",
                              Status = EnquiryStatus.Closed, AssignedUserId = 5, AssignedAt = DateTime.Now.AddDays(-5) }
            };

            int mid = 1;
            ChatMessage M(int from, string channel, int? to, string text, int minutesAgo, bool system = false) => new ChatMessage
            {
                Id = mid++, FromUserId = from, Channel = channel, ToUserId = to, Text = text, IsSystem = system,
                SentAt = DateTime.Now.AddMinutes(-minutesAgo), ReadByUserIds = new List<int> { from }
            };
            d.Messages = new List<ChatMessage>
            {
                M(2, "Announcements", null, "Welcome to Beneflex Connect! Please use the team chat instead of internal e-mails.", 600),
                M(4, "Sales", null, "Reminder: team meeting today at 14:00 in the office.", 180),
                M(6, "Sales", null, "I'm free after lunch if anyone needs help with a site visit.", 90),
                M(3, "", 7, "New enquiry #2 assigned to you: Hristo Yanev, Meden Rudnik (0877300002).", 120, true),
                M(5, "General", null, "Uploaded the new photos from Primorski Blvd to the project folder.", 45)
            };

            d.Audit.Add(new AuditEntry { Username = "system", Action = "Demo data created" });

            Database.SetAll(d);
            CreateDemoPictures(d);
        }

        // ---------- demo pictures, drawn in code ----------
        private static void CreateDemoPictures(AppData d)
        {
            try
            {
                int id = 1;
                foreach (var p in d.Projects.Take(2))
                {
                    string folder = MediaStorage.ProjectFolder(p.Id);
                    Save(d, p.Id, ref id, folder, "site_photo.jpg", MediaKind.Photo, "Site photo - current state", DrawPhoto(p.Id));
                    Save(d, p.Id, ref id, folder, "floor_plan_ground.png", MediaKind.Plan, "Ground floor plan", DrawPlan());
                    Save(d, p.Id, ref id, folder, "render_front.jpg", MediaKind.Render, "3D render - front view", DrawRender(p.Id));
                }
            }
            catch { /* no access to the storage folder - the gallery will just be empty */ }
        }

        private static void Save(AppData d, int projectId, ref int id, string folder, string name, MediaKind kind, string description, Bitmap bmp)
        {
            string path = Path.Combine(folder, name);
            bmp.Save(path, name.EndsWith(".png") ? ImageFormat.Png : ImageFormat.Jpeg);
            bmp.Dispose();
            d.Media.Add(new MediaFile
            {
                Id = id++, ProjectId = projectId, StoredName = name, OriginalName = name, Kind = kind, Description = description,
                SizeBytes = new FileInfo(path).Length, UploadedByUserId = 5, UploadedAt = DateTime.Now.AddDays(-id)
            });
        }

        private static Bitmap DrawPhoto(int seed)
        {
            var b = new Bitmap(1600, 1000);
            using var g = Graphics.FromImage(b);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var sky = new LinearGradientBrush(new Rectangle(0, 0, 1600, 600), Color.SkyBlue, Color.White, 90f)) g.FillRectangle(sky, 0, 0, 1600, 600);
            using (var grass = new SolidBrush(Color.FromArgb(110, 150, 70))) g.FillRectangle(grass, 0, 600, 1600, 400);
            var rnd = new Random(seed);
            for (int i = 0; i < 12; i++)
            {
                int x = rnd.Next(0, 1550), y = rnd.Next(520, 900), s = rnd.Next(60, 160);
                using var tree = new SolidBrush(Color.FromArgb(40, 100 + rnd.Next(60), 40));
                g.FillEllipse(tree, x, y - s, s, s);
            }
            using var f = new Font("Segoe UI", 36f, FontStyle.Bold);
            g.DrawString("SITE PHOTO", f, Brushes.White, 40, 40);
            return b;
        }

        private static Bitmap DrawPlan()
        {
            var b = new Bitmap(1600, 1100);
            using var g = Graphics.FromImage(b);
            g.Clear(Color.White);
            using var grid = new Pen(Color.FromArgb(220, 230, 245));
            for (int x = 0; x < 1600; x += 40) g.DrawLine(grid, x, 0, x, 1100);
            for (int y = 0; y < 1100; y += 40) g.DrawLine(grid, 0, y, 1600, y);
            using var wall = new Pen(Color.FromArgb(30, 41, 59), 10);
            g.DrawRectangle(wall, 200, 150, 1200, 800);
            g.DrawLine(wall, 800, 150, 800, 600);
            g.DrawLine(wall, 200, 600, 1400, 600);
            g.DrawLine(wall, 1100, 600, 1100, 950);
            using var f = new Font("Segoe UI", 22f);
            g.DrawString("Living room 32 m²", f, Brushes.DimGray, 330, 340);
            g.DrawString("Kitchen 18 m²", f, Brushes.DimGray, 960, 340);
            g.DrawString("Bedroom 16 m²", f, Brushes.DimGray, 500, 740);
            g.DrawString("Bath 6 m²", f, Brushes.DimGray, 1170, 740);
            using var t = new Font("Segoe UI", 30f, FontStyle.Bold);
            g.DrawString("GROUND FLOOR PLAN  1:100", t, Brushes.Navy, 200, 50);
            return b;
        }

        private static Bitmap DrawRender(int seed)
        {
            var b = new Bitmap(1600, 1000);
            using var g = Graphics.FromImage(b);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var sky = new LinearGradientBrush(new Rectangle(0, 0, 1600, 1000), Color.FromArgb(253, 186, 116), Color.FromArgb(30, 64, 175), 270f))
                g.FillRectangle(sky, 0, 0, 1600, 1000);
            g.FillRectangle(Brushes.WhiteSmoke, 400, 400, 800, 400);
            g.FillPolygon(seed % 2 == 0 ? Brushes.SaddleBrown : Brushes.DarkSlateGray, new[] { new Point(360, 410), new Point(800, 180), new Point(1240, 410) });
            using (var glass = new SolidBrush(Color.FromArgb(150, 125, 211, 252)))
            {
                g.FillRectangle(glass, 480, 480, 220, 180);
                g.FillRectangle(glass, 900, 480, 220, 180);
            }
            g.FillRectangle(Brushes.SaddleBrown, 740, 600, 120, 200);
            g.FillRectangle(Brushes.DarkOliveGreen, 0, 800, 1600, 200);
            using var f = new Font("Segoe UI", 36f, FontStyle.Bold);
            g.DrawString("3D RENDER", f, Brushes.White, 40, 40);
            return b;
        }
    }
}
