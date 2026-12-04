using System;
using System.Drawing;
using System.Windows.Forms;

namespace BeneflexConnect
{
    /// <summary>
    /// One place for all colors, fonts and "make it pretty" helpers.
    /// Change a color here and the whole app updates.
    /// </summary>
    public static class Theme
    {
        // ---------- Colors ----------
        public static readonly Color Primary     = Color.FromArgb(180, 83, 9);     // Beneflex orange / amber
        public static readonly Color PrimaryDark = Color.FromArgb(146, 64, 14);
        public static readonly Color PrimarySoft = Color.FromArgb(254, 243, 199);
        public static readonly Color Sidebar     = Color.FromArgb(17, 24, 39);
        public static readonly Color SidebarHover= Color.FromArgb(31, 41, 55);
        public static readonly Color Background  = Color.FromArgb(243, 244, 246);
        public static readonly Color Surface     = Color.White;
        public static readonly Color TextDark    = Color.FromArgb(17, 24, 39);
        public static readonly Color TextMuted   = Color.FromArgb(107, 114, 128);
        public static readonly Color Border      = Color.FromArgb(229, 231, 235);
        public static readonly Color Success     = Color.FromArgb(22, 163, 74);
        public static readonly Color Danger      = Color.FromArgb(220, 38, 38);
        public static readonly Color Warning     = Color.FromArgb(217, 119, 6);
        public static readonly Color Info        = Color.FromArgb(37, 99, 235);
        public static readonly Color Neutral     = Color.FromArgb(75, 85, 99);

        // ---------- Fonts (created once, reused everywhere) ----------
        public static readonly Font Hero      = new Font("Segoe UI Semibold", 24f);
        public static readonly Font Title     = new Font("Segoe UI Semibold", 16f);
        public static readonly Font Section   = new Font("Segoe UI Semibold", 12f);
        public static readonly Font Body      = new Font("Segoe UI", 10f);
        public static readonly Font BodyBold  = new Font("Segoe UI Semibold", 10f);
        public static readonly Font Small     = new Font("Segoe UI", 9f);
        public static readonly Font SmallBold = new Font("Segoe UI Semibold", 8.5f);
        public static readonly Font Stat      = new Font("Segoe UI Semibold", 20f);
        public static readonly Font Input     = new Font("Segoe UI", 11f);

        // ---------- Helpers ----------
        public static Color Darken(Color c, int amount)
        {
            return Color.FromArgb(c.A,
                Math.Max(0, c.R - amount),
                Math.Max(0, c.G - amount),
                Math.Max(0, c.B - amount));
        }

        /// <summary>Flat, colored button with hover effect.</summary>
        public static Button CreateButton(string text, Color back, int width = 150, int height = 40)
        {
            var b = new Button
            {
                Text = text,
                Width = width,
                Height = height,
                FlatStyle = FlatStyle.Flat,
                BackColor = back,
                ForeColor = Color.White,
                Font = BodyBold,
                Cursor = Cursors.Hand,
                Margin = new Padding(0, 0, 12, 0),
                UseVisualStyleBackColor = false
            };
            b.FlatAppearance.BorderSize = 0;
            b.FlatAppearance.MouseOverBackColor = Darken(back, 20);
            b.FlatAppearance.MouseDownBackColor = Darken(back, 40);
            return b;
        }

        /// <summary>White panel with a thin grey border (a "card").</summary>
        public static Panel CreateCard()
        {
            var card = new Panel { BackColor = Surface, Margin = Padding.Empty };
            card.Paint += (s, e) =>
            {
                using var pen = new Pen(Border);
                e.Graphics.DrawRectangle(pen, 0, 0, card.Width - 1, card.Height - 1);
            };
            card.Resize += (s, e) => card.Invalidate();
            return card;
        }

