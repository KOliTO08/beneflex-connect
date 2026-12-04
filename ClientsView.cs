using System;
using System.Collections.Generic;
using System.Data;
using System.Linq;
using System.Windows.Forms;

namespace BeneflexConnect
{
    /// <summary>
    /// Customers. Managers see everybody; an architect sees only the customers of his own projects
    /// (PROBLEM C - personal data is shown only to the people who need it).
    /// </summary>
    public class ClientsView : PagedGrid
    {
        private readonly TextBox txtName, txtCity;
        private readonly bool manager = Database.CurrentUser!.CanManage;

        public ClientsView()
        {
            txtName = AddTextFilter("Name");
            txtCity = AddTextFilter("City", 120);

            AddAction("New", Theme.Primary, (s, e) => Create());
            AddAction("Edit", Theme.Info, (s, e) => Edit());
            if (manager) AddAction("Delete", Theme.Danger, (s, e) => Delete());
            RowDoubleClicked += id => Edit();

            DataProvider = LoadTable;
        }

        public static IEnumerable<Client> VisibleClients()
        {
            var me = Database.CurrentUser!;
            if (me.CanManage) return Database.Clients;
            var mine = Database.Projects.Where(p => p.ArchitectId == me.Id).Select(p => p.ClientId).ToHashSet();
            return Database.Clients.Where(c => mine.Contains(c.Id));
        }

        private DataTable LoadTable()
        {
            string name = txtName.Text.Trim(), city = txtCity.Text.Trim();

            var t = new DataTable();
            t.Columns.Add("Id", typeof(int));
            t.Columns.Add("FIRST NAME");
            t.Columns.Add("LAST NAME");
            t.Columns.Add("PHONE");
            t.Columns.Add("EMAIL");
            t.Columns.Add("CITY");
            t.Columns.Add("ADDRESS");
            t.Columns.Add("PROJECTS", typeof(int));

            foreach (var c in VisibleClients()
                         .Where(c => c.FullName.Contains(name, StringComparison.OrdinalIgnoreCase) &&
                                     c.City.Contains(city, StringComparison.OrdinalIgnoreCase))
                         .OrderBy(c => c.LastName).ThenBy(c => c.FirstName))
            {
                t.Rows.Add(c.Id, c.FirstName, c.LastName, c.Phone, c.Email, c.City, c.Address, Database.Projects.Count(p => p.ClientId == c.Id));
            }
            return t;
        }

        private Client? Selected()
        {
            var id = RequireSelection();
            return id == null ? null : Database.GetClient(id.Value);
        }

        private void Create()
        {
            using var f = new ClientEditForm();
            if (f.ShowDialog(this) == DialogResult.OK) RefreshData();
        }

        private void Edit()
        {
            var c = Selected();
            if (c == null) return;
            using var f = new ClientEditForm(c);
            if (f.ShowDialog(this) == DialogResult.OK) RefreshData();
        }

        private void Delete()
        {
            var c = Selected();
            if (c == null) return;

            int used = Database.Projects.Count(p => p.ClientId == c.Id);
            if (used > 0)
            {
                MessageBox.Show($"{c.FullName} has {used} project(s) and cannot be deleted.", "Cannot delete", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            if (MessageBox.Show($"Delete customer {c.FullName}?", "Delete customer", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes)
                return;

            Database.Clients.Remove(c);
            Database.SaveData();
            Database.Log($"Deleted customer #{c.Id} ({c.FullName})");
            RefreshData();
        }
    }

    /// <summary>Add / edit a customer.</summary>
    public class ClientEditForm : EditDialog
    {
        private readonly Client? existing;
        private readonly TextBox txtFirst, txtLast, txtPhone, txtEmail, txtCity, txtAddress;

        /// <summary>The saved customer (useful when the form is opened from a project).</summary>
        public Client? Result { get; private set; }

        public ClientEditForm(Client? client = null) : base(client == null ? "New customer" : "Edit customer", 500)
        {
            existing = client;

            txtFirst = AddField("First name", NewTextBox(maxLength: 50));
            txtLast = AddField("Last name", NewTextBox(maxLength: 50));
            txtPhone = AddField("Phone", NewTextBox("e.g. 0888123456", maxLength: 10));
            txtEmail = AddField("Email", NewTextBox("name@example.com"));
            txtCity = AddField("City", NewTextBox(maxLength: 40));
            txtAddress = AddField("Address", NewTextBox(maxLength: 120));

            if (client != null)
            {
                txtFirst.Text = client.FirstName; txtLast.Text = client.LastName; txtPhone.Text = client.Phone;
                txtEmail.Text = client.Email; txtCity.Text = client.City; txtAddress.Text = client.Address;
            }
        }

        protected override List<string> Save()
        {
            var errors = new List<string>();
            Check(errors, Validation.Name(txtFirst.Text, "First name"));
            Check(errors, Validation.Name(txtLast.Text, "Last name"));
            Check(errors, Validation.Phone(txtPhone.Text));
            Check(errors, Validation.Email(txtEmail.Text));
            Check(errors, Validation.Text(txtCity.Text, "City", 40));
            Check(errors, Validation.Text(txtAddress.Text, "Address", 120, required: false));

            if (Database.Clients.Any(c => c.Email.Equals(txtEmail.Text.Trim(), StringComparison.OrdinalIgnoreCase) && c.Id != existing?.Id))
                errors.Add("A customer with this email already exists - use the existing record.");
            if (errors.Count > 0) return errors;

            var c = existing ?? new Client { Id = Database.NextId(Database.Clients, x => x.Id) };
            c.FirstName = txtFirst.Text.Trim();
            c.LastName = txtLast.Text.Trim();
            c.Phone = txtPhone.Text.Trim();
            c.Email = txtEmail.Text.Trim();
            c.City = txtCity.Text.Trim();
            c.Address = txtAddress.Text.Trim();

            if (existing == null) Database.Clients.Add(c);
            Database.SaveData();
            Result = c;
            return errors;
        }
    }
}
