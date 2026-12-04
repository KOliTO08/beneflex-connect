using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BeneflexConnect
{
    /// <summary>
    /// PROBLEM C: who logged in, who failed, who deleted or uploaded something - and when.
    /// Visible only for the administrator and the general manager.
    /// </summary>
    public class AuditView : PagedGrid
    {
        private readonly TextBox txtUser, txtAction;
        private readonly ComboBox cmbPeriod;

        public AuditView()
        {
            txtUser = AddTextFilter("User", 120);
            txtAction = AddTextFilter("Action contains", 180);
            cmbPeriod = AddComboFilter("Period", new object[] { "Today", "Last 7 days", "Last 30 days", "All" }, 120);

            AddAction("Only failed logins", Theme.Danger, (s, e) => { txtAction.Text = "Failed"; }, 170);
            AddAction("Export CSV", Theme.Neutral, (s, e) => Export(), 120);

            DataProvider = LoadTable;
        }

        private IEnumerable<AuditEntry> Filtered()
        {
            string user = txtUser.Text.Trim(), action = txtAction.Text.Trim();
            DateTime from = (string)cmbPeriod.SelectedItem! switch
            {
                "Today" => DateTime.Today,
                "Last 7 days" => DateTime.Today.AddDays(-7),
                "Last 30 days" => DateTime.Today.AddDays(-30),
                _ => DateTime.MinValue
            };
            return Database.Audit.Where(a => a.Time >= from &&
                                             a.Username.Contains(user, StringComparison.OrdinalIgnoreCase) &&
                                             a.Action.Contains(action, StringComparison.OrdinalIgnoreCase))
                                 .OrderByDescending(a => a.Time);
        }

        private DataTable LoadTable()
        {
            var t = new DataTable();
            t.Columns.Add("TIME");
            t.Columns.Add("USER");
            t.Columns.Add("ACTION");
            foreach (var a in Filtered()) t.Rows.Add(a.Time.ToString("dd MMM yyyy  HH:mm:ss"), a.Username, a.Action);
            return t;
        }

        private void Export()
        {
            using var dlg = new SaveFileDialog { Filter = "CSV file|*.csv", FileName = $"audit_{DateTime.Today:yyyyMMdd}.csv" };
            if (dlg.ShowDialog(this) != DialogResult.OK) return;
            var lines = new List<string> { "Time;User;Action" };
            lines.AddRange(Filtered().Select(a => $"{a.Time:yyyy-MM-dd HH:mm:ss};{a.Username};\"{a.Action.Replace("\"", "\"\"")}\""));
            File.WriteAllLines(dlg.FileName, lines);
            Database.Log("Exported the audit log");
        }
    }

    /// <summary>Administrator settings: shared storage folder + security options.</summary>
    public class SettingsForm : EditDialog
    {
        private readonly TextBox txtStorage;
        private readonly NumericUpDown numIdle, numFailed, numLockout;

        public SettingsForm() : base("Settings", 620)
        {
            var row = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            txtStorage = new TextBox { Width = 330, Font = Theme.Body, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 4, 8, 0) };
            var btnBrowse = Theme.CreateButton("Browse...", Theme.Neutral, 100, 30);
            btnBrowse.Margin = Padding.Empty;
            row.Controls.Add(txtStorage);
            row.Controls.Add(btnBrowse);
            AddField("Shared media folder", row);
            AddNote("Choose a OneDrive / SharePoint / network (NAS) folder so that every laptop, tablet and phone sees the same photos. " +
                    "Existing Project_xxxx folders must be copied to the new place.");

            numIdle = AddField("Auto-lock after (min)", new NumericUpDown { Minimum = 1, Maximum = 60, Font = Theme.Body });
            numFailed = AddField("Wrong passwords", new NumericUpDown { Minimum = 3, Maximum = 10, Font = Theme.Body });
            numLockout = AddField("Lock account (min)", new NumericUpDown { Minimum = 1, Maximum = 1440, Font = Theme.Body });
            AddNote("The data file is always encrypted (AES-256); the key is protected by the Windows account (DPAPI).");

            var s = Database.Settings;
            txtStorage.Text = s.StoragePath;
            numIdle.Value = s.IdleLockMinutes;
            numFailed.Value = s.MaxFailedLogins;
            numLockout.Value = s.LockoutMinutes;

            btnBrowse.Click += (o, e) =>
            {
                using var dlg = new FolderBrowserDialog { SelectedPath = txtStorage.Text };
                if (dlg.ShowDialog(this) == DialogResult.OK) txtStorage.Text = dlg.SelectedPath;
            };
        }

        protected override List<string> Save()
        {
            var errors = new List<string>();
            string path = txtStorage.Text.Trim();
            if (path.Length == 0) errors.Add("Choose the media folder.");
            else
            {
                try
                {
                    Directory.CreateDirectory(path);
                    string test = Path.Combine(path, ".write_test");
                    File.WriteAllText(test, "ok");
                    File.Delete(test);
                }
                catch (Exception ex) { errors.Add("The application cannot write to this folder: " + ex.Message); }
            }
            if (errors.Count > 0) return errors;

            var s = Database.Settings;
            s.StoragePath = path;
            s.IdleLockMinutes = (int)numIdle.Value;
            s.MaxFailedLogins = (int)numFailed.Value;
            s.LockoutMinutes = (int)numLockout.Value;
            Database.SaveSettings();
            Database.Log("Changed the settings");
            return errors;
        }
    }
}
