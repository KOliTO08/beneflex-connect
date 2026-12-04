using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BeneflexConnect
{
    /// <summary>
    /// PROBLEM E (Sales representative): "I get too many emails ... There must be a better way to communicate!"
    /// Internal team chat instead of e-mail:
    ///   [ # General (2)    ] [ messages of the selected conversation ... ]
    ///   [ # Sales          ] [                                          ]
    ///   [ # Announcements  ] [                                          ]
    ///   [ @ Anna (1)       ] [ [ type a message ...        ] [ Send ]   ]
    /// Channels for the whole team, direct messages for one person, automatic notifications
    /// (new enquiry, calendar changes, uploads) arrive here instead of the mailbox.
    /// "Announcements" can be written only by managers - so important news does not get lost.
    /// </summary>
    public class MessagesView : UserControl, IRefreshable
    {
        private readonly ListBox lstConversations;
        private readonly RichTextBox txtHistory;
        private readonly TextBox txtNew, txtSearch;
        private readonly Button btnSend;
        private readonly Label lblTitle;
        private string? selectedKey;      // "#General" or "@5"
        private int shownCount = -1;

        public MessagesView()
        {
            Dock = DockStyle.Fill;
            BackColor = Theme.Background;
            Padding = new Padding(20, 10, 20, 10);

            var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 260));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

            // ---- left: conversations ----
            var left = Theme.CreateCard();
            left.Dock = DockStyle.Fill;
            left.Margin = new Padding(0, 0, 14, 0);
            left.Padding = new Padding(1);
            lstConversations = new ListBox { Dock = DockStyle.Fill, BorderStyle = BorderStyle.None, DrawMode = DrawMode.OwnerDrawFixed, ItemHeight = 44, Font = Theme.Body };
            lstConversations.DrawItem += DrawConversation;
            lstConversations.SelectedIndexChanged += (s, e) =>
            {
                if (lstConversations.SelectedItem is ComboItem<string> item && item.Value != selectedKey)
                {
                    selectedKey = item.Value;
                    shownCount = -1;
                    ShowConversation();
                }
            };
            left.Controls.Add(lstConversations);

            // ---- right: history + new message ----
            var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, RowCount = 3, Margin = Padding.Empty };
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
            right.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
            right.RowStyles.Add(new RowStyle(SizeType.Absolute, 92));

            var top = new Panel { Dock = DockStyle.Fill };
            lblTitle = new Label { Font = Theme.Section, ForeColor = Theme.TextDark, AutoSize = true, Left = 2, Top = 10 };
            txtSearch = new TextBox { Width = 220, Font = Theme.Body, BorderStyle = BorderStyle.FixedSingle, PlaceholderText = "Search in this conversation", Top = 8, Anchor = AnchorStyles.Top | AnchorStyles.Right };
            top.Controls.Add(lblTitle);
            top.Controls.Add(txtSearch);
            top.Resize += (s, e) => txtSearch.Left = top.Width - txtSearch.Width - 2;
            txtSearch.TextChanged += (s, e) => { shownCount = -1; ShowConversation(); };

            var historyCard = Theme.CreateCard();
            historyCard.Dock = DockStyle.Fill;
            historyCard.Padding = new Padding(12);
            txtHistory = new RichTextBox { Dock = DockStyle.Fill, ReadOnly = true, BorderStyle = BorderStyle.None, BackColor = Theme.Surface, Font = Theme.Body, DetectUrls = true };
            historyCard.Controls.Add(txtHistory);

            var send = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, Margin = new Padding(0, 10, 0, 0) };
            send.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
            send.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 120));
            txtNew = new TextBox { Dock = DockStyle.Fill, Multiline = true, Font = Theme.Input, BorderStyle = BorderStyle.FixedSingle, MaxLength = 1000, PlaceholderText = "Write a message...  (Enter = send, Shift+Enter = new line)" };
            btnSend = Theme.CreateButton("Send", Theme.Primary, 110, 72);
            btnSend.Margin = new Padding(10, 0, 0, 0);
            send.Controls.Add(txtNew, 0, 0);
            send.Controls.Add(btnSend, 1, 0);

            right.Controls.Add(top, 0, 0);
            right.Controls.Add(historyCard, 0, 1);
            right.Controls.Add(send, 0, 2);

            root.Controls.Add(left, 0, 0);
            root.Controls.Add(right, 1, 0);
            Controls.Add(root);

            btnSend.Click += (s, e) => Send();
            txtNew.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter && !e.Shift) { e.SuppressKeyPress = true; Send(); }
            };
        }

        // ---------- conversations ----------
        private static int MyId => Database.CurrentUser!.Id;

        private IEnumerable<ChatMessage> MessagesOf(string key)
        {
            if (key.StartsWith("#"))
            {
                string ch = key[1..];
                return Database.Messages.Where(m => m.ToUserId == null && m.Channel == ch);
            }
            int other = int.Parse(key[1..]);
            return Database.Messages.Where(m => m.ToUserId != null &&
                (m.FromUserId == MyId && m.ToUserId == other || m.FromUserId == other && m.ToUserId == MyId));
        }

        private int Unread(string key) => MessagesOf(key).Count(m => !m.ReadByUserIds.Contains(MyId));

        public void RefreshData()
        {
            var items = new List<ComboItem<string>>();
            foreach (var ch in Database.Channels) items.Add(new ComboItem<string>("# " + ch, "#" + ch));

            // people: those I talked to first (newest on top), then everyone else
            var people = Database.Users.Where(u => u.IsActive && u.Id != MyId)
                .OrderByDescending(u => MessagesOf("@" + u.Id).Select(m => (DateTime?)m.SentAt).Max() ?? DateTime.MinValue)
                .ThenBy(u => u.FirstName);
            foreach (var u in people) items.Add(new ComboItem<string>("@ " + u.FullName, "@" + u.Id));

            lstConversations.BeginUpdate();
            lstConversations.Items.Clear();
            foreach (var i in items) lstConversations.Items.Add(i);
            selectedKey ??= "#General";
            int idx = items.FindIndex(i => i.Value == selectedKey);
            lstConversations.SelectedIndex = Math.Max(0, idx);
            lstConversations.EndUpdate();

            ShowConversation();
        }

        private void DrawConversation(object? sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            var item = (ComboItem<string>)lstConversations.Items[e.Index];
            bool selected = (e.State & DrawItemState.Selected) != 0;
            using var back = new SolidBrush(selected ? Theme.PrimarySoft : Theme.Surface);
            e.Graphics.FillRectangle(back, e.Bounds);

            int unread = Unread(item.Value);
            string sub = "";
            if (item.Value.StartsWith("@") && Database.GetUser(int.Parse(item.Value[1..])) is User u)
                sub = $"{Theme.StatusName(u.Status)} · {u.Location}";
            else if (item.Value == "#Announcements") sub = "news from the management";

            TextRenderer.DrawText(e.Graphics, item.Text, unread > 0 ? Theme.BodyBold : Theme.Body, new Rectangle(e.Bounds.Left + 12, e.Bounds.Top + 4, e.Bounds.Width - 60, 20), Theme.TextDark, TextFormatFlags.EndEllipsis);
            TextRenderer.DrawText(e.Graphics, sub, Theme.Small, new Rectangle(e.Bounds.Left + 12, e.Bounds.Top + 23, e.Bounds.Width - 60, 18), Theme.TextMuted, TextFormatFlags.EndEllipsis);

            if (unread > 0)
            {
                var badge = new Rectangle(e.Bounds.Right - 42, e.Bounds.Top + 12, 30, 20);
                using var red = new SolidBrush(Theme.Danger);
                e.Graphics.FillEllipse(red, badge);
                TextRenderer.DrawText(e.Graphics, unread.ToString(), Theme.SmallBold, badge, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }
        }

        // ---------- history ----------
        private void ShowConversation()
        {
            if (selectedKey == null) return;
            string q = txtSearch.Text.Trim();
            var list = MessagesOf(selectedKey).Where(m => q.Length == 0 || m.Text.Contains(q, StringComparison.OrdinalIgnoreCase))
                                              .OrderBy(m => m.SentAt).ToList();

            bool readOnlyChannel = selectedKey == "#Announcements" && !Database.CurrentUser!.CanManage;
            txtNew.Enabled = btnSend.Enabled = !readOnlyChannel;
            txtNew.PlaceholderText = readOnlyChannel ? "Only managers can write announcements." : "Write a message...  (Enter = send, Shift+Enter = new line)";

            lblTitle.Text = selectedKey.StartsWith("#") ? "# " + selectedKey[1..] : "@ " + Database.UserName(int.Parse(selectedKey[1..]));

            // mark as read
            bool changed = false;
            foreach (var m in list.Where(m => !m.ReadByUserIds.Contains(MyId))) { m.ReadByUserIds.Add(MyId); changed = true; }
            if (changed) { Database.SaveData(); lstConversations.Invalidate(); }

            if (list.Count == shownCount) return;    // nothing new -> do not jump the scroll position
            shownCount = list.Count;

            txtHistory.Clear();
            DateTime? lastDay = null;
            foreach (var m in list)
            {
                if (lastDay != m.SentAt.Date)
                {
                    Append($"\n—— {(m.SentAt.Date == DateTime.Today ? "Today" : m.SentAt.ToString("dddd, dd MMM yyyy"))} ——\n", Theme.Small, Theme.TextMuted, HorizontalAlignment.Center);
                    lastDay = m.SentAt.Date;
                }
                bool mine = m.FromUserId == MyId;
                string who = m.IsSystem ? "🔔 Notification" : mine ? "You" : Database.UserName(m.FromUserId);
                Append($"{who}   {m.SentAt:HH:mm}\n", Theme.SmallBold, m.IsSystem ? Theme.Warning : mine ? Theme.Primary : Theme.Info, HorizontalAlignment.Left);
                Append(m.Text + "\n\n", Theme.Body, Theme.TextDark, HorizontalAlignment.Left);
            }
            if (list.Count == 0) Append("No messages yet. Say hello!", Theme.Body, Theme.TextMuted, HorizontalAlignment.Left);

            txtHistory.SelectionStart = txtHistory.TextLength;
            txtHistory.ScrollToCaret();
        }

        private void Append(string text, Font font, Color color, HorizontalAlignment align)
        {
            txtHistory.SelectionStart = txtHistory.TextLength;
            txtHistory.SelectionLength = 0;
            txtHistory.SelectionFont = font;
            txtHistory.SelectionColor = color;
            txtHistory.SelectionAlignment = align;
            txtHistory.AppendText(text);
        }

        private void Send()
        {
            string text = txtNew.Text.Trim();
            if (text.Length == 0 || selectedKey == null) return;
            if (selectedKey.StartsWith("#")) Database.SendToChannel(selectedKey[1..], text);
            else Database.SendDirect(int.Parse(selectedKey[1..]), text);
            txtNew.Clear();
            RefreshData();
            txtNew.Focus();
        }
    }
}
