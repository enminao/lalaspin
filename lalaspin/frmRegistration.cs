using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Data.SqlClient;

namespace lalaspin
{
    public partial class frmRegistration : Form
    {
        private float ui = 1f; // makes everything bigger or smaller to fit the screen

        // "Go back" buttons, made in code and not in the designer
        private readonly Button btnBackFirst = new Button();
        private readonly Button btnBackSecond = new Button();

        // the "?" button and the small menu it opens, same as on frmStart
        private FramePanel helpMenu;
        private Button btnHelp, btnAbout, btnTerms, btnAdminMenu, btnExit;
        private float helpScale = 1f;

        public frmRegistration()
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            InitializeComponent();
            this.WindowState = FormWindowState.Maximized;
            this.FormBorderStyle = FormBorderStyle.None;
            pnlNext.Location = pnlRegistration.Location;
            pnlNext.Size = pnlRegistration.Size;
            pnlNext.Visible = false;
        }

        private void btnConfirmRegister_Click(object sender, EventArgs e)
        {
            if (!PersonalDetailsAreValid()) return;

            pnlRegistration.Visible = false;
            pnlNext.Visible = true;
        }

        private void btnRegister_Click(object sender, EventArgs e)
        {
            if (!AccountIsValid()) return;

            int age = int.Parse(txtbAge.Text); // already checked on step 1

            // new players always start with a balance of 0.
            // OUTPUT INSERTED.Id gives us the new player's Id so we can fill the session.
            string sql = @"INSERT INTO dbo.Users (FirstName, LastName, Age, ContactNo, Username, [Password], Balance)
                           OUTPUT INSERTED.Id
                           VALUES (@first, @last, @age, @contact, @user, @pass, 0)";

            try
            {
                using (var conn = new SqlConnection(Session.ConnectionString))
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@first", txtbFirstName.Text.Trim());
                    cmd.Parameters.AddWithValue("@last", txtbLastName.Text.Trim());
                    cmd.Parameters.AddWithValue("@age", age);
                    cmd.Parameters.AddWithValue("@contact", FullContactNumber());
                    cmd.Parameters.AddWithValue("@user", txtbUsername.Text);
                    cmd.Parameters.AddWithValue("@pass", txtbPassword.Text);

                    conn.Open();
                    Session.UserId = (int)cmd.ExecuteScalar();
                }

                Session.Username = txtbUsername.Text;
                Session.PhoneNumber = FullContactNumber();
                Session.FirstName = txtbFirstName.Text.Trim();
                Session.Balance = 0;
            }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
            {
                CartoonPopup.Display(this, "That username is already taken.");
                return; // stay on this form
            }
            catch (Exception ex)
            {
                CartoonPopup.Display(this, "Database error: " + ex.Message);
                return; // stay on this form
            }

            CartoonPopup.Display(this, "Registration complete", "All aboard");

