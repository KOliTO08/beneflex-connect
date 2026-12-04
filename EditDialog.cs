using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BeneflexConnect
{
    /// <summary>
    /// Base class for every Add/Edit window.
    /// Child classes call AddField(...) to put "label + input" rows on the form
    /// and override Save() which returns the list of validation errors
    /// (empty list = everything is OK and the dialog closes).
    /// </summary>
    public class EditDialog : Form
    {
        private readonly TableLayoutPanel fields;
        private readonly int inputWidth;
        protected readonly Button btnSave;
        protected readonly Button btnCancel;

        public EditDialog(string title, int width = 520)
        {
            Text = title;
            Font = Theme.Body;
            BackColor = Theme.Surface;
            StartPosition = FormStartPosition.CenterParent;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;
            Padding = new Padding(24, 16, 24, 16);

            var layout = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown,
                AutoSize = true,
                WrapContents = false,
                Location = new Point(24, 16)
            };

            var lblTitle = new Label { Text = title, Font = Theme.Title, ForeColor = Theme.TextDark, AutoSize = true, Margin = new Padding(0, 0, 0, 12) };

            inputWidth = width - 180;
            fields = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Width = width, Margin = Padding.Empty };
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 170));
            fields.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, width - 170));

            var buttons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 16, 0, 0) };
            btnSave = Theme.CreateButton("Save", Theme.Primary, 130, 40);
            btnCancel = Theme.CreateButton("Cancel", Theme.Neutral, 110, 40);
            btnSave.Click += (s, e) => OnSaveClicked();
            btnCancel.Click += (s, e) => { DialogResult = DialogResult.Cancel; };
            buttons.Controls.Add(btnSave);
            buttons.Controls.Add(btnCancel);

            layout.Controls.Add(lblTitle);
            layout.Controls.Add(fields);
            layout.Controls.Add(buttons);
            Controls.Add(layout);

            AcceptButton = btnSave;
            CancelButton = btnCancel;
        }

        /// <summary>Adds a "label | control" row. Returns the control so you can keep a reference.</summary>
        protected T AddField<T>(string label, T control) where T : Control
        {
            var lbl = new Label
            {
                Text = label,
                Font = Theme.BodyBold,
                ForeColor = Theme.TextDark,
                AutoSize = true,
                Margin = new Padding(0, 9, 8, 0)
            };
            control.Margin = new Padding(0, 4, 0, 6);
            if (control is TextBox or ComboBox or DateTimePicker or NumericUpDown)
                control.Width = inputWidth;

            fields.Controls.Add(lbl);
            fields.Controls.Add(control);
            return control;
        }

        /// <summary>Adds a full-width hint/note row.</summary>
        protected Label AddNote(string text)
        {
            var lbl = new Label { Text = text, Font = Theme.Small, ForeColor = Theme.TextMuted, AutoSize = true, MaximumSize = new Size(fields.Width, 0), Margin = new Padding(0, 2, 0, 8) };
            fields.Controls.Add(lbl);
            fields.SetColumnSpan(lbl, 2);
            return lbl;
        }

        // ---------- small factories ----------
        protected static TextBox NewTextBox(string placeholder = "", bool password = false, int maxLength = 100) => new TextBox
        {
            Font = Theme.Input,
            BorderStyle = BorderStyle.FixedSingle,
            PlaceholderText = placeholder,
            UseSystemPasswordChar = password,
            MaxLength = maxLength
        };

        protected static DateTimePicker NewDatePicker() => new DateTimePicker
        {
            Format = DateTimePickerFormat.Custom,
            CustomFormat = "dd MMM yyyy",
            Font = Theme.Body
        };

        protected static CheckBox NewCheckBox(string text) => new CheckBox { Text = text, Font = Theme.Body, AutoSize = true };

        /// <summary>Override: validate and save. Return the list of errors (empty = success).</summary>
        protected virtual List<string> Save() => new List<string>();

        private void OnSaveClicked()
        {
            var errors = Save().Where(e => !string.IsNullOrEmpty(e)).ToList();
            if (errors.Count > 0)
            {
                MessageBox.Show("Please fix the following:\n\n• " + string.Join("\n• ", errors),
                    "Validation", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            DialogResult = DialogResult.OK;
        }

        /// <summary>Helper: adds the message to the list only if it is not null.</summary>
        protected static void Check(List<string> errors, string? message)
        {
            if (message != null) errors.Add(message);
        }
    }
}
