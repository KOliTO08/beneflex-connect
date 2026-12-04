using System;
using System.Data;
using System.Drawing;
using System.Windows.Forms;

namespace BeneflexConnect
{
    /// <summary>
    /// Reusable "table with paging" block used by every list in the app:
    ///   [ filter bar ................................................ ]
    ///   [ grid (only the current page)                                ]
    ///   [ action buttons ...        Rows: [10|25|50]  < Page 1 of 3 > ]
    /// The owner sets DataProvider = a function that returns the already
    /// FILTERED rows as a DataTable; PagedGrid cuts out the current page.
    /// </summary>
    /// <summary>Every section of the dashboard can be refreshed.</summary>
    public interface IRefreshable { void RefreshData(); }

    public class PagedGrid : UserControl, IRefreshable
    {
        public FlowLayoutPanel FilterBar { get; }
        public FlowLayoutPanel ActionBar { get; }
        public DataGridView Grid { get; }
        [System.ComponentModel.Browsable(false)]
        [System.ComponentModel.DesignerSerializationVisibility(System.ComponentModel.DesignerSerializationVisibility.Hidden)]
        public Func<DataTable>? DataProvider { get; set; }

        /// <summary>Fired when the user double-clicks a row.</summary>
        public event Action<int>? RowDoubleClicked;

        private readonly ComboBox cmbPageSize;
        private readonly Button btnPrev, btnNext;
        private readonly Label lblPage;
        private int currentPage = 1;

        public int PageSize => (int)cmbPageSize.SelectedItem!;

        public PagedGrid()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Background;
            Padding = new Padding(20, 10, 20, 10);

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = Padding.Empty };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 52));   // filters
            root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));   // grid
            root.RowStyles.Add(new RowStyle(SizeType.Absolute, 64));   // buttons + paging

            // ---------- Filters ----------
            FilterBar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Margin = Padding.Empty, Padding = new Padding(0, 6, 0, 0) };

            // ---------- Grid inside a card ----------
            var card = Theme.CreateCard();
            card.Dock = DockStyle.Fill;
            card.Padding = new Padding(1);
            Grid = new DataGridView { Dock = DockStyle.Fill };
            Theme.StyleGrid(Grid);
            Grid.CellDoubleClick += (s, e) =>
            {
                if (e.RowIndex >= 0 && SelectedId is int id) RowDoubleClicked?.Invoke(id);
            };
            card.Controls.Add(Grid);

            // ---------- Footer: actions (left) + paging (right) ----------
            var footer = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            footer.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));

            ActionBar = new FlowLayoutPanel { Dock = DockStyle.Fill, WrapContents = false, Padding = new Padding(0, 14, 0, 0), Margin = Padding.Empty };

            var paging = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Padding = new Padding(0, 14, 0, 0), Margin = Padding.Empty };
            var lblRows = new Label { Text = "Rows per page", Font = Theme.Small, ForeColor = Theme.TextMuted, AutoSize = true, Margin = new Padding(0, 10, 6, 0) };
            cmbPageSize = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 60, Font = Theme.Body, Margin = new Padding(0, 6, 14, 0) };
            cmbPageSize.Items.AddRange(new object[] { 10, 25, 50 });
            cmbPageSize.SelectedIndex = 0;
            cmbPageSize.SelectedIndexChanged += (s, e) => { currentPage = 1; RefreshData(); };

            btnPrev = Theme.CreateButton("<", Theme.Neutral, 40, 34);
            btnPrev.Margin = new Padding(0, 2, 6, 0);
            btnPrev.Click += (s, e) => { currentPage--; RefreshData(); };
            lblPage = new Label { Font = Theme.Small, ForeColor = Theme.TextDark, AutoSize = true, Margin = new Padding(0, 10, 6, 0) };
            btnNext = Theme.CreateButton(">", Theme.Neutral, 40, 34);
            btnNext.Margin = new Padding(0, 2, 0, 0);
            btnNext.Click += (s, e) => { currentPage++; RefreshData(); };

            paging.Controls.AddRange(new Control[] { lblRows, cmbPageSize, btnPrev, lblPage, btnNext });

            footer.Controls.Add(ActionBar, 0, 0);
            footer.Controls.Add(paging, 1, 0);

            root.Controls.Add(FilterBar, 0, 0);
            root.Controls.Add(card, 0, 1);
            root.Controls.Add(footer, 0, 2);
            Controls.Add(root);
        }

        /// <summary>Call after a filter changes: goes back to page 1.</summary>
        public void ResetAndRefresh()
        {
            currentPage = 1;
            RefreshData();
        }

        /// <summary>Re-reads the data and shows the current page.</summary>
        public void RefreshData()
        {
            if (DataProvider == null) return;
            DataTable all = DataProvider();

            int total = all.Rows.Count;
            int pages = Math.Max(1, (int)Math.Ceiling(total / (double)PageSize));
            currentPage = Math.Clamp(currentPage, 1, pages);

            // copy only the rows of the current page
            DataTable page = all.Clone();
            int start = (currentPage - 1) * PageSize;
            for (int i = start; i < Math.Min(start + PageSize, total); i++)
                page.ImportRow(all.Rows[i]);

            Grid.DataSource = null;
            Grid.DataSource = page;

            lblPage.Text = $"Page {currentPage} of {pages}  ·  {total} record{(total == 1 ? "" : "s")}";
            btnPrev.Enabled = currentPage > 1;
            btnNext.Enabled = currentPage < pages;
        }

        /// <summary>Id of the selected row (hidden "Id" column), or null.</summary>
        public int? SelectedId
        {
            get
            {
                if (Grid.SelectedRows.Count == 0 || !Grid.Columns.Contains("Id")) return null;
                return Grid.SelectedRows[0].Cells["Id"].Value is int id ? id : null;
            }
        }

        /// <summary>Same as SelectedId, but shows a warning when nothing is selected.</summary>
        public int? RequireSelection()
        {
            var id = SelectedId;
            if (id == null)
                MessageBox.Show("Please select a row from the table first.", "Selection Required",
                    MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return id;
        }

        // ---------- Helpers to build filter controls quickly ----------
        public TextBox AddTextFilter(string label, int width = 150)
        {
            FilterBar.Controls.Add(Theme.CreateFieldLabel(label));
            var t = new TextBox { Width = width, Font = Theme.Body, BorderStyle = BorderStyle.FixedSingle, Margin = new Padding(0, 6, 16, 0) };
            t.TextChanged += (s, e) => ResetAndRefresh();
            FilterBar.Controls.Add(t);
            return t;
        }

        public ComboBox AddComboFilter(string label, object[] items, int width = 140)
        {
            FilterBar.Controls.Add(Theme.CreateFieldLabel(label));
            var c = new ComboBox { Width = width, Font = Theme.Body, DropDownStyle = ComboBoxStyle.DropDownList, Margin = new Padding(0, 6, 16, 0) };
            c.Items.AddRange(items);
            c.SelectedIndex = 0;
            c.SelectedIndexChanged += (s, e) => ResetAndRefresh();
            FilterBar.Controls.Add(c);
            return c;
        }

        public Button AddAction(string text, Color color, EventHandler onClick, int width = 120)
        {
            var b = Theme.CreateButton(text, color, width, 38);
            b.Click += onClick;
            ActionBar.Controls.Add(b);
            return b;
        }
    }
}