            frmStart start = new frmStart();
            start.Show();
            this.Hide();
        }

        private void textBox2_TextChanged(object sender, EventArgs e)
        {

        }

        // Step 1: leaves the registration form, after asking first.
        private void btnBackFirst_Click(object sender, EventArgs e)
        {
            string question = HasTypedText()
                ? "Leave this page? What you typed will be erased."
                : "Leave the sign up page?";

            if (!CartoonPopup.Confirm(this, question, "Go back", "Go back", "Stay"))
                return;

            ResetForm();

            // always go back to frmStart, using the one that is already open if there is one
            Form start = Application.OpenForms.OfType<frmStart>().FirstOrDefault() ?? new frmStart();
            start.Show();
            this.Hide();
        }

        private TextBox[] AllBoxes()
        {
            return new[]
            {
                txtbFirstName, txtbLastName, txtbAge, txtbNumber,
                txtbUsername, txtbPassword, txtbRePassword
            };
        }

        private bool HasTypedText()
        {
            return AllBoxes().Any(b => b.Text.Length > 0);
        }

        private void ResetForm()
        {
            foreach (TextBox box in AllBoxes())
                box.Clear();
        }

        // Step 2: returns to step 1. Nothing is erased, so there is no need to ask.
        private void btnBackSecond_Click(object sender, EventArgs e)
        {
            pnlNext.Visible = false;
            pnlRegistration.Visible = true;
            AcceptButton = btnConfirmRegister; // Enter
            CancelButton = btnBackFirst;       // Esc
            txtbFirstName.Focus();
        }

        // ---------- look of the form ----------

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);

            ui = Math.Max(0.75f, Math.Min(1.25f, ClientSize.Height / 760f));
            DoubleBuffered = true;
            SetBackground();

            BuildPage(pnlRegistration, "Sign up", "Step 1 of 2",
                new[] { "First name", "Last name", "Age", "Contact number" },
                new[] { txtbFirstName, txtbLastName, txtbAge, txtbNumber },
                btnConfirmRegister, "Confirm", btnBackFirst);

            BuildPage(pnlNext, "Your account", "Step 2 of 2",
                new[] { "Username", "Password", "Re-enter password" },
                new[] { txtbUsername, txtbPassword, txtbRePassword },
                btnRegister, "Submit", btnBackSecond);

            txtbPassword.UseSystemPasswordChar = true;
            txtbRePassword.UseSystemPasswordChar = true;

            SetUpValidation(); // must come after BuildPage

            btnBackFirst.Click += btnBackFirst_Click;
            btnBackSecond.Click += btnBackSecond_Click;

            // Enter and Esc click the buttons of the page you are on
            AcceptButton = btnConfirmRegister;
            CancelButton = btnBackFirst;
            ActiveControl = txtbFirstName;

            pnlNext.VisibleChanged += (sender, args) =>
            {
                if (!pnlNext.Visible) return;
                AcceptButton = btnRegister;
                CancelButton = btnBackSecond;
                BeginInvoke((Action)(() => txtbUsername.Focus()));
            };

            BuildHelpMenu();

            Resize += (sender, args) => CenterPages();
            CenterPages();
        }

        private void SetBackground()
        {
            Image picture = CartoonUI.LoadImage("all_background.png");
            if (picture == null || ClientSize.Width == 0 || ClientSize.Height == 0)
            {
                BackColor = CartoonUI.Metal;
                return;
            }

            // resize once to the screen size (without squishing) so repainting stays fast
            var scaled = new Bitmap(ClientSize.Width, ClientSize.Height);
            using (var g = Graphics.FromImage(scaled))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                float zoom = Math.Max((float)scaled.Width / picture.Width, (float)scaled.Height / picture.Height);
                float w = picture.Width * zoom, h = picture.Height * zoom;
                g.DrawImage(picture, (scaled.Width - w) / 2, (scaled.Height - h) / 2, w, h);
            }
            picture.Dispose();

            BackgroundImage = scaled;
            BackgroundImageLayout = ImageLayout.None;
        }

        private void BuildPage(Panel page, string title, string step,
                               string[] captions, TextBox[] boxes, Button button, string buttonText, Button back)
        {
            page.SuspendLayout();

            page.Parent = this;
            page.Dock = DockStyle.None;
            page.Anchor = AnchorStyles.None;
            page.BorderStyle = BorderStyle.None;
            page.BackgroundImage = null;
            page.BackColor = Color.Transparent;
            page.Size = new Size(Px(560), Px(640));

            // stops the panel from flickering
            typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
                           .SetValue(page, true, null);

            Font titleFont = CartoonUI.CartoonFont(46 * ui);
            Font stepFont = CartoonUI.CartoonFont(17 * ui);
            Font labelFont = CartoonUI.CartoonFont(18 * ui);

            page.Paint += (sender, e) =>
            {
                CartoonUI.RivetFrame(e.Graphics, page.Size, ui);
                CartoonUI.OutlinedText(e.Graphics, title, titleFont,
                    new RectangleF(0, Px(44), page.Width - Px(12), Px(64)), ui);
                TextRenderer.DrawText(e.Graphics, step, stepFont,
                    new Rectangle(0, Px(108), page.Width - Px(12), Px(24)), CartoonUI.Dark,
                    TextFormatFlags.HorizontalCenter);
            };

            // a page with fewer fields starts lower so it stays in the middle
            int y = 144 + (4 - boxes.Length) * 40;

            for (int i = 0; i < boxes.Length; i++)
            {
                var label = new Label
                {
                    Text = captions[i],
                    Font = labelFont,
                    ForeColor = CartoonUI.Ink,
                    BackColor = CartoonUI.Paper,
                    AutoSize = false,
                    Bounds = new Rectangle(Px(72), Px(y), Px(404), Px(24))
                };

                var field = new InkField(boxes[i], ui)
                {
                    Bounds = new Rectangle(Px(72), Px(y + 28), Px(404), Px(48)),
                    TabIndex = i
                };

                page.Controls.Add(label);
                page.Controls.Add(field);
                y += 84;
            }

            AddButton(page, button, buttonText, 286, boxes.Length, false);
            AddButton(page, back, "Go back", 72, boxes.Length + 1, true);

            page.ResumeLayout();
            page.BringToFront();
        }

        private void AddButton(Panel page, Button button, string text, int x, int order, bool light)
        {
            CartoonUI.StyleButton(button, text, ui, light);
            button.Parent = page;
            button.Dock = DockStyle.None;
            button.Anchor = AnchorStyles.None;
            button.Bounds = new Rectangle(Px(x), Px(504), Px(190), Px(68));
            button.TabIndex = order;
            button.BringToFront();
        }

        private void CenterPages()
        {
            var spot = new Point((ClientSize.Width - pnlRegistration.Width) / 2,
                                 (ClientSize.Height - pnlRegistration.Height) / 2);
            pnlRegistration.Location = spot;
            pnlNext.Location = spot;
            PlaceHelpMenu();
        }

        // ---------- the "?" menu ----------

        private void BuildHelpMenu()
        {
            // same size rule as frmStart, so the button looks the same on both screens
            helpScale = Math.Max(0.75f, Math.Min(1.4f, ClientSize.Height / 900f));
            float s = helpScale;

            helpMenu = new FramePanel { Scale = s, Floating = true, Visible = false };
            helpMenu.MouseDown += (sender, e) => HideHelp();

            btnAbout = new Button();
            btnTerms = new Button();
            btnAdminMenu = new Button();
            btnExit = new Button();
            CartoonUI.StyleButton(btnAbout, "About", s, true);
            CartoonUI.StyleButton(btnTerms, "Terms of use", s, true);
            CartoonUI.StyleButton(btnAdminMenu, "Admin log in", s, true);
            CartoonUI.StyleButton(btnExit, "Exit application", s);

            btnAbout.Click += (sender, e) => { HideHelp(); CartoonSheet.ShowAbout(this); };
            btnTerms.Click += (sender, e) => { HideHelp(); CartoonSheet.ShowTerms(this); };
            btnAdminMenu.Click += btnAdminMenu_Click;
            btnExit.Click += btnExit_Click;

            Button[] menuButtons = { btnAbout, btnTerms, btnAdminMenu, btnExit };
            for (int i = 0; i < menuButtons.Length; i++)
            {
                menuButtons[i].TabIndex = i;
                helpMenu.Controls.Add(menuButtons[i]);
            }

            btnHelp = new Button { TabIndex = 99 };
            CartoonUI.StyleButton(btnHelp, "?", s);
            btnHelp.BackColor = Color.Transparent; // the corners show the background picture
            btnHelp.Click += (sender, e) =>
            {
                if (helpMenu.Visible) HideHelp(); else ShowHelp();
            };

            Controls.Add(helpMenu);
            Controls.Add(btnHelp);
            btnHelp.BringToFront();

            // using anything on the sign up card closes the menu
            pnlRegistration.MouseDown += (sender, e) => HideHelp();
            pnlNext.MouseDown += (sender, e) => HideHelp();
            foreach (TextBox box in AllBoxes())
                box.Enter += (sender, e) => HideHelp();
            foreach (Button button in new[] { btnConfirmRegister, btnRegister, btnBackFirst, btnBackSecond })
                button.GotFocus += (sender, e) => HideHelp();
        }

        // "?" button in the top right corner, its menu hangs below it
        private void PlaceHelpMenu()
        {
            if (helpMenu == null) return;

            btnHelp.Size = new Size(Hx(64), Hx(64));
            btnHelp.Location = new Point(ClientSize.Width - Hx(32) - btnHelp.Width, Hx(32));

            helpMenu.Size = new Size(Hx(420), Hx(428));
            btnAbout.Bounds = new Rectangle(Hx(56), Hx(56), Hx(296), Hx(64));
            btnTerms.Bounds = new Rectangle(Hx(56), Hx(136), Hx(296), Hx(64));
            btnAdminMenu.Bounds = new Rectangle(Hx(56), Hx(216), Hx(296), Hx(64));
            btnExit.Bounds = new Rectangle(Hx(56), Hx(296), Hx(296), Hx(64));
            helpMenu.Location = new Point(btnHelp.Right - (helpMenu.Width - Hx(12)), btnHelp.Bottom + Hx(8));
        }

        private void ShowHelp()
        {
            helpMenu.Visible = true;
            helpMenu.BringToFront();
            btnHelp.BringToFront();
        }

        private void HideHelp()
        {
            if (helpMenu != null) helpMenu.Visible = false;
        }

        private void btnAdminMenu_Click(object sender, EventArgs e)
        {
            HideHelp();

            // only ask if there is something to lose
            if (HasTypedText() && !CartoonPopup.Confirm(this,
                    "Leave this page? What you typed will be erased.", "Hold on", "Leave", "Stay"))
                return;

            ResetForm();
            if (pnlNext.Visible) btnBackSecond_Click(sender, e); // back to step 1 for next time

            new FrmAdmin().Show();
            this.Hide();
        }

        private void btnExit_Click(object sender, EventArgs e)
        {
            HideHelp();

            if (CartoonPopup.Confirm(this, "Close the application?", "Exit", "Exit", "Stay"))
                Application.Exit();
        }

        // Esc closes the menu first, instead of pressing "Go back"
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape && helpMenu != null && helpMenu.Visible)
            {
                HideHelp();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        // a click on the background closes the menu
        protected override void OnMouseDown(MouseEventArgs e)
        {
            HideHelp();
            base.OnMouseDown(e);
        }

        private int Hx(int value)
        {
            return (int)Math.Round(value * helpScale);
        }

        private int Px(int value)
        {
            return (int)Math.Round(value * ui);
        }
    }
}