using System;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace BeneflexConnect
{
    /// <summary>
    /// First window. Problem C (security):
    ///  - passwords are checked against PBKDF2 hashes
    ///  - after N wrong passwords the account is locked for M minutes
    ///  - inactive (former) employees cannot log in
    ///  - every login / failed login is written to the audit log
    /// </summary>
    public class LoginForm : Form
    {
        private TextBox txtUsername = null!;
        private TextBox txtPassword = null!;
        private Button btnLogin = null!;
        private Label lblInfo = null!;

        public LoginForm()
        {
            InitializeComponentManually();
        }

        private void InitializeComponentManually()
        {
            Text = "Login - Beneflex Connect";
            ClientSize = new Size(780, 460);
            StartPosition = FormStartPosition.CenterScreen;
            // resizable + maximize button (works on a big screen and on a tablet)
            FormBorderStyle = FormBorderStyle.Sizable;
            MaximizeBox = true;
            MinimumSize = new Size(800, 500);
            BackColor = Theme.Surface;
            Font = Theme.Body;

            // ---------- Left colored side (branding) ----------
            var brand = new Panel { Dock = DockStyle.Left, Width = 330, BackColor = Theme.Primary };
            var brandBox = new Panel { Width = 300, Height = 330, BackColor = Theme.Primary };   // texts, centered vertically
            var lblApp = new Label { Text = "Beneflex\nConnect", Font = Theme.Hero, ForeColor = Color.White, AutoSize = true, Left = 36, Top = 0 };
            var lblTagline = new Label
            {
                Text = "Team locator · shared calendar\nproject photos, plans & video\nteam chat · secure by default",
                Font = Theme.Body,
                ForeColor = Theme.PrimarySoft,
                AutoSize = true,
                Left = 40,
                Top = 115
            };
            var lblCompany = new Label { Text = "Beneflex Architects", Font = Theme.BodyBold, ForeColor = Color.White, AutoSize = true, Left = 40, Top = 290 };
            brandBox.Controls.Add(lblApp);
            brandBox.Controls.Add(lblTagline);
            brandBox.Controls.Add(lblCompany);
            brand.Controls.Add(brandBox);
            brand.Resize += (s, e) => brandBox.Top = Math.Max(0, (brand.Height - brandBox.Height) / 2);

            // ---------- Right side (sign-in form) ----------
            // all controls are inside "box", which is kept in the middle of the free space
            var right = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Surface };
            var box = new Panel { Width = 400, Height = 400, BackColor = Theme.Surface };
            right.Controls.Add(box);
            right.Resize += (s, e) =>
            {
                box.Left = Math.Max(0, (right.Width - box.Width) / 2);
                box.Top = Math.Max(0, (right.Height - box.Height) / 2);
            };
            int x = 3, w = 350;

            var lblWelcome = new Label { Text = "Welcome back", Font = Theme.Title, ForeColor = Theme.TextDark, AutoSize = true, Left = x - 3, Top = 10 };
            var lblSub = new Label { Text = "Sign in with your company account", Font = Theme.Body, ForeColor = Theme.TextMuted, AutoSize = true, Left = x, Top = 46 };

            var lblUser = new Label { Text = "Username", Font = Theme.BodyBold, ForeColor = Theme.TextDark, AutoSize = true, Left = x, Top = 88 };
            txtUsername = new TextBox { Left = x, Top = 112, Width = w, Font = Theme.Input, BorderStyle = BorderStyle.FixedSingle, PlaceholderText = "Enter your username" };

            var lblPass = new Label { Text = "Password", Font = Theme.BodyBold, ForeColor = Theme.TextDark, AutoSize = true, Left = x, Top = 158 };
            txtPassword = new TextBox { Left = x, Top = 182, Width = w, Font = Theme.Input, BorderStyle = BorderStyle.FixedSingle, UseSystemPasswordChar = true, PlaceholderText = "Enter your password" };

            btnLogin = Theme.CreateButton("Sign in", Theme.Primary, w, 46);   // big button - easy to tap on a tablet
            btnLogin.Left = x;
            btnLogin.Top = 234;
            btnLogin.Click += btnLogin_Click;

            lblInfo = new Label { Font = Theme.Small, ForeColor = Theme.Danger, AutoSize = true, MaximumSize = new Size(w, 0), Left = x, Top = 288 };

            box.Height = 340;

            box.Controls.AddRange(new Control[] { lblWelcome, lblSub, lblUser, txtUsername, lblPass, txtPassword, btnLogin, lblInfo });
            Controls.Add(right);   // Fill first,
            Controls.Add(brand);   // then Left (WinForms docks the last added control first)

            AcceptButton = btnLogin; // pressing Enter = clicking Sign in
            Shown += (s, e) => txtUsername.Focus();
        }

        private void btnLogin_Click(object? sender, EventArgs e)
        {
            string username = txtUsername.Text.Trim();
            string password = txtPassword.Text;
            lblInfo.Text = "";

            var user = Database.Users.FirstOrDefault(u => u.Username.Equals(username, StringComparison.OrdinalIgnoreCase));

            // locked after too many wrong passwords?
            if (user != null && user.IsLocked)
            {
                Database.Log("Login refused - account locked", user.Username);
                Fail($"Too many wrong passwords. The account is locked until {user.LockedUntil:HH:mm}.");
                return;
            }

            if (user == null || !PasswordHasher.Verify(password, user.PasswordHash))
            {
                if (user != null)
                {
                    user.FailedLogins++;
                    if (user.FailedLogins >= Database.Settings.MaxFailedLogins)
                    {
                        user.LockedUntil = DateTime.Now.AddMinutes(Database.Settings.LockoutMinutes);
                        user.FailedLogins = 0;
                        Database.Log($"Account locked for {Database.Settings.LockoutMinutes} min after {Database.Settings.MaxFailedLogins} wrong passwords", user.Username);
                    }
                    else Database.Log("Failed login - wrong password", user.Username);
                }
                else Database.Log($"Failed login - unknown user '{username}'", "-");

                // the same message for "wrong user" and "wrong password" - do not help an attacker
                Fail("Invalid username or password.");
                return;
            }

            if (!user.IsActive)
            {
                Database.Log("Login refused - inactive account", user.Username);
                Fail("This account is inactive. Access to the system is denied.");
                return;
            }

            // ---- success ----
            user.FailedLogins = 0;
            user.LockedUntil = null;
            Database.CurrentUser = user;
            Database.Log("Logged in");
            IdleWatcher.Instance.Reset();
            Hide();

            using var dashboard = new MainDashboard();
            DialogResult result = dashboard.ShowDialog();

            if (result == DialogResult.Retry)
            {
                // Log out / Lock / automatic lock -> back to the login screen
                Database.Log(dashboard.LockedByTimeout ? "Session locked automatically (inactivity)" : "Logged out");
                Database.CurrentUser = null;
                txtPassword.Clear();
                if (dashboard.LockedByTimeout)
                    lblInfo.Text = "The session was locked because nobody used the device. Please sign in again.";
                Show();
                txtPassword.Focus();
            }
            else
            {
                Database.Log("Closed the application");
                Close();
            }
        }

        private void Fail(string message)
        {
            lblInfo.Text = message;
            txtPassword.Clear();
            txtPassword.Focus();
        }
    }
}
