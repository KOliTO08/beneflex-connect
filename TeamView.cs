using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;

namespace BeneflexConnect
{
    /// <summary>
    /// PROBLEM A (Sales manager): "it's hard to know where the sales team are".
    /// Shows every architect: status, location, city, what he is doing now (from the calendar)
    /// and whether he can be phoned right now (PROBLEM B).
    /// </summary>
    public class TeamView : PagedGrid
    {
        private readonly ComboBox cmbCity, cmbStatus, cmbCall;

        public TeamView()
        {
            // cities of the team (read once - the list is short)
            var cities = Database.SalesTeam.Select(u => u.City).Where(c => c != "").Distinct().OrderBy(c => c).Select(c => (object)c);
            cmbCity = AddComboFilter("City", new object[] { "All" }.Concat(cities).ToArray(), 120);
            cmbStatus = AddComboFilter("Status", new object[] { "All" }.Concat(Enum.GetValues<WorkStatus>().Select(s => (object)Theme.StatusName(s))).ToArray(), 140);
            cmbCall = AddComboFilter("Can call now", new object[] { "All", "Yes", "No" }, 80);

            AddAction("Update my status", Theme.Primary, (s, e) => UpdateMyStatus(), 170);
            AddAction("Send message", Theme.Info, (s, e) => SendMessage(), 140);
            AddAction("Call", Theme.Success, (s, e) => Call(), 90);
            RowDoubleClicked += id => SendMessage();

            DataProvider = LoadTable;
        }

        private DataTable LoadTable()
        {
            string city = (string)cmbCity.SelectedItem!, status = (string)cmbStatus.SelectedItem!, call = (string)cmbCall.SelectedItem!;

            var t = new DataTable();
            t.Columns.Add("Id", typeof(int));
            t.Columns.Add("NAME");
            t.Columns.Add("ROLE");
            t.Columns.Add("STATUS");
            t.Columns.Add("LOCATION");
            t.Columns.Add("CITY");
            t.Columns.Add("NOW (CALENDAR)");
            t.Columns.Add("CALL?");
            t.Columns.Add("PHONE");
            t.Columns.Add("UPDATED");

            foreach (var u in Database.SalesTeam)
            {
                if (city != "All" && u.City != city) continue;
                if (status != "All" && Theme.StatusName(u.Status) != status) continue;
                bool canCall = Database.CanCallNow(u);
                if (call == "Yes" && !canCall || call == "No" && canCall) continue;

                var now = Database.CurrentAppointment(u.Id, DateTime.Now);
                var next = Database.AppointmentsOf(u.Id, DateTime.Today).FirstOrDefault(a => a.Start > DateTime.Now);
                string nowText = now != null ? $"{now.Title} (until {now.End:HH:mm})"
                               : next != null ? $"free · next {next.Start:HH:mm} {next.Title}" : "free for the rest of the day";

                t.Rows.Add(u.Id, u.FullName, Theme.RoleName(u.Role), Theme.StatusName(u.Status), u.Location, u.City,
                           nowText, Database.CallAdvice(u), u.Phone, Theme.Ago(u.StatusUpdatedAt));
            }
            return t;
        }

        private void UpdateMyStatus()
        {
            using var f = new MyStatusForm();
            if (f.ShowDialog(this) == DialogResult.OK) RefreshData();
        }

        private void SendMessage()
        {
            if (RequireSelection() is not int id || Database.GetUser(id) is not User u) return;
            if (u.Id == Database.CurrentUser!.Id) { MessageBox.Show("This is you :)", "Message"); return; }
            using var f = new QuickMessageForm(u);
            f.ShowDialog(this);
        }

        private void Call()
        {
            if (RequireSelection() is not int id || Database.GetUser(id) is not User u) return;
            string advice = Database.CallAdvice(u);
            if (!Database.CanCallNow(u))
            {
                // problem B: do not interrupt a meeting with a customer
                var answer = MessageBox.Show($"{u.FullName} is busy right now ({advice}).\n\n" +
                    "Send a chat message instead? He/she will see it after the meeting.",
                    "Do not disturb", MessageBoxButtons.YesNoCancel, MessageBoxIcon.Information);
                if (answer == DialogResult.Yes) { using var f = new QuickMessageForm(u); f.ShowDialog(this); }
                if (answer != DialogResult.No) return;
            }
            MessageBox.Show($"Call {u.FullName}:\n\n{u.Phone}", "Call", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
    }

    /// <summary>The logged-in employee tells the team where he is (one tap on the tablet).</summary>
    public class MyStatusForm : EditDialog
    {
        private readonly ComboBox cmbStatus;
        private readonly TextBox txtLocation, txtCity;

        public MyStatusForm() : base("Where am I / what am I doing?", 520)
        {
            var me = Database.CurrentUser!;
            cmbStatus = AddField("Status", new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Input });
            foreach (var s in Enum.GetValues<WorkStatus>()) cmbStatus.Items.Add(new ComboItem<WorkStatus>(Theme.StatusName(s), s));
            txtLocation = AddField("Location", NewTextBox("e.g. Site: 14 Primorski Blvd", maxLength: 80));
            txtCity = AddField("City", NewTextBox("e.g. Varna", maxLength: 40));
            AddNote("The sales manager uses this to send the nearest free architect to a new customer.\n" +
                    "\"With customer\" means: please do not call me now.");

            cmbStatus.SelectedIndex = (int)me.Status;
            txtLocation.Text = me.Location;
            txtCity.Text = me.City;
            cmbStatus.SelectedIndexChanged += (s, e) =>
            {
                var st = ((ComboItem<WorkStatus>)cmbStatus.SelectedItem!).Value;
                if (st is WorkStatus.InOffice or WorkStatus.Available && txtLocation.Text.StartsWith("Site")) txtLocation.Text = "Office";
            };
        }

        protected override List<string> Save()
        {
            var errors = new List<string>();
            Check(errors, Validation.Text(txtLocation.Text, "Location", 80));
            Check(errors, Validation.Text(txtCity.Text, "City", 40));
            if (errors.Count > 0) return errors;

            var me = Database.CurrentUser!;
            me.Status = ((ComboItem<WorkStatus>)cmbStatus.SelectedItem!).Value;
            me.Location = txtLocation.Text.Trim();
            me.City = txtCity.Text.Trim();
            me.StatusUpdatedAt = DateTime.Now;
            Database.SaveData();
            return errors;
        }
    }

    /// <summary>Short direct message to one colleague (instead of an e-mail - problem E).</summary>
    public class QuickMessageForm : EditDialog
    {
        private readonly User to;
        private readonly TextBox txtText;

        public QuickMessageForm(User to, string text = "") : base($"Message to {to.FullName}", 560)
        {
            this.to = to;
            txtText = AddField("Message", new TextBox { Multiline = true, Height = 120, Font = Theme.Input, BorderStyle = BorderStyle.FixedSingle, MaxLength = 1000, ScrollBars = ScrollBars.Vertical });
            txtText.Text = text;
            AddNote($"{to.FullName} is now: {Theme.StatusName(to.Status)} - {to.Location}. {Database.CallAdvice(to)}.");
            AcceptButton = null;   // Enter = new line in the message
            btnSave.Text = "Send";
        }

        protected override List<string> Save()
        {
            var errors = new List<string>();
            Check(errors, Validation.Text(txtText.Text, "Message", 1000));
            if (errors.Count > 0) return errors;
            Database.SendDirect(to.Id, txtText.Text.Trim());
            return errors;
        }
    }
}
