using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace BeneflexConnect
{
    /// <summary>
    /// PROBLEM B (Sales support administrator): "see everyone's appointments all at the same time, on the same screen.
    /// That way I'd know when to call sales people without interrupting a meeting with a customer."
    ///   [ < ] [ date ] [ > ] [ Today ] [ New appointment ]     legend
    ///   [        Anna      |    Boris     |   Dimitar   | ...  ]   <- name + "Call: Yes / After 11:30"
    ///   [ 08:00 ███ meeting |             |  ████ site  |      ]
    ///   [ 09:00 ...                ----- red "now" line -----   ]
    /// Double-click an empty place = new appointment, double-click a block = edit, right-click = delete.
    /// </summary>
    public class CalendarView : UserControl, IRefreshable
    {
        private readonly DateTimePicker dtpDay;
        private readonly ScheduleBoard board;

        public CalendarView()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Background;
            Padding = new Padding(20, 10, 20, 10);

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 2, Margin = Padding.Empty };
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));

            var bar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty, Padding = new Padding(0, 4, 0, 0) };
            var btnPrev = Theme.CreateButton("<", Theme.Neutral, 44, 36);
            dtpDay = new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "dddd, dd MMM yyyy", Width = 220, Font = Theme.Body, Margin = new Padding(0, 6, 8, 0) };
            var btnNext = Theme.CreateButton(">", Theme.Neutral, 44, 36);
            var btnToday = Theme.CreateButton("Today", Theme.Info, 80, 36);
            var btnNew = Theme.CreateButton("New appointment", Theme.Primary, 170, 36);
            btnPrev.Margin = btnNext.Margin = btnToday.Margin = new Padding(0, 0, 8, 0);
            bar.Controls.AddRange(new Control[] { btnPrev, dtpDay, btnNext, btnToday, btnNew });

            // legend
            foreach (AppointmentType t in Enum.GetValues<AppointmentType>())
            {
                var chip = new Label { Text = "■ " + Theme.TypeName(t), ForeColor = Theme.TypeColor(t), Font = Theme.SmallBold, AutoSize = true, Margin = new Padding(10, 12, 0, 0) };
                bar.Controls.Add(chip);
            }

            var card = Theme.CreateCard();
            card.Dock = DockStyle.Fill;
            card.Padding = new Padding(1);
            board = new ScheduleBoard { Dock = DockStyle.Fill };
            card.Controls.Add(board);

            root.Controls.Add(bar, 0, 0);
            root.Controls.Add(card, 0, 1);
            Controls.Add(root);

            dtpDay.Value = DateTime.Today;
            dtpDay.ValueChanged += (s, e) => RefreshData();
            btnPrev.Click += (s, e) => dtpDay.Value = dtpDay.Value.AddDays(-1);
            btnNext.Click += (s, e) => dtpDay.Value = dtpDay.Value.AddDays(1);
            btnToday.Click += (s, e) => dtpDay.Value = DateTime.Today;
            btnNew.Click += (s, e) => board.NewAppointment(Database.CurrentUser!.IsSales ? Database.CurrentUser.Id : (int?)null,
                                                             dtpDay.Value.Date.AddHours(Math.Max(DateTime.Now.Hour + 1, 9)));
        }

        public void RefreshData()
        {
            board.Day = dtpDay.Value.Date;
            board.Invalidate();
        }
    }

    /// <summary>The painted day grid. One column per person, one row per hour.</summary>
    public class ScheduleBoard : Panel
    {
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public DateTime Day { get; set; } = DateTime.Today;
        private const int StartHour = 7, EndHour = 20, Gutter = 64, HeaderHeight = 58;
        private readonly ToolTip tip = new ToolTip { InitialDelay = 300 };
        private Appointment? hovered;

        public ScheduleBoard()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Theme.Surface;
            MouseDoubleClick += OnDoubleClick;
            MouseUp += OnMouseUp;
            MouseMove += OnMouseMove;
        }

        private List<User> People => Database.SalesTeam.ToList();
        private float ColumnWidth => People.Count == 0 ? 0 : (Width - Gutter) / (float)People.Count;
        private float HourHeight => Math.Max(32f, (Height - HeaderHeight - 4) / (float)(EndHour - StartHour));

        private float YOf(DateTime t) => HeaderHeight + (float)((t - Day.AddHours(StartHour)).TotalHours * HourHeight);

        private RectangleF BlockRect(Appointment a, int column)
        {
            DateTime s = a.Start < Day.AddHours(StartHour) ? Day.AddHours(StartHour) : a.Start;
            DateTime e = a.End > Day.AddHours(EndHour) ? Day.AddHours(EndHour) : a.End;
            float x = Gutter + column * ColumnWidth;
            return new RectangleF(x + 4, YOf(s) + 1, ColumnWidth - 8, Math.Max(18, YOf(e) - YOf(s) - 2));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var people = People;
            float cw = ColumnWidth, hh = HourHeight;

            using var gridPen = new Pen(Theme.Border);
            using var halfPen = new Pen(Color.FromArgb(243, 244, 246)) { DashStyle = DashStyle.Dot };

            // hour lines + labels
            for (int h = StartHour; h <= EndHour; h++)
            {
                float y = HeaderHeight + (h - StartHour) * hh;
                g.DrawLine(gridPen, Gutter, y, Width, y);
                if (h < EndHour) g.DrawLine(halfPen, Gutter, y + hh / 2, Width, y + hh / 2);
                TextRenderer.DrawText(g, $"{h:00}:00", Theme.Small, new Point(10, (int)y - 8), Theme.TextMuted);
            }

            // columns + header (name + "can I call?")
            for (int i = 0; i < people.Count; i++)
            {
                var u = people[i];
                float x = Gutter + i * cw;
                g.DrawLine(gridPen, x, 0, x, Height);
                bool me = u.Id == Database.CurrentUser?.Id;
                var nameRect = new Rectangle((int)x + 6, 6, (int)cw - 12, 22);
                TextRenderer.DrawText(g, u.FullName + (me ? " (me)" : ""), Theme.BodyBold, nameRect, Theme.TextDark, TextFormatFlags.EndEllipsis);

                if (Day == DateTime.Today)
                {
                    string advice = Database.CallAdvice(u);
                    Color c = advice.StartsWith("Yes") ? Theme.Success : advice.StartsWith("After") ? Theme.Warning : Theme.Danger;
                    TextRenderer.DrawText(g, "Call: " + advice, Theme.SmallBold, new Rectangle((int)x + 6, 30, (int)cw - 12, 20), c, TextFormatFlags.EndEllipsis);
                }
                else
                    TextRenderer.DrawText(g, $"{Database.AppointmentsOf(u.Id, Day).Count()} appointment(s)", Theme.Small,
                        new Rectangle((int)x + 6, 30, (int)cw - 12, 20), Theme.TextMuted, TextFormatFlags.EndEllipsis);
            }
            g.DrawLine(gridPen, 0, HeaderHeight, Width, HeaderHeight);

            if (people.Count == 0)
            {
                TextRenderer.DrawText(g, "No active sales people.", Theme.Body, new Point(Gutter + 10, HeaderHeight + 10), Theme.TextMuted);
                return;
            }

            // appointment blocks
            for (int i = 0; i < people.Count; i++)
            {
                foreach (var a in Database.AppointmentsOf(people[i].Id, Day))
                {
                    if (a.End <= Day.AddHours(StartHour) || a.Start >= Day.AddHours(EndHour)) continue;
                    var r = BlockRect(a, i);
                    Color c = Theme.TypeColor(a.Type);
                    bool past = a.End < DateTime.Now;
                    using var fill = new SolidBrush(Color.FromArgb(past ? 70 : 200, c));
                    using var border = new Pen(a == hovered ? Theme.TextDark : c, a == hovered ? 2 : 1);
                    using var path = Rounded(r, 6);
                    g.FillPath(fill, path);
                    g.DrawPath(border, path);

                    string text = $"{a.Start:HH:mm}-{a.End:HH:mm}  {a.Title}" + (r.Height > 40 ? $"\n{a.Location}" : "");
                    TextRenderer.DrawText(g, text, Theme.Small, Rectangle.Round(RectangleF.Inflate(r, -6, -3)), Color.White,
                        TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis);
                }
            }

            // red line = now
            if (Day == DateTime.Today && DateTime.Now.Hour >= StartHour && DateTime.Now.Hour < EndHour)
            {
                float y = YOf(DateTime.Now);
                using var now = new Pen(Theme.Danger, 2);
                g.DrawLine(now, Gutter, y, Width, y);
                g.FillEllipse(Brushes.Red, Gutter - 5, y - 5, 10, 10);
            }
        }

        private static GraphicsPath Rounded(RectangleF r, float radius)
        {
            var p = new GraphicsPath();
            float d = radius * 2;
            p.AddArc(r.Left, r.Top, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        // ---------- hit testing ----------
        private (User? user, Appointment? appointment, DateTime time) HitTest(Point pt)
        {
            var people = People;
            if (pt.X < Gutter || pt.Y < HeaderHeight || people.Count == 0) return (null, null, Day);
            int col = Math.Min(people.Count - 1, (int)((pt.X - Gutter) / ColumnWidth));
            var u = people[col];

            foreach (var a in Database.AppointmentsOf(u.Id, Day))
                if (BlockRect(a, col).Contains(pt)) return (u, a, a.Start);

            double hours = (pt.Y - HeaderHeight) / HourHeight;
            var time = Day.AddHours(StartHour).AddMinutes(Math.Floor(hours * 2) * 30);   // snap to 30 min
            return (u, null, time);
        }

        private void OnMouseMove(object? sender, MouseEventArgs e)
        {
            var hit = HitTest(e.Location).appointment;
            if (hit == hovered) return;
            hovered = hit;
            Cursor = hit != null ? Cursors.Hand : Cursors.Default;
            tip.SetToolTip(this, hit == null ? "" :
                $"{hit.Title}\n{Theme.TypeName(hit.Type)}  ·  {hit.Start:HH:mm}-{hit.End:HH:mm}\n{hit.Location}\n" +
                (hit.ProjectId is int pid ? $"Project: {Database.GetProject(pid)?.Name}\n" : "") +
                (hit.DoNotDisturb ? "Do not call during this appointment." : "OK to call."));
            Invalidate();
        }

        private void OnDoubleClick(object? sender, MouseEventArgs e)
        {
            var (user, a, time) = HitTest(e.Location);
            if (a != null) EditAppointment(a);
            else if (user != null) NewAppointment(user.Id, time);
        }

        private void OnMouseUp(object? sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Right) return;
            var a = HitTest(e.Location).appointment;
            if (a == null) return;
            var menu = new ContextMenuStrip();
            menu.Items.Add("Edit", null, (s, ev) => EditAppointment(a));
            menu.Items.Add("Delete", null, (s, ev) => DeleteAppointment(a));
            menu.Show(this, e.Location);
        }

        private static bool CanChange(Appointment a)
        {
            var me = Database.CurrentUser!;
            return me.CanManage || a.UserId == me.Id || a.CreatedByUserId == me.Id;
        }

        public void NewAppointment(int? userId, DateTime start)
        {
            var me = Database.CurrentUser!;
            if (!me.CanManage && userId != null && userId != me.Id)
            {
                MessageBox.Show("You can add appointments only to your own calendar.\nAsk sales support to book a colleague.", "Calendar");
                return;
            }
            using var f = new AppointmentEditForm(null, userId, start);
            if (f.ShowDialog(FindForm()) == DialogResult.OK) Invalidate();
        }

        private void EditAppointment(Appointment a)
        {
            if (!CanChange(a)) { MessageBox.Show("You can only view this appointment.", "Calendar"); return; }
            using var f = new AppointmentEditForm(a, a.UserId, a.Start);
            if (f.ShowDialog(FindForm()) == DialogResult.OK) Invalidate();
        }

        private void DeleteAppointment(Appointment a)
        {
            if (!CanChange(a)) { MessageBox.Show("You cannot delete this appointment.", "Calendar"); return; }
            if (MessageBox.Show($"Delete \"{a.Title}\" ({a.Start:HH:mm})?", "Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            Database.Appointments.Remove(a);
            Database.SaveData();
            if (a.UserId != Database.CurrentUser!.Id)
                Database.SendDirect(a.UserId, $"Appointment cancelled: {a.Title}, {a.Start:dd MMM HH:mm}", system: true);
            Database.Log($"Deleted appointment #{a.Id}");
            Invalidate();
        }
    }

    /// <summary>Add / edit an appointment in the shared calendar.</summary>
    public class AppointmentEditForm : EditDialog
    {
        private readonly Appointment? existing;
        private readonly ComboBox cmbPerson, cmbType, cmbProject;
        private readonly TextBox txtTitle, txtLocation;
        private readonly DateTimePicker dtpDate, dtpStart, dtpEnd;

        public AppointmentEditForm(Appointment? a, int? userId, DateTime start) : base(a == null ? "New appointment" : "Edit appointment", 540)
        {
            existing = a;
            var me = Database.CurrentUser!;

            cmbPerson = AddField("Person", new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Body });
            foreach (var u in Database.SalesTeam) cmbPerson.Items.Add(new ComboItem<User>(u.FullName, u));
            cmbPerson.Enabled = me.CanManage;      // architects book only themselves

            txtTitle = AddField("Title", NewTextBox("e.g. Design review with the customer", maxLength: 80));
            cmbType = AddField("Type", new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Body });
            foreach (var t in Enum.GetValues<AppointmentType>()) cmbType.Items.Add(new ComboItem<AppointmentType>(Theme.TypeName(t), t));

            dtpDate = AddField("Date", NewDatePicker());
            dtpStart = AddField("From", new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm", ShowUpDown = true, Font = Theme.Body });
            dtpEnd = AddField("To", new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "HH:mm", ShowUpDown = true, Font = Theme.Body });
            txtLocation = AddField("Location", NewTextBox("address or \"Office\"", maxLength: 120));
            cmbProject = AddField("Project", new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Body });
            cmbProject.Items.Add(new ComboItem<Project?>("(none)", null));
            foreach (var p in Database.Projects.OrderBy(p => p.Name)) cmbProject.Items.Add(new ComboItem<Project?>(p.Name, p));
            AddNote("Customer meetings, site visits and internal meetings are shown as \"do not call\" to the whole team.");

            // ---- values ----
            int person = a?.UserId ?? userId ?? (me.IsSales ? me.Id : Database.SalesTeam.FirstOrDefault()?.Id ?? 0);
            cmbPerson.SelectedIndex = Math.Max(0, cmbPerson.Items.Cast<ComboItem<User>>().ToList().FindIndex(i => i.Value.Id == person));
            txtTitle.Text = a?.Title ?? "";
            cmbType.SelectedIndex = (int)(a?.Type ?? AppointmentType.CustomerMeeting);
            dtpDate.Value = (a?.Start ?? start).Date;
            dtpStart.Value = a?.Start ?? start;
            dtpEnd.Value = a?.End ?? start.AddHours(1);
            txtLocation.Text = a?.Location ?? "";
            cmbProject.SelectedIndex = Math.Max(0, cmbProject.Items.Cast<ComboItem<Project?>>().ToList().FindIndex(i => i.Value?.Id == a?.ProjectId && a?.ProjectId != null));

            // choosing a project fills the location
            cmbProject.SelectedIndexChanged += (s, e) =>
            {
                if ((cmbProject.SelectedItem as ComboItem<Project?>)?.Value is Project p && txtLocation.Text.Trim() == "")
                    txtLocation.Text = $"{p.Address}, {p.City}";
            };
        }

        protected override List<string> Save()
        {
            var errors = new List<string>();
            var user = (cmbPerson.SelectedItem as ComboItem<User>)?.Value;
            DateTime start = dtpDate.Value.Date + dtpStart.Value.TimeOfDay;
            DateTime end = dtpDate.Value.Date + dtpEnd.Value.TimeOfDay;
            start = start.AddSeconds(-start.Second); end = end.AddSeconds(-end.Second);

            if (user == null) errors.Add("Choose a person.");
            Check(errors, Validation.Text(txtTitle.Text, "Title", 80));
            Check(errors, Validation.Text(txtLocation.Text, "Location", 120));
            if (end <= start) errors.Add("The end time must be after the start time.");
            if ((end - start).TotalHours > 12) errors.Add("An appointment cannot be longer than 12 hours.");
            if (existing == null && start < DateTime.Now.AddMinutes(-30)) errors.Add("You cannot book an appointment in the past.");
            if (user != null && end > start)
            {
                var clash = Database.FindClash(user.Id, start, end, existing?.Id ?? 0);
                if (clash != null) errors.Add($"{user.FullName} already has \"{clash.Title}\" from {clash.Start:HH:mm} to {clash.End:HH:mm}.");
            }
            if (errors.Count > 0) return errors;

            var me = Database.CurrentUser!;
            var a = existing ?? new Appointment { Id = Database.NextId(Database.Appointments, x => x.Id), CreatedByUserId = me.Id };
            a.UserId = user!.Id;
            a.Title = txtTitle.Text.Trim();
            a.Type = ((ComboItem<AppointmentType>)cmbType.SelectedItem!).Value;
            a.Start = start;
            a.End = end;
            a.Location = txtLocation.Text.Trim();
            a.ProjectId = (cmbProject.SelectedItem as ComboItem<Project?>)?.Value?.Id;
            if (existing == null) Database.Appointments.Add(a);
            Database.SaveData();

            // tell the person that someone else changed his calendar
            if (a.UserId != me.Id)
                Database.SendDirect(a.UserId, $"{(existing == null ? "New appointment" : "Appointment changed")}: {a.Title}, {a.Start:dd MMM HH:mm}-{a.End:HH:mm}, {a.Location}", system: true);
            Database.Log($"{(existing == null ? "Created" : "Edited")} appointment #{a.Id} for {user.Username}");
            return errors;
        }
    }
}
