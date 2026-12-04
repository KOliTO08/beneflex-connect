using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BeneflexConnect
{
    /// <summary>
    /// Projects of the customers. From here you open the central photo / plan / video library (PROBLEM F)
    /// and the browser presentation for the customer (PROBLEM D).
    /// Architects see only their own projects (PROBLEM C - least privilege).
    /// </summary>
    public class ProjectsView : PagedGrid
    {
        private readonly TextBox txtSearch;
        private readonly ComboBox cmbStage;
        private readonly bool manager = Database.CurrentUser!.CanManage;

        public ProjectsView()
        {
            txtSearch = AddTextFilter("Project / customer / city", 200);
            cmbStage = AddComboFilter("Stage", new object[] { "All" }.Concat(Enum.GetValues<ProjectStage>().Select(s => (object)Theme.StageName(s))).ToArray(), 130);

            AddAction("New", Theme.Primary, (s, e) => Create(), 80);
            AddAction("Edit", Theme.Info, (s, e) => Edit(), 80);
            AddAction("Photos, plans & video", Theme.Success, (s, e) => OpenMedia(), 200);
            AddAction("Customer presentation", Theme.Warning, (s, e) => Presentation(), 200);
            if (manager) AddAction("Delete", Theme.Danger, (s, e) => Delete(), 90);
            RowDoubleClicked += id => OpenMedia();

            DataProvider = LoadTable;
        }

        public static IEnumerable<Project> VisibleProjects()
        {
            var me = Database.CurrentUser!;
            return Database.Projects.Where(p => me.CanManage || p.ArchitectId == me.Id);
        }

        private DataTable LoadTable()
        {
            string q = txtSearch.Text.Trim(), stage = (string)cmbStage.SelectedItem!;

            var t = new DataTable();
            t.Columns.Add("Id", typeof(int));
            t.Columns.Add("PROJECT");
            t.Columns.Add("CUSTOMER");
            t.Columns.Add("ARCHITECT");
            t.Columns.Add("CITY");
            t.Columns.Add("STAGE");
            t.Columns.Add("FILES");
            t.Columns.Add("LAST UPLOAD");

            foreach (var p in VisibleProjects().OrderByDescending(p => p.CreatedAt))
            {
                var client = Database.GetClient(p.ClientId);
                if (stage != "All" && Theme.StageName(p.Stage) != stage) continue;
                if (q.Length > 0 && !(p.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
                                      (client?.FullName ?? "").Contains(q, StringComparison.OrdinalIgnoreCase) ||
                                      p.City.Contains(q, StringComparison.OrdinalIgnoreCase))) continue;

                var files = Database.Media.Where(m => m.ProjectId == p.Id).ToList();
                string counts = files.Count == 0 ? "-" :
                    string.Join(", ", files.GroupBy(f => f.Kind).Select(g => $"{g.Count()} {g.Key.ToString().ToLower()}"));
                t.Rows.Add(p.Id, p.Name, client?.FullName ?? "-", Database.UserName(p.ArchitectId), p.City, Theme.StageName(p.Stage),
                           counts, files.Count == 0 ? "-" : Theme.Ago(files.Max(f => f.UploadedAt)));
            }
            return t;
        }

        private Project? Selected()
        {
            var id = RequireSelection();
            return id == null ? null : Database.GetProject(id.Value);
        }

        private void Create()
        {
            using var f = new ProjectEditForm();
            if (f.ShowDialog(this) == DialogResult.OK) RefreshData();
        }

        private void Edit()
        {
            var p = Selected();
            if (p == null) return;
            using var f = new ProjectEditForm(p);
            if (f.ShowDialog(this) == DialogResult.OK) RefreshData();
        }

        private void OpenMedia()
        {
            var p = Selected();
            if (p == null) return;
            using var f = new MediaGalleryForm(p);
            f.ShowDialog(this);
            RefreshData();
        }

        private void Presentation()
        {
            var p = Selected();
            if (p == null) return;
            try { MediaStorage.OpenWithShell(MediaStorage.BuildPresentation(p)); }
            catch (Exception ex) { MessageBox.Show("Could not create the presentation: " + ex.Message, "Presentation", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }

        private void Delete()
        {
            var p = Selected();
            if (p == null) return;
            int files = Database.Media.Count(m => m.ProjectId == p.Id);
            if (MessageBox.Show($"Delete project \"{p.Name}\"" + (files > 0 ? $" and its {files} file(s)" : "") + "?\nThis cannot be undone.",
                    "Delete project", MessageBoxButtons.YesNo, MessageBoxIcon.Warning) != DialogResult.Yes) return;

            foreach (var m in Database.Media.Where(m => m.ProjectId == p.Id).ToList()) MediaStorage.Delete(m);
            foreach (var a in Database.Appointments.Where(a => a.ProjectId == p.Id)) a.ProjectId = null;
            try { Directory.Delete(MediaStorage.ProjectFolder(p.Id), true); } catch { /* folder in use */ }
            Database.Projects.Remove(p);
            Database.SaveData();
            Database.Log($"Deleted project #{p.Id} ({p.Name})");
            RefreshData();
        }
    }

    /// <summary>Add / edit a project.</summary>
    public class ProjectEditForm : EditDialog
    {
        private readonly Project? existing;
        private readonly TextBox txtName, txtCity, txtAddress;
        private readonly ComboBox cmbClient, cmbArchitect, cmbStage;

        public ProjectEditForm(Project? p = null) : base(p == null ? "New project" : "Edit project", 540)
        {
            existing = p;
            var me = Database.CurrentUser!;

            txtName = AddField("Project name", NewTextBox("e.g. Family house by the sea", maxLength: 80));

            var clientRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false };
            cmbClient = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Body, Width = 230, Margin = new Padding(0, 2, 8, 0) };
            var btnNewClient = Theme.CreateButton("+ New customer", Theme.Info, 130, 30);
            btnNewClient.Margin = Padding.Empty;
            clientRow.Controls.Add(cmbClient);
            clientRow.Controls.Add(btnNewClient);
            AddField("Customer", clientRow);

            cmbArchitect = AddField("Architect", new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Body });
            foreach (var u in Database.Users.Where(u => u.IsActive && u.IsSales).OrderBy(u => u.FirstName))
                cmbArchitect.Items.Add(new ComboItem<User>(u.FullName, u));
            cmbArchitect.Enabled = me.CanManage;

            txtCity = AddField("City", NewTextBox(maxLength: 40));
            txtAddress = AddField("Address / plot", NewTextBox(maxLength: 120));
            cmbStage = AddField("Stage", new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Font = Theme.Body });
            foreach (var s in Enum.GetValues<ProjectStage>()) cmbStage.Items.Add(new ComboItem<ProjectStage>(Theme.StageName(s), s));

            FillClients(p?.ClientId);
            int arch = p?.ArchitectId ?? me.Id;
            cmbArchitect.SelectedIndex = Math.Max(0, cmbArchitect.Items.Cast<ComboItem<User>>().ToList().FindIndex(i => i.Value.Id == arch));
            cmbStage.SelectedIndex = (int)(p?.Stage ?? ProjectStage.FirstVisit);
            if (p != null) { txtName.Text = p.Name; txtCity.Text = p.City; txtAddress.Text = p.Address; }

            cmbClient.SelectedIndexChanged += (s, e) =>
            {
                if ((cmbClient.SelectedItem as ComboItem<Client>)?.Value is Client c)
                {
                    if (txtCity.Text.Trim() == "") txtCity.Text = c.City;
                    if (txtAddress.Text.Trim() == "") txtAddress.Text = c.Address;
                }
            };
            btnNewClient.Click += (s, e) =>
            {
                using var f = new ClientEditForm();
                if (f.ShowDialog(this) == DialogResult.OK && f.Result != null) FillClients(f.Result.Id);
            };
        }

        private void FillClients(int? selectId)
        {
            cmbClient.Items.Clear();
            foreach (var c in Database.Clients.OrderBy(c => c.LastName)) cmbClient.Items.Add(new ComboItem<Client>($"{c.FullName} · {c.City}", c));
            int idx = cmbClient.Items.Cast<ComboItem<Client>>().ToList().FindIndex(i => i.Value.Id == selectId);
            cmbClient.SelectedIndex = idx;   // -1 = nothing selected yet
        }

        protected override List<string> Save()
        {
            var errors = new List<string>();
            Check(errors, Validation.Text(txtName.Text, "Project name", 80));
            var client = (cmbClient.SelectedItem as ComboItem<Client>)?.Value;
            var arch = (cmbArchitect.SelectedItem as ComboItem<User>)?.Value;
            if (client == null) errors.Add("Choose the customer (or add a new one).");
            if (arch == null) errors.Add("Choose the architect.");
            Check(errors, Validation.Text(txtCity.Text, "City", 40));
            Check(errors, Validation.Text(txtAddress.Text, "Address", 120));
            if (Database.Projects.Any(p => p.Name.Equals(txtName.Text.Trim(), StringComparison.OrdinalIgnoreCase) && p.Id != existing?.Id))
                errors.Add("Another project already has this name.");
            if (errors.Count > 0) return errors;

            var pr = existing ?? new Project { Id = Database.NextId(Database.Projects, x => x.Id), CreatedAt = DateTime.Today };
            bool architectChanged = existing != null && existing.ArchitectId != arch!.Id;
            pr.Name = txtName.Text.Trim();
            pr.ClientId = client!.Id;
            pr.ArchitectId = arch!.Id;
            pr.City = txtCity.Text.Trim();
            pr.Address = txtAddress.Text.Trim();
            pr.Stage = ((ComboItem<ProjectStage>)cmbStage.SelectedItem!).Value;
            if (existing == null) Database.Projects.Add(pr);
            Database.SaveData();

            if ((existing == null || architectChanged) && pr.ArchitectId != Database.CurrentUser!.Id)
                Database.SendDirect(pr.ArchitectId, $"You are now the architect of project \"{pr.Name}\" ({pr.Address}, {pr.City}).", system: true);
            Database.Log($"{(existing == null ? "Created" : "Edited")} project #{pr.Id}");
            return errors;
        }
    }
}