        /// <summary>Small card that shows a number, e.g. "FREE ROOMS  3".</summary>
        public static Panel CreateStatCard(string caption, Color accent, out Label valueLabel)
        {
            var card = CreateCard();
            card.Size = new Size(190, 78);
            card.Margin = new Padding(0, 0, 16, 0);

            var strip = new Panel { BackColor = accent, Width = 5, Dock = DockStyle.Left };
            var lblCaption = new Label
            {
                Text = caption.ToUpper(),
                Font = SmallBold,
                ForeColor = TextMuted,
                AutoSize = true,
                Left = 20,
                Top = 12
            };
            valueLabel = new Label
            {
                Text = "0",
                Font = Stat,
                ForeColor = accent,
                AutoSize = true,
                Left = 17,
                Top = 30
            };

            card.Controls.Add(strip);
            card.Controls.Add(lblCaption);
            card.Controls.Add(valueLabel);
            return card;
        }

        /// <summary>Colored top bar with a title, subtitle and optional buttons on the right.</summary>
        public static Panel CreateHeader(string title, string subtitle, out Label subtitleLabel, params Button[] rightButtons)
        {
            var header = new Panel { Dock = DockStyle.Fill, BackColor = Primary, Margin = Padding.Empty };

            var lblTitle = new Label
            {
                Text = title,
                Font = Title,
                ForeColor = Color.White,
                AutoSize = true,
                Left = 24,
                Top = 12
            };
            subtitleLabel = new Label
            {
                Text = subtitle,
                Font = Body,
                ForeColor = PrimarySoft,
                AutoSize = true,
                Left = 26,
                Top = 46
            };

            header.Controls.Add(lblTitle);
            header.Controls.Add(subtitleLabel);

            if (rightButtons.Length > 0)
            {
                foreach (var b in rightButtons) header.Controls.Add(b);
                // keep the buttons pinned to the right, vertically centered
                header.Resize += (s, e) =>
                {
                    int x = header.Width - 24;
                    for (int i = rightButtons.Length - 1; i >= 0; i--)
                    {
                        x -= rightButtons[i].Width;
                        rightButtons[i].Left = x;
                        rightButtons[i].Top = (header.Height - rightButtons[i].Height) / 2;
                        x -= 10;
                    }
                };
            }
            return header;
        }

        /// <summary>Label + input used in filter bars and dialogs.</summary>
        public static Label CreateFieldLabel(string text) => new Label
        {
            Text = text,
            Font = BodyBold,
            ForeColor = TextDark,
            AutoSize = true,
            Margin = new Padding(0, 10, 6, 0)
        };

        /// <summary>Makes a DataGridView look modern + colors the STATUS column.</summary>
        public static void StyleGrid(DataGridView g)
        {
            g.BorderStyle = BorderStyle.None;
            g.BackgroundColor = Surface;
            g.GridColor = Border;
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.RowHeadersVisible = false;
            g.AllowUserToAddRows = false;
            g.AllowUserToDeleteRows = false;
            g.AllowUserToResizeRows = false;
            g.ReadOnly = true;
            g.MultiSelect = false;
            g.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            g.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;

            // Header row
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            g.ColumnHeadersHeightSizeMode = DataGridViewColumnHeadersHeightSizeMode.DisableResizing;
            g.ColumnHeadersHeight = 42;
            g.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(249, 250, 251);
            g.ColumnHeadersDefaultCellStyle.ForeColor = TextMuted;
            g.ColumnHeadersDefaultCellStyle.Font = SmallBold;
            g.ColumnHeadersDefaultCellStyle.Padding = new Padding(10, 0, 0, 0);
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(249, 250, 251);

            // Normal rows
            g.RowTemplate.Height = 38;
            g.DefaultCellStyle.Font = Body;
            g.DefaultCellStyle.ForeColor = TextDark;
            g.DefaultCellStyle.BackColor = Surface;
            g.DefaultCellStyle.Padding = new Padding(10, 0, 0, 0);
            g.DefaultCellStyle.SelectionBackColor = PrimarySoft;
            g.DefaultCellStyle.SelectionForeColor = TextDark;
            g.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(250, 250, 252);

            g.DataBindingComplete += (s, e) =>
            {
                if (g.Columns.Contains("Id")) g.Columns["Id"]!.Visible = false;   // Id is used in code only
                foreach (DataGridViewColumn c in g.Columns) c.SortMode = DataGridViewColumnSortMode.NotSortable;
                g.ClearSelection();
            };
            g.CellFormatting += StatusCellFormatting;
        }

