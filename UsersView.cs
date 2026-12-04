using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;

namespace BeneflexConnect
{
    /// <summary>Employees - visible ONLY for the administrator (IT person).</summary>
    public class UsersView : PagedGrid
    {
        private readonly ComboBox cmbRole;
        private readonly TextBox txtSearch;

        public UsersView()
        {
            txtSearch = AddTextFilter("Name / username", 180);
            cmbRole = AddComboFilter("Role", new object[] { "All" }.Concat(Enum.GetValues<Role>().Select(r => (object)Theme.RoleName(r))).ToArray(), 160);

            AddAction("New", Theme.Primary, (s, e) => Create());
            AddAction("Edit", Theme.Info, (s, e) => Edit());
            AddAction("Unlock", Theme.Warning, (s, e) => Unlock());
            AddAction("Delete", Theme.Danger, (s, e) => Delete());
            RowDoubleClicked += id => Edit();

            DataProvider = LoadTable;
        }

        private DataTable LoadTable()
        {
            string q = txtSearch.Text.Trim(), role = (string)cmbRole.SelectedItem!;

            var t = new DataTable();
            t.Columns.Add("Id", typeof(int));
            t.Columns.Add("USERNAME");
            t.Columns.Add("NAME");
            t.Columns.Add("ROLE");
            t.Columns.Add("CITY");
            t.Columns.Add("PHONE");
            t.Columns.Add("EMAIL");
            t.Columns.Add("STATUS");

            foreach (var u in Database.Users
                         .Where(u => u.Username.Contains(q, StringComparison.OrdinalIgnoreCase) || u.FullName.Contains(q, StringComparison.OrdinalIgnoreCase))
                         .Where(u => role == "All" || Theme.RoleName(u.Role) == role)
                         .OrderBy(u => u.Username))
            {
                string status = !u.IsActive ? "Inactive" : u.IsLocked ? "Locked" : "Active";
                t.Rows.Add(u.Id, u.Username, u.FullName, Theme.RoleName(u.Role), u.City, u.Phone, u.Email, status);
            }
            return t;
        }

        private User? Selected()
        {
            var id = RequireSelection();
            return id == null ? null : Database.GetUser(id.Value);
        }

        private void Create()
        {
            using var f = new UserEditForm();
            if (f.ShowDialog(this) == DialogResult.OK) RefreshData();
        }

        private void Edit()
        {
            var u = Selected();
            if (u == null) return;
            using var f = new UserEditForm(u);
            if (f.ShowDialog(this) == DialogResult.OK) RefreshData();
        }

        private void Unlock()
        {
            var u = Selected();
            if (u == null) return;
            u.LockedUntil = null;
            u.FailedLogins = 0;
            Database.SaveData();
            Database.Log($"Unlocked account {u.Username}");
            MessageBox.Show($"{u.Username} can log in again.", "Unlock");
            RefreshData();
        }

        private void Delete()
        {
            var u = Selected();
            if (u == null) return;

            if (u.Id == Database.CurrentUser?.Id)
            {
                MessageBox.Show("You cannot delete your own account.", "Cannot delete", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            // history must keep the person -> deactivate instead
            int used = Database.Projects.Count(p => p.ArchitectId == u.Id) + Database.Appointments.Count(a => a.UserId == u.Id) +
                       Database.Enquiries.Count(e => e.AssignedUserId == u.Id) + Database.Media.Count(m => m.UploadedByUserId == u.Id);
            if (used > 0)
            {
                MessageBox.Show($"{u.Username} is used in {used} project(s) / appointment(s) / file(s) and must stay in the database.\n" +
                                "Edit the employee and untick \"Active\" instead - he/she will not be able to log in.",
                    "Cannot delete", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }

            if (MessageBox.Show($"Delete employee {u.FullName} ({u.Username})?", "Delete employee", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            Database.Users.Remove(u);
            Database.SaveData();
            Database.Log($"Deleted employee {u.Username}");
            RefreshData();
        }
    }

    /// <summary>Add / edit an employee account (administrator only).</summary>
    public class UserEditForm : EditDialog
    {
        private readonly User? existing;
        private readonly TextBox txtUsername, txtPassword, txtFirst, txtLast, txtPhone, txtEmail, txtCity;
        private readonly ComboBox cmbRole;
        private readonly CheckBox chkActive;

        public UserEditForm(User? user = null) : base(user == null ? "New employee" : "Edit employee")
        {
            existing = user;

            txtUsername = AddField("Username", NewTextBox("e.g. ivan.petrov", maxLength: 20));
            txtPassword = AddField("Password", NewTextBox(user == null ? "min. 8 characters, letters + digits" : "leave empty to keep current", password: true));
            txtFirst = AddField("First name", NewTextBox(maxLength: 50));
            txtLast = AddField("Last name", NewTextBox(maxLength: 50));
            txtPhone = AddField("Phone", NewTextBox("e.g. 0888123456", maxLength: 10));
            txtEmail = AddField("Email", NewTextBox("name@beneflex.com"));
            txtCity = AddField("City (base)", NewTextBox("e.g. Varna", maxLength: 40));
            cmbRole = AddField("Role", new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Body });
            foreach (var r in Enum.GetValues<Role>()) cmbRole.Items.Add(new ComboItem<Role>(Theme.RoleName(r), r));
            chkActive = AddField("Account", NewCheckBox("Active (can log in)"));
            AddNote("Inactive employees cannot log in but stay in the database with their projects and appointments.");

            if (user != null)
            {
                txtUsername.Text = user.Username; txtFirst.Text = user.FirstName; txtLast.Text = user.LastName;
                txtPhone.Text = user.Phone; txtEmail.Text = user.Email; txtCity.Text = user.City;
                cmbRole.SelectedIndex = (int)user.Role;
                chkActive.Checked = user.IsActive;

                // the administrator must not lock himself out
                if (user.Id == Database.CurrentUser?.Id) { chkActive.Enabled = false; cmbRole.Enabled = false; }
            }
            else
            {
                cmbRole.SelectedIndex = (int)Role.SalesArchitect;
                chkActive.Checked = true;
            }
        }

        protected override List<string> Save()
        {
            var errors = new List<string>();
            string username = txtUsername.Text.Trim();

            Check(errors, Validation.Username(username));
            if (Database.Users.Any(u => u.Username.Equals(username, StringComparison.OrdinalIgnoreCase) && u.Id != existing?.Id))
                errors.Add("This username is already taken.");
            if (existing == null || txtPassword.Text.Length > 0)
                Check(errors, Validation.Password(txtPassword.Text));
            Check(errors, Validation.Name(txtFirst.Text, "First name"));
            Check(errors, Validation.Name(txtLast.Text, "Last name"));
            Check(errors, Validation.Phone(txtPhone.Text));
            Check(errors, Validation.Email(txtEmail.Text));
            Check(errors, Validation.Text(txtCity.Text, "City", 40));
            if (errors.Count > 0) return errors;

            var u = existing ?? new User { Id = Database.NextId(Database.Users, x => x.Id) };
            u.Username = username;
            if (txtPassword.Text.Length > 0) u.PasswordHash = PasswordHasher.Hash(txtPassword.Text);
            u.FirstName = txtFirst.Text.Trim();
            u.LastName = txtLast.Text.Trim();
            u.Phone = txtPhone.Text.Trim();
            u.Email = txtEmail.Text.Trim();
            u.City = txtCity.Text.Trim();
            u.Role = ((ComboItem<Role>)cmbRole.SelectedItem!).Value;
            u.IsActive = chkActive.Checked;

            if (existing == null) Database.Users.Add(u);
            Database.SaveData();
            Database.Log($"{(existing == null ? "Created" : "Edited")} employee {u.Username} ({u.Role})" +
                         (existing != null && txtPassword.Text.Length > 0 ? " - password changed" : ""));
            return errors;
        }
    }
}
