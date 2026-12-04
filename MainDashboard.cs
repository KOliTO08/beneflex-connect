using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BeneflexConnect
{
    /// <summary>
    /// Main window after login:
    ///   [ header ................. My status | Settings | Lock | Log out ]
    ///   [ sidebar ] [ stat cards                                        ]
    ///   [  menu   ] [ current section                                   ]
    /// Sections depend on the role (problem C - everyone sees only what he needs).
    /// A timer refreshes the numbers, the unread messages and locks the app when idle.
    /// </summary>
    public class MainDashboard : Form
    {
        private readonly Panel content = new Panel { Dock = DockStyle.Fill, Margin = Padding.Empty };
        private readonly Dictionary<string, Control> views = new Dictionary<string, Control>();
        private readonly List<Button> navButtons = new List<Button>();
        private readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer { Interval = 15000 };
        private Label lblSection = null!, lblSubtitle = null!;
        private Label lblAvailable = null!, lblNew = null!, lblToday = null!, lblUnread = null!;
        private string currentView = "";
        private int lastUnread = -1;

        /// <summary>True when the dashboard closed itself because of inactivity.</summary>
        public bool LockedByTimeout { get; private set; }

        private const string Team = "Team locator", Enquiries = "Enquiries", Calendar = "Calendar", Projects = "Projects",
                             Clients = "Customers", Messages = "Team chat", Employees = "Employees", AuditLog = "Audit log";

        public MainDashboard()
        {
            var user = Database.CurrentUser!;

            Text = "Beneflex Connect";
            Size = new Size(1280, 800);
            MinimumSize = new Size(1100, 660);
            StartPosition = FormStartPosition.CenterScreen;
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            WindowState = FormWindowState.Maximized;      // tablets: use the whole screen
            // F11 = real full screen (no title bar, no taskbar), F11 / Esc again = back
            KeyPreview = true;
            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.F11 || e.KeyCode == Keys.Escape && FormBorderStyle == FormBorderStyle.None) ToggleFullScreen();
            };
            BackColor = Theme.Background;
            Font = Theme.Body;

            // ---------- views (by role) ----------
            views[Team] = new TeamView();
            views[Enquiries] = new EnquiriesView();
            views[Calendar] = new CalendarView();
            views[Projects] = new ProjectsView();
            views[Clients] = new ClientsView();
            views[Messages] = new MessagesView();
            if (user.Role == Role.Administrator) views[Employees] = new UsersView();
            if (user.CanSeeAudit) views[AuditLog] = new AuditView();

            // ---------- root layout ----------
            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 3, Margin = Padding.Empty, Padding = Padding.Empty };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 210));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 80));    // header
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 150));   // section title + stats
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));    // content

            // header buttons
            var buttons = new List<Button>();
            var btnStatus = Theme.CreateButton("My status", Theme.PrimaryDark, 120, 36);
            btnStatus.Click += (s, e) => { using var f = new MyStatusForm(); if (f.ShowDialog(this) == DialogResult.OK) RefreshAll(); };
            buttons.Add(btnStatus);
            if (user.Role == Role.Administrator)
            {
                var btnSettings = Theme.CreateButton("Settings", Theme.PrimaryDark, 110, 36);
                btnSettings.Click += (s, e) => { using var f = new SettingsForm(); f.ShowDialog(this); };
                buttons.Add(btnSettings);
            }
            var btnLock = Theme.CreateButton("Lock", Theme.PrimaryDark, 90, 36);
            btnLock.Click += (s, e) => { LockedByTimeout = false; DialogResult = DialogResult.Retry; };
            buttons.Add(btnLock);
            var btnLogout = Theme.CreateButton("Log out", Theme.Sidebar, 100, 36);
            btnLogout.Click += (s, e) => DialogResult = DialogResult.Retry;
            buttons.Add(btnLogout);

            var header = Theme.CreateHeader("Beneflex Connect", Subtitle(user), out lblSubtitle, buttons.ToArray());
            root.Controls.Add(header, 0, 0);
            root.SetColumnSpan(header, 2);

            // sidebar
            var sidebar = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, BackColor = Theme.Sidebar, Padding = new Padding(0, 20, 0, 0), Margin = Padding.Empty };
            foreach (var name in views.Keys)
            {
                var b = new Button
                {
                    Text = "   " + name,
                    Tag = name,
                    Width = 210,
                    Height = 52,                       // big enough for a finger on a tablet
                    FlatStyle = FlatStyle.Flat,
                    ForeColor = Color.White,
                    BackColor = Theme.Sidebar,
                    Font = Theme.BodyBold,
                    TextAlign = ContentAlignment.MiddleLeft,
                    Cursor = Cursors.Hand,
                    Margin = Padding.Empty,
                    UseVisualStyleBackColor = false
                };
                b.FlatAppearance.BorderSize = 0;
                b.FlatAppearance.MouseOverBackColor = Theme.SidebarHover;
                b.Click += (s, e) => ShowView((string)((Button)s!).Tag!);
                navButtons.Add(b);
                sidebar.Controls.Add(b);
            }
            root.Controls.Add(sidebar, 0, 1);
            root.SetRowSpan(sidebar, 2);

            // section title + stat cards
            var top = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false, Padding = new Padding(20, 14, 20, 0), Margin = Padding.Empty };
            lblSection = new Label { Font = Theme.Title, ForeColor = Theme.TextDark, AutoSize = true, Margin = new Padding(0, 0, 0, 10) };
            var stats = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };
            stats.Controls.Add(Theme.CreateStatCard("Architects free now", Theme.Success, out lblAvailable));
            stats.Controls.Add(Theme.CreateStatCard("New enquiries", Theme.Warning, out lblNew));
            stats.Controls.Add(Theme.CreateStatCard("Appointments today", Theme.Info, out lblToday));
            stats.Controls.Add(Theme.CreateStatCard("Unread messages", Theme.Danger, out lblUnread));
            top.Controls.Add(lblSection);
            top.Controls.Add(stats);
            root.Controls.Add(top, 1, 1);

            root.Controls.Add(content, 1, 2);
            Controls.Add(root);

            // refresh numbers every time we come back to this window (e.g. after a dialog closes)
            Activated += (s, e) => UpdateStats();

            timer.Tick += (s, e) => OnTimer();
            timer.Start();
            FormClosed += (s, e) => timer.Dispose();

            ShowView(user.CanManage ? Team : Calendar);
        }

        private void ToggleFullScreen()
        {
            if (FormBorderStyle == FormBorderStyle.None)
            {
                FormBorderStyle = FormBorderStyle.Sizable;
                WindowState = FormWindowState.Maximized;
            }
            else
            {
                FormBorderStyle = FormBorderStyle.None;
                WindowState = FormWindowState.Normal;      // must change the state so Windows recalculates the size
                WindowState = FormWindowState.Maximized;   // now it covers the taskbar too
            }
        }

        private static string Subtitle(User u) =>
            $"Signed in as {u.FullName} ({u.Username})  ·  {Theme.RoleName(u.Role)}  ·  {Theme.StatusName(u.Status)} - {u.Location}";

        private void ShowView(string name)
        {
            content.Controls.Clear();
            var view = views[name];
            content.Controls.Add(view);
            ((IRefreshable)view).RefreshData();
            currentView = name;

            lblSection.Text = name;
            foreach (var b in navButtons)
            {
                bool active = (string)b.Tag! == name;
                b.BackColor = active ? Theme.Primary : Theme.Sidebar;
                b.FlatAppearance.MouseOverBackColor = active ? Theme.Primary : Theme.SidebarHover;
            }
            UpdateStats();
        }

        private void RefreshAll()
        {
            lblSubtitle.Text = Subtitle(Database.CurrentUser!);
            if (views.TryGetValue(currentView, out var v)) ((IRefreshable)v).RefreshData();
            UpdateStats();
        }

        private void UpdateStats()
        {
            var me = Database.CurrentUser!;
            lblAvailable.Text = Database.Users.Count(u => u.IsActive && u.Role == Role.SalesArchitect &&
                                                          Database.CanCallNow(u) && u.Status != WorkStatus.Travelling).ToString();
            lblNew.Text = Database.Enquiries.Count(e => e.Status == EnquiryStatus.New).ToString();
            lblToday.Text = (me.CanManage
                ? Database.Appointments.Count(a => a.Start.Date == DateTime.Today)
                : Database.Appointments.Count(a => a.Start.Date == DateTime.Today && a.UserId == me.Id)).ToString();

            int unread = Database.UnreadCount(me.Id);
            lblUnread.Text = unread.ToString();
            var chatButton = navButtons.FirstOrDefault(b => (string)b.Tag! == Messages);
            if (chatButton != null) chatButton.Text = "   " + Messages + (unread > 0 ? $"   ({unread})" : "");
        }

        private void OnTimer()
        {
            // ---- automatic lock (problem C) ----
            if (IdleWatcher.Instance.IdleTime.TotalMinutes >= Database.Settings.IdleLockMinutes)
            {
                timer.Stop();
                LockedByTimeout = true;
                // close any open dialog first, then this window
                foreach (var f in Application.OpenForms.Cast<Form>().Where(f => f != this && f is not LoginForm).ToList())
                    f.Close();
                BeginInvoke(new Action(() => DialogResult = DialogResult.Retry));
                return;
            }

            int before = lastUnread;
            UpdateStats();
            lastUnread = Database.UnreadCount(Database.CurrentUser!.Id);

            // refresh "live" sections; lists with paging are refreshed only when you open them again
            if (currentView is Calendar or Messages or Team && views.TryGetValue(currentView, out var v))
                ((IRefreshable)v).RefreshData();

            if (before >= 0 && lastUnread > before && currentView != Messages)
                System.Media.SystemSounds.Asterisk.Play();   // small "you have a new message" signal
        }
    }
}