        // Colored "●  Available" / "●  With customer" ... in the STATUS and CALL? columns
        private static void StatusCellFormatting(object? sender, DataGridViewCellFormattingEventArgs e)
        {
            if (sender is not DataGridView g || e.ColumnIndex < 0 || e.CellStyle == null) return;
            string col = g.Columns[e.ColumnIndex].Name;
            if (col != "STATUS" && col != "CALL?") return;
            if (e.Value is not string status) return;

            Color color = col == "CALL?"
                ? (status.StartsWith("Yes") ? Success : status.StartsWith("After") ? Warning : Danger)
                : StatusColor(status);

            e.CellStyle.ForeColor = color;
            e.CellStyle.SelectionForeColor = color;
            e.CellStyle.Font = BodyBold;
            e.Value = "●  " + status;
            e.FormattingApplied = true;
        }

        public static Color StatusColor(string status) => status switch
        {
            "Available" or "Active" => Success,
            "With customer" or "Off duty" or "Inactive" or "Locked" => Danger,
            "On site visit" or "Assigned" or "In office" => Info,
            "Travelling" or "New" => Warning,
            _ => Neutral
        };

        // ---------- Display names ----------
        public static string RoleName(Role r) => r switch
        {
            Role.Administrator => "Administrator (IT)",
            Role.GeneralManager => "General manager",
            Role.SalesManager => "Sales manager",
            Role.SalesSupport => "Sales support",
            Role.SalesArchitect => "Sales architect",
            _ => r.ToString()
        };

        public static string StatusName(WorkStatus s) => s switch
        {
            WorkStatus.Available => "Available",
            WorkStatus.InOffice => "In office",
            WorkStatus.OnSiteVisit => "On site visit",
            WorkStatus.WithCustomer => "With customer",
            WorkStatus.Travelling => "Travelling",
            WorkStatus.OffDuty => "Off duty",
            _ => s.ToString()
        };

        public static string StageName(ProjectStage s) => s switch
        {
            ProjectStage.FirstVisit => "First visit",
            _ => s.ToString()
        };

        public static string KindName(MediaKind k) => k.ToString();

        public static string TypeName(AppointmentType t) => t switch
        {
            AppointmentType.CustomerMeeting => "Customer meeting",
            AppointmentType.SiteVisit => "Site visit",
            AppointmentType.InternalMeeting => "Internal meeting",
            AppointmentType.Travel => "Travel",
            _ => "Other"
        };

        /// <summary>Color of an appointment block in the shared calendar.</summary>
        public static Color TypeColor(AppointmentType t) => t switch
        {
            AppointmentType.CustomerMeeting => Color.FromArgb(220, 38, 38),
            AppointmentType.SiteVisit => Color.FromArgb(217, 119, 6),
            AppointmentType.InternalMeeting => Color.FromArgb(37, 99, 235),
            AppointmentType.Travel => Color.FromArgb(107, 114, 128),
            _ => Color.FromArgb(22, 163, 74)
        };

        public static string Ago(DateTime t)
        {
            var d = DateTime.Now - t;
            if (d.TotalMinutes < 1) return "just now";
            if (d.TotalMinutes < 60) return $"{(int)d.TotalMinutes} min ago";
            if (d.TotalHours < 24) return $"{(int)d.TotalHours} h ago";
            return t.ToString("dd MMM HH:mm");
        }
    }
}
