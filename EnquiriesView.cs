using System;
using System.Collections.Generic;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BeneflexConnect
{
    /// <summary>
    /// PROBLEM A (Sales manager): "If a new enquiry comes in, I'd like to send someone to the customer straight away."
    /// New enquiry -> "Send architect" -> the app suggests the best free architect in the same city,
    /// books the visit in his calendar and notifies him in the team chat - in a few seconds.
    /// Architects see only the enquiries assigned to them.
    /// </summary>
    public class EnquiriesView : PagedGrid
    {
        private readonly ComboBox cmbStatus;
        private readonly TextBox txtSearch;
        private readonly bool manager = Database.CurrentUser!.CanManage;

        public EnquiriesView()
        {
            cmbStatus = AddComboFilter("Status", new object[] { "Open", "All", "New", "Assigned", "Visited", "Closed" }, 110);
            txtSearch = AddTextFilter("Customer / city", 180);

            if (manager) AddAction("New enquiry", Theme.Primary, (s, e) => Create(), 130);
            if (manager) AddAction("Send architect", Theme.Success, (s, e) => Assign(), 150);
            AddAction("Edit", Theme.Info, (s, e) => Edit(), 80);
            AddAction("Visited", Theme.Neutral, (s, e) => SetStatus(EnquiryStatus.Visited), 90);
            AddAction("Create project", Theme.Neutral, (s, e) => CreateProject(), 140);
            if (manager) AddAction("Delete", Theme.Danger, (s, e) => Delete(), 90);
            RowDoubleClicked += id => { if (manager) Assign(); else Edit(); };

            DataProvider = LoadTable;
        }

        private DataTable LoadTable()
        {
            string status = (string)cmbStatus.SelectedItem!, q = txtSearch.Text.Trim();
            var me = Database.CurrentUser!;

            var t = new DataTable();
            t.Columns.Add("Id", typeof(int));
            t.Columns.Add("RECEIVED");
            t.Columns.Add("CUSTOMER");
            t.Columns.Add("PHONE");
            t.Columns.Add("CITY");
            t.Columns.Add("ADDRESS");
            t.Columns.Add("REQUEST");
            t.Columns.Add("ASSIGNED TO");
            t.Columns.Add("STATUS");

            var list = Database.Enquiries
                .Where(e => manager || e.AssignedUserId == me.Id)       // least privilege
                .Where(e => status == "All" ||
                            status == "Open" && (e.Status == EnquiryStatus.New || e.Status == EnquiryStatus.Assigned) ||
                            e.Status.ToString() == status)
                .Where(e => e.CustomerName.Contains(q, StringComparison.OrdinalIgnoreCase) || e.City.Contains(q, StringComparison.OrdinalIgnoreCase))
                .OrderBy(e => e.Status).ThenByDescending(e => e.ReceivedAt);

            foreach (var e in list)
            {
                string received = e.Status == EnquiryStatus.New ? $"{Theme.Ago(e.ReceivedAt)}  (waiting!)" : e.ReceivedAt.ToString("dd MMM HH:mm");
                t.Rows.Add(e.Id, received, e.CustomerName, e.Phone, e.City, e.Address, e.Description,
                           e.AssignedUserId == null ? "-" : $"{Database.UserName(e.AssignedUserId)} ({e.AssignedAt:HH:mm})", e.Status.ToString());
            }
            return t;
        }

        private Enquiry? Selected()
        {
            var id = RequireSelection();
            return id == null ? null : Database.Enquiries.FirstOrDefault(e => e.Id == id);
        }

        private void Create()
        {
            using var f = new EnquiryEditForm();
            if (f.ShowDialog(this) != DialogResult.OK || f.Result == null) return;
            RefreshData();
            // the most common next step - offer it right away
            if (MessageBox.Show("Send an architect to this customer now?", "New enquiry", MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
            {
                using var a = new AssignEnquiryForm(f.Result);
                if (a.ShowDialog(this) == DialogResult.OK) RefreshData();
            }
        }

        private void Edit()
        {
            var e = Selected();
            if (e == null) return;
            using var f = new EnquiryEditForm(e);
            if (f.ShowDialog(this) == DialogResult.OK) RefreshData();
        }

        private void Assign()
        {
            var e = Selected();
            if (e == null) return;
            if (e.Status == EnquiryStatus.Closed) { MessageBox.Show("This enquiry is already closed.", "Send architect"); return; }
            using var f = new AssignEnquiryForm(e);
            if (f.ShowDialog(this) == DialogResult.OK) RefreshData();
        }

        private void SetStatus(EnquiryStatus status)
        {
            var e = Selected();
            if (e == null) return;
            if (e.AssignedUserId == null) { MessageBox.Show("Send an architect first.", "Visited"); return; }
            e.Status = status;
            Database.SaveData();
            Database.Log($"Enquiry #{e.Id} marked as {status}");
            RefreshData();
        }

        /// <summary>The customer said "yes" -> create the customer + the project from the enquiry.</summary>
        private void CreateProject()
        {
            var e = Selected();
            if (e == null) return;

            var client = Database.Clients.FirstOrDefault(c => c.Phone == e.Phone);
            if (client == null)
            {
                var parts = e.CustomerName.Trim().Split(' ', 2);
                client = new Client
                {
                    Id = Database.NextId(Database.Clients, c => c.Id), FirstName = parts[0], LastName = parts.Length > 1 ? parts[1] : "",
                    Phone = e.Phone, Email = e.Email, City = e.City, Address = e.Address
                };
                Database.Clients.Add(client);
            }

            var p = new Project
            {
                Id = Database.NextId(Database.Projects, x => x.Id),
                Name = $"Project {client.LastName} - {e.City}".Trim(),
                ClientId = client.Id,
                ArchitectId = e.AssignedUserId ?? Database.CurrentUser!.Id,
                City = e.City, Address = e.Address, Stage = ProjectStage.FirstVisit, CreatedAt = DateTime.Today
            };
            Database.Projects.Add(p);
            e.Status = EnquiryStatus.Closed;
            Database.SaveData();
            Database.Log($"Created project #{p.Id} from enquiry #{e.Id}");

            using var f = new ProjectEditForm(p);
            f.ShowDialog(this);
            RefreshData();
        }

        private void Delete()
        {
            var e = Selected();
            if (e == null) return;
            if (MessageBox.Show($"Delete the enquiry from {e.CustomerName}?", "Delete", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;
            Database.Enquiries.Remove(e);
            Database.SaveData();
            Database.Log($"Deleted enquiry #{e.Id} ({e.CustomerName})");
            RefreshData();
        }
    }

    /// <summary>Add / edit an enquiry (phone call, web form, walk-in customer).</summary>
    public class EnquiryEditForm : EditDialog
    {
        private readonly Enquiry? existing;
        private readonly TextBox txtName, txtPhone, txtEmail, txtCity, txtAddress, txtDescription;
        public Enquiry? Result { get; private set; }

        public EnquiryEditForm(Enquiry? enquiry = null) : base(enquiry == null ? "New enquiry" : $"Enquiry #{enquiry.Id}", 540)
        {
            existing = enquiry;
            txtName = AddField("Customer", NewTextBox("first and last name", maxLength: 80));
            txtPhone = AddField("Phone", NewTextBox("e.g. 0888123456", maxLength: 10));
            txtEmail = AddField("Email", NewTextBox("optional", maxLength: 100));
            txtCity = AddField("City", NewTextBox("e.g. Varna", maxLength: 40));
            txtAddress = AddField("Address / plot", NewTextBox(maxLength: 120));
            txtDescription = AddField("What they want", new TextBox { Multiline = true, Height = 90, Font = Theme.Input, BorderStyle = BorderStyle.FixedSingle, MaxLength = 500, ScrollBars = ScrollBars.Vertical });
            AcceptButton = null;

            if (enquiry != null)
            {
                txtName.Text = enquiry.CustomerName; txtPhone.Text = enquiry.Phone; txtEmail.Text = enquiry.Email;
                txtCity.Text = enquiry.City; txtAddress.Text = enquiry.Address; txtDescription.Text = enquiry.Description;
            }
        }

        protected override List<string> Save()
        {
            var errors = new List<string>();
            Check(errors, Validation.Name(txtName.Text, "Customer name"));
            Check(errors, Validation.Phone(txtPhone.Text));
            if (txtEmail.Text.Trim().Length > 0) Check(errors, Validation.Email(txtEmail.Text));
            Check(errors, Validation.Text(txtCity.Text, "City", 40));
            Check(errors, Validation.Text(txtAddress.Text, "Address", 120));
            Check(errors, Validation.Text(txtDescription.Text, "Description", 500, required: false));
            if (errors.Count > 0) return errors;

            var e = existing ?? new Enquiry { Id = Database.NextId(Database.Enquiries, x => x.Id), ReceivedAt = DateTime.Now };
            e.CustomerName = txtName.Text.Trim(); e.Phone = txtPhone.Text.Trim(); e.Email = txtEmail.Text.Trim();
            e.City = txtCity.Text.Trim(); e.Address = txtAddress.Text.Trim(); e.Description = txtDescription.Text.Trim();
            if (existing == null) Database.Enquiries.Add(e);
            Database.SaveData();
            if (existing == null) Database.Log($"New enquiry #{e.Id} from {e.CustomerName}");
            Result = e;
            return errors;
        }
    }

    /// <summary>
    /// Ranks the architects (free now, same city, least busy) and sends the chosen one with one click:
    /// booking in the shared calendar + chat notification with all the customer details.
    /// </summary>
    public class AssignEnquiryForm : EditDialog
    {
        private readonly Enquiry enquiry;
        private readonly ListBox lstArchitects;
        private readonly CheckBox chkBook;
        private readonly DateTimePicker dtpStart;
        private readonly NumericUpDown numMinutes;

        public AssignEnquiryForm(Enquiry e) : base($"Send an architect - {e.CustomerName}", 680)
        {
            enquiry = e;
            AddNote($"{e.CustomerName} · {e.Phone} · {e.Address}, {e.City}\n{e.Description}");

            lstArchitects = AddField("Best match first", new ListBox { Width = 500, Height = 190, Font = Theme.Body, BorderStyle = BorderStyle.FixedSingle, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 46 });
            lstArchitects.DrawItem += DrawArchitect;
            foreach (var s in Database.SuggestArchitects(e))
                lstArchitects.Items.Add(new ComboItem<Database.Suggestion>(s.User.FullName, s));

            chkBook = AddField("Calendar", NewCheckBox("Book the site visit in his/her calendar"));
            dtpStart = AddField("Visit starts", new DateTimePicker { Format = DateTimePickerFormat.Custom, CustomFormat = "dd MMM yyyy   HH:mm", Font = Theme.Body });
            numMinutes = AddField("Duration (min)", new NumericUpDown { Minimum = 15, Maximum = 480, Increment = 15, Value = 60, Font = Theme.Body });
            AddNote("The architect gets a chat notification with the customer's details immediately.");
            btnSave.Text = "Send now";
            chkBook.Checked = true;

            lstArchitects.SelectedIndexChanged += (s, ev) => SuggestTime();
            chkBook.CheckedChanged += (s, ev) => { dtpStart.Enabled = numMinutes.Enabled = chkBook.Checked; };
            if (lstArchitects.Items.Count > 0)
            {
                int current = e.AssignedUserId == null ? 0 :
                    Math.Max(0, lstArchitects.Items.Cast<ComboItem<Database.Suggestion>>().ToList().FindIndex(i => i.Value.User.Id == e.AssignedUserId));
                lstArchitects.SelectedIndex = current;
            }
            else SuggestTime();
        }

        private User? SelectedUser => (lstArchitects.SelectedItem as ComboItem<Database.Suggestion>)?.Value.User;

        /// <summary>First free moment of the architect + 30 minutes to travel, rounded to 15 minutes.</summary>
        private void SuggestTime()
        {
            DateTime t = DateTime.Now.AddMinutes(30);
            if (SelectedUser is User u) t = Database.FreeFrom(u.Id, DateTime.Now).AddMinutes(30);
            t = new DateTime(t.Year, t.Month, t.Day, t.Hour, 0, 0).AddMinutes((t.Minute / 15 + 1) * 15);
            if (t.Hour >= 18) t = t.Date.AddDays(1).AddHours(9);   // after working hours -> tomorrow morning
            dtpStart.Value = t;
        }

        private void DrawArchitect(object? sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            var s = ((ComboItem<Database.Suggestion>)lstArchitects.Items[e.Index]).Value;
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using var back = new SolidBrush(selected ? Theme.PrimarySoft : Theme.Surface);
            e.Graphics.FillRectangle(back, e.Bounds);
            using var dot = new SolidBrush(Database.CanCallNow(s.User) ? Theme.Success : Theme.Danger);
            e.Graphics.FillEllipse(dot, e.Bounds.Left + 8, e.Bounds.Top + 10, 10, 10);
            TextRenderer.DrawText(e.Graphics, $"{s.User.FullName}   ·   {Theme.StatusName(s.User.Status)} - {s.User.Location}", Theme.BodyBold,
                new Point(e.Bounds.Left + 24, e.Bounds.Top + 4), Theme.TextDark);
            TextRenderer.DrawText(e.Graphics, s.Reason, Theme.Small, new Point(e.Bounds.Left + 24, e.Bounds.Top + 24), Theme.TextMuted);
        }

        protected override List<string> Save()
        {
            var errors = new List<string>();
            var u = SelectedUser;
            if (u == null) { errors.Add("No architect is available. Ask someone to update his/her status."); return errors; }

            DateTime start = dtpStart.Value, end = start.AddMinutes((double)numMinutes.Value);
            if (chkBook.Checked)
            {
                if (start < DateTime.Now.AddMinutes(-5)) errors.Add("The visit cannot start in the past.");
                var clash = Database.FindClash(u.Id, start, end);
                if (clash != null) errors.Add($"{u.FullName} already has \"{clash.Title}\" {clash.Start:HH:mm}-{clash.End:HH:mm}. Choose another time.");
            }
            if (errors.Count > 0) return errors;

            enquiry.AssignedUserId = u.Id;
            enquiry.AssignedAt = DateTime.Now;
            enquiry.Status = EnquiryStatus.Assigned;

            string when = "";
            if (chkBook.Checked)
            {
                Database.Appointments.Add(new Appointment
                {
                    Id = Database.NextId(Database.Appointments, a => a.Id), UserId = u.Id, Type = AppointmentType.SiteVisit,
                    Title = $"First visit - {enquiry.CustomerName}", Location = $"{enquiry.Address}, {enquiry.City}",
                    Start = start, End = end, CreatedByUserId = Database.CurrentUser!.Id
                });
                when = $"\nVisit booked: {start:dd MMM HH:mm}-{end:HH:mm}.";
            }

            Database.SendDirect(u.Id, $"NEW ENQUIRY #{enquiry.Id} for you: {enquiry.CustomerName}, tel. {enquiry.Phone}\n" +
                                      $"{enquiry.Address}, {enquiry.City}\n{enquiry.Description}{when}", system: true);
            Database.Log($"Enquiry #{enquiry.Id} assigned to {u.Username}");
            return errors;
        }
    }
}
