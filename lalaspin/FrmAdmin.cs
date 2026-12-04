using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace lalaspin
{
    public partial class FrmAdmin : Form
    {
        private readonly Button btnBack = new Button(); // made in code, not in the designer
        private Panel pnlLogin;
        private float ui = 1f; // makes everything bigger or smaller to fit the screen

        public FrmAdmin()
        {
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            InitializeComponent();
            Text = "Slot Game";
            this.WindowState = FormWindowState.Maximized;
            this.FormBorderStyle = FormBorderStyle.None;
        }

        private void btnAdminLogin_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtbUsername.Text) ||
                string.IsNullOrWhiteSpace(txtbPassword.Text))
            {
                CartoonPopup.Display(this, "Please fill in all fields.");

                // put the cursor on the box that is still empty
                if (string.IsNullOrWhiteSpace(txtbUsername.Text))
                    txtbUsername.Focus();
                else
                    txtbPassword.Focus();
                return;
            }

            if (!Session.Login(txtbUsername.Text, txtbPassword.Text))
            {
                CartoonPopup.Display(this, "Invalid username or password.");
                txtbPassword.Clear();
                txtbPassword.Focus();
                return;
            }

            if (Session.IsAdmin)
                new frmAdminMain().Show();
            else
                new frmStart().Show();

            this.Hide();
        }

        private void btnBack_Click(object sender, EventArgs e)
        {
            bool typed = txtbUsername.Text.Length > 0 || txtbPassword.Text.Length > 0;
            string question = typed
                ? "Leave this page? What you typed will be erased."
                : "Leave the admin login page?";

            if (!CartoonPopup.Confirm(this, question, "Go back", "Go back", "Stay"))
                return;

            txtbUsername.Clear();
            txtbPassword.Clear();
            // always go back to frmStart, using the one that is already open if there is one
            Form start = Application.OpenForms.OfType<frmStart>().FirstOrDefault() ?? new frmStart();
            start.Show();
            this.Hide();
        }

        // ---------- look of the form ----------

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);

            ui = Math.Max(0.75f, Math.Min(1.25f, ClientSize.Height / 760f));
            DoubleBuffered = true;
            CartoonUI.SetBackground(this, "all_background.png");

            BuildCard();

            // hide everything left over from the old design (labels, empty panels)
            foreach (Control old in Controls)
                if (old != pnlLogin) old.Visible = false;

            btnBack.Click += btnBack_Click;
            AcceptButton = btnAdminLogin; // Enter
            CancelButton = btnBack;       // Esc
            ActiveControl = txtbUsername; // start typing right away

            Resize += (sender, args) => CenterCard();
            CenterCard();
        }

        private void BuildCard()
        {
            pnlLogin = new Panel
            {
                BackColor = Color.Transparent,
                Size = new Size(Px(560), Px(464))
            };

            // stops the panel from flickering
            typeof(Control).GetProperty("DoubleBuffered", BindingFlags.Instance | BindingFlags.NonPublic)
                           .SetValue(pnlLogin, true, null);

            Font titleFont = CartoonUI.CartoonFont(46 * ui);

            pnlLogin.Paint += (sender, e) =>
            {
                CartoonUI.RivetFrame(e.Graphics, pnlLogin.Size, ui);
                CartoonUI.OutlinedText(e.Graphics, "Admin login", titleFont,
                    new RectangleF(0, Px(52), pnlLogin.Width - Px(12), Px(64)), ui);
            };

            AddField("Username", txtbUsername, 140, 0);
            AddField("Password", txtbPassword, 224, 1);
            txtbPassword.UseSystemPasswordChar = true;

            AddButton(btnAdminLogin, "Login", 286, 2, false);
            AddButton(btnBack, "Go back", 72, 3, true);

            Controls.Add(pnlLogin);
            pnlLogin.BringToFront();
        }

        private void AddField(string caption, TextBox box, int y, int order)
        {
            pnlLogin.Controls.Add(new Label
            {
                Text = caption,
                Font = CartoonUI.CartoonFont(18 * ui),
                ForeColor = CartoonUI.Ink,
                BackColor = CartoonUI.Paper,
                AutoSize = false,
                Bounds = new Rectangle(Px(72), Px(y), Px(404), Px(24))
            });

            pnlLogin.Controls.Add(new InkField(box, ui)
            {
                Bounds = new Rectangle(Px(72), Px(y + 28), Px(404), Px(48)),
                TabIndex = order
            });
        }

        private void AddButton(Button button, string text, int x, int order, bool light)
        {
            CartoonUI.StyleButton(button, text, ui, light);
            button.Parent = pnlLogin;
            button.Dock = DockStyle.None;
            button.Anchor = AnchorStyles.None;
            button.Bounds = new Rectangle(Px(x), Px(332), Px(190), Px(68));
            button.TabIndex = order;
        }

        private void CenterCard()
        {
            pnlLogin.Location = new Point((ClientSize.Width - pnlLogin.Width) / 2,
                                          (ClientSize.Height - pnlLogin.Height) / 2);
        }

        private int Px(int value)
        {
            return (int)Math.Round(value * ui);
        }
    }
}