using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;

namespace lalaspin
{
    // A riveted metal card. Its background is see-through, so the drop shadow
    // lands on the picture behind it. Other forms can reuse it.
    public class FramePanel : Panel
    {
        public string Title = "";
        public float Scale = 1f;

        // Use true for a panel that sits on top of other controls, like a menu. It is then solid
        // and cut to the rounded shape of the frame, so no square corners show over what is behind it.
        private bool floating;
        public bool Floating
        {
            get { return floating; }
            set
            {
                floating = value;
                BackColor = value ? CartoonUI.Paper : Color.Transparent;
                UpdateShape();
            }
        }

        private void UpdateShape()
        {
            if (!floating || Width == 0 || Height == 0) return;

            float shadow = 12 * Scale;
            var outer = new RectangleF(3 * Scale, 3 * Scale, Width - shadow - 6 * Scale, Height - shadow - 6 * Scale);
            using (var frame = CartoonUI.Rounded(outer, 24 * Scale))
            using (var drop = CartoonUI.Rounded(new RectangleF(outer.X + shadow, outer.Y + shadow, outer.Width, outer.Height), 24 * Scale))
            {
                var shape = new Region(frame);
                shape.Union(drop);
                Region = shape;
            }
        }

        protected override void OnSizeChanged(EventArgs e)
        {
            base.OnSizeChanged(e);
            UpdateShape();
        }

        public FramePanel()
        {
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            CartoonUI.RivetFrame(e.Graphics, ClientSize, Scale);

            if (Title.Length > 0)
                using (var font = CartoonUI.CartoonFont(42 * Scale))
                    CartoonUI.OutlinedText(e.Graphics, Title, font,
                        new RectangleF(0, 44 * Scale, ClientSize.Width - 12 * Scale, 64 * Scale), Scale);
        }
    }

    public partial class frmStart : Form
    {
        // change these two lines to swap the look of the screen
        private const string BackgroundFile = "most_background.png";
        private const string MachineFile = "retro_slot_machine_deep.png"; // copy it into the IMAGES folder
        private const float MachineTilt = -5f;

        private float scale = 1f;
        private bool built;

        private FramePanel card, helpMenu;
        private Label lblUser, lblPass;
        private InkField userField, passField;
        private Button btnHelp, btnAbout, btnTerms;
        private PictureBox picture;
        private Bitmap machineTilted, machineScaled;

        private const string LogoFile = "lalaspin_logo.png"; // copy it into the IMAGES folder
        private PictureBox logoBox;
        private Bitmap logoSource, logoScaled;

        // the three notices along the bottom, see TrustStrip.cs
        private TrustStrip strip;

        public frmStart()
        {
            InitializeComponent();

            // Form properties
            WindowState = FormWindowState.Maximized;
            FormBorderStyle = FormBorderStyle.None;
            KeyPreview = true;
            DoubleBuffered = true;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);

        }

        // Everything is built in Load, because only now the form has its real maximized size.
        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            BuildScreen();
            ApplyLayout();
            built = true;
            ActiveControl = txtUsernameLogin;
        }

        // Creates the new pieces and restyles the controls that are already in the designer.
        // Their names and Click events stay the same.
        private void BuildScreen()
        {
            scale = Math.Max(0.75f, Math.Min(1.4f, ClientSize.Height / 900f));
            float s = scale;

            // Anything else left in the designer, like the old "Don't have an account?" text or an
            // empty panel or picture box, would sit on top of the new layout, so it is hidden.
            // Delete such leftovers in the designer when you find them.
            Control[] keep = { txtUsernameLogin, txtPasswordLogin, btnSubmitLogin, lbRegisterLogin, btnAdmin, button1 };
            foreach (Control leftover in Controls.Cast<Control>().Where(c => !keep.Contains(c)).ToList())
                leftover.Visible = false;

            // the slot machine
            // it is cut to the edge of the drawing, so it can be stretched to an exact box
            using (Image original = CartoonUI.LoadImage(MachineFile))
                if (original != null) machineTilted = CropToContent(Tilt(original, MachineTilt));

            picture = new PictureBox { BackColor = Color.Transparent, SizeMode = PictureBoxSizeMode.Normal, TabStop = false };
            picture.MouseDown += (sender, e) => HideHelp();
            Controls.Add(picture);

            // the logo above the machine, copied into memory so the file is not locked
            using (Image original = CartoonUI.LoadImage(LogoFile))
                if (original != null) logoSource = new Bitmap(original);

            logoBox = new PictureBox { BackColor = Color.Transparent, SizeMode = PictureBoxSizeMode.Normal, TabStop = false };
            logoBox.MouseDown += (sender, e) => HideHelp();
            Controls.Add(logoBox);

            // the login card
            card = new FramePanel { Title = "Player login", Scale = s };
            card.MouseDown += (sender, e) => HideHelp();
            Controls.Add(card);

            lblUser = MakeLabel("Username", s);
            lblPass = MakeLabel("Password", s);

            txtPasswordLogin.UseSystemPasswordChar = true;
            userField = new InkField(txtUsernameLogin, s);
            passField = new InkField(txtPasswordLogin, s);

            CartoonUI.StyleButton(btnSubmitLogin, "Log in", s);
            btnSubmitLogin.AutoSize = false;
            btnSubmitLogin.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            AcceptButton = btnSubmitLogin; // Enter logs in

            lbRegisterLogin.AutoSize = false;
            lbRegisterLogin.Text = "No account yet? Create one";
            lbRegisterLogin.TextAlign = ContentAlignment.MiddleCenter;
            lbRegisterLogin.BackColor = CartoonUI.Paper;
            lbRegisterLogin.ForeColor = CartoonUI.Dark;
            lbRegisterLogin.Cursor = Cursors.Hand;
            Font linkFont = CartoonUI.CartoonFont(20 * s);
            lbRegisterLogin.Font = new Font(linkFont, linkFont.Style | FontStyle.Underline);
            lbRegisterLogin.MouseEnter += (sender, e) => lbRegisterLogin.ForeColor = CartoonUI.Hover;
            lbRegisterLogin.MouseLeave += (sender, e) => lbRegisterLogin.ForeColor = CartoonUI.Dark;

            userField.TabIndex = 0;
            passField.TabIndex = 1;
            btnSubmitLogin.TabIndex = 2;
            card.Controls.AddRange(new Control[] { lblUser, userField, lblPass, passField, btnSubmitLogin, lbRegisterLogin });

            // the three notices along the bottom
            strip = new TrustStrip(s);
            strip.MouseDown += (sender, e) => HideHelp();
            strip.ResponsibleClicked += (sender, e) => CartoonSheet.ShowTerms(this);
            Controls.Add(strip);

            // the "?" button and the small menu it opens
            helpMenu = new FramePanel { Scale = s, Floating = true, Visible = false };
            helpMenu.MouseDown += (sender, e) => HideHelp();

            btnAbout = new Button();
            btnTerms = new Button();
            CartoonUI.StyleButton(btnAbout, "About", s, true);
            CartoonUI.StyleButton(btnTerms, "Terms of use", s, true);
            CartoonUI.StyleButton(btnAdmin, "Admin log in", s, true);
            CartoonUI.StyleButton(button1, "Exit application", s);

            btnAbout.Click += (sender, e) => { HideHelp(); CartoonSheet.ShowAbout(this); };
            btnTerms.Click += (sender, e) => { HideHelp(); CartoonSheet.ShowTerms(this); };

            Button[] menuButtons = { btnAbout, btnTerms, btnAdmin, button1 };
            for (int i = 0; i < menuButtons.Length; i++)
            {
                menuButtons[i].AutoSize = false;
                menuButtons[i].Anchor = AnchorStyles.Top | AnchorStyles.Left;
                menuButtons[i].TabIndex = i;
                helpMenu.Controls.Add(menuButtons[i]);
            }

            btnHelp = new Button { TabIndex = 99 };
            CartoonUI.StyleButton(btnHelp, "?", s);
            btnHelp.BackColor = Color.Transparent; // the corners show the background picture, not a white square
            btnHelp.Click += (sender, e) =>
            {
                if (helpMenu.Visible) HideHelp(); else ShowHelp();
            };

            Controls.Add(helpMenu);
            Controls.Add(btnHelp);
            helpMenu.BringToFront();
            btnHelp.BringToFront();
        }

        // Puts every piece where it belongs. Layout units are for a 900px tall screen and grow with it.
        private void ApplyLayout()
        {
            int W = ClientSize.Width, H = ClientSize.Height;
            if (W == 0 || H == 0) return;

            var oldBackground = BackgroundImage;
            BackgroundImage = null;
            if (oldBackground != null) oldBackground.Dispose();
            CartoonUI.SetBackground(this, BackgroundFile);

            // Slot machine on the left, wider and shorter than its drawing.
            // These numbers are the red box, as a share of the screen. Change them to move or resize it.
            if (machineTilted != null)
            {
                var target = new Rectangle((int)(W * 0.0792), (int)(H * 0.270), (int)(W * 0.4219), (int)(H * 0.574));

                if (machineScaled != null) machineScaled.Dispose();
                machineScaled = new Bitmap(target.Width, target.Height);
                using (var g = Graphics.FromImage(machineScaled))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(machineTilted, 0, 0, target.Width, target.Height);
                }

                picture.Image = machineScaled;
                picture.Bounds = target;
            }

            // Logo above the machine, fitted inside the green box without stretching.
            if (logoSource != null)
            {
                var box = new Rectangle((int)(W * 0.0750), (int)(H * 0.103), (int)(W * 0.3714), (int)(H * 0.148));
                float fit = Math.Min((float)box.Width / logoSource.Width, (float)box.Height / logoSource.Height);
                var size = new Size((int)(logoSource.Width * fit), (int)(logoSource.Height * fit));

                if (logoScaled != null) logoScaled.Dispose();
                logoScaled = new Bitmap(size.Width, size.Height);
                using (var g = Graphics.FromImage(logoScaled))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.DrawImage(logoSource, 0, 0, size.Width, size.Height);
                }

                logoBox.Image = logoScaled;
                logoBox.Bounds = new Rectangle(box.X + (box.Width - size.Width) / 2,
                                               box.Y + (box.Height - size.Height) / 2, size.Width, size.Height);
            }

            // login card on the right
            card.Size = new Size(Px(560), Px(520));
            card.Location = new Point((int)(W * 0.73) - card.Width / 2, (H - card.Height) / 2);

            lblUser.Bounds = new Rectangle(Px(56), Px(124), Px(436), Px(28));
            userField.Bounds = new Rectangle(Px(56), Px(152), Px(436), Px(56));
            lblPass.Bounds = new Rectangle(Px(56), Px(220), Px(436), Px(28));
            passField.Bounds = new Rectangle(Px(56), Px(248), Px(436), Px(56));
            btnSubmitLogin.Bounds = new Rectangle(Px(144), Px(332), Px(260), Px(68));
            lbRegisterLogin.Bounds = new Rectangle(Px(56), Px(420), Px(436), Px(32));

            // "?" button in the top right corner, its menu hangs below it
            btnHelp.Size = new Size(Px(64), Px(64));
            btnHelp.Location = new Point(W - Px(32) - btnHelp.Width, Px(32));

            helpMenu.Size = new Size(Px(420), Px(428));
            btnAbout.Bounds = new Rectangle(Px(56), Px(56), Px(296), Px(64));
            btnTerms.Bounds = new Rectangle(Px(56), Px(136), Px(296), Px(64));
            btnAdmin.Bounds = new Rectangle(Px(56), Px(216), Px(296), Px(64));
            button1.Bounds = new Rectangle(Px(56), Px(296), Px(296), Px(64));
            helpMenu.Location = new Point(btnHelp.Right - (helpMenu.Width - Px(12)), btnHelp.Bottom + Px(8));

            // notices along the bottom, lined up with the machine on the left and the card on the right
            int stripHeight = Px(68);
            strip.Bounds = new Rectangle(0, H - stripHeight, W, stripHeight);
            strip.SetEdges((int)(W * 0.117), card.Right - Px(15));
        }

        private Label MakeLabel(string text, float s)
        {
            return new Label
            {
                Text = text,
                Font = CartoonUI.CartoonFont(20 * s),
                ForeColor = CartoonUI.Ink,
                BackColor = CartoonUI.Paper,
                TextAlign = ContentAlignment.MiddleLeft,
                AutoSize = false,
                UseMnemonic = false
            };
        }

        private int Px(int value)
        {
            return (int)Math.Round(value * scale);
        }

        // Cuts away the empty see-through border, so only the drawing itself is left.
        private static Bitmap CropToContent(Bitmap source)
        {
            int minX = source.Width, minY = source.Height, maxX = -1, maxY = -1;

            BitmapData data = source.LockBits(new Rectangle(0, 0, source.Width, source.Height),
                                              ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            try
            {
                var row = new byte[Math.Abs(data.Stride)];
                for (int y = 0; y < source.Height; y++)
                {
                    System.Runtime.InteropServices.Marshal.Copy(IntPtr.Add(data.Scan0, y * data.Stride), row, 0, row.Length);
                    for (int x = 0; x < source.Width; x++)
                        if (row[x * 4 + 3] > 12) // not see-through
                        {
                            if (x < minX) minX = x;
                            if (x > maxX) maxX = x;
                            if (y < minY) minY = y;
                            maxY = y;
                        }
                }
            }
            finally
            {
                source.UnlockBits(data);
            }

            if (maxX < 0) return source; // nothing drawn, keep it as it is

            var area = new Rectangle(minX, minY, maxX - minX + 1, maxY - minY + 1);
            var cropped = new Bitmap(area.Width, area.Height);
            using (var g = Graphics.FromImage(cropped))
                g.DrawImage(source, new Rectangle(0, 0, area.Width, area.Height), area, GraphicsUnit.Pixel);

            source.Dispose();
            return cropped;
        }

        // Rotates a picture on a see-through canvas that is big enough to keep every corner.
        private static Bitmap Tilt(Image source, float degrees)
        {
            double rad = Math.Abs(degrees) * Math.PI / 180;
            int w = (int)Math.Ceiling(source.Width * Math.Cos(rad) + source.Height * Math.Sin(rad));
            int h = (int)Math.Ceiling(source.Width * Math.Sin(rad) + source.Height * Math.Cos(rad));

            var result = new Bitmap(w, h);
            using (var g = Graphics.FromImage(result))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TranslateTransform(w / 2f, h / 2f);
                g.RotateTransform(degrees);
                g.DrawImage(source, -source.Width / 2f, -source.Height / 2f, source.Width, source.Height);
            }
            return result;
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

        // Esc or a click anywhere else closes the menu
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape && helpMenu != null && helpMenu.Visible)
            {
                HideHelp();
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            HideHelp();
            base.OnMouseDown(e);
        }

        // When you come back here, for example after logging out, the form starts fresh.
        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible || !built) return;

            txtUsernameLogin.Clear();
            txtPasswordLogin.Clear();
            HideHelp();
            txtUsernameLogin.Focus();
        }

        protected override void OnFormClosed(FormClosedEventArgs e)
        {
            base.OnFormClosed(e);
            if (machineTilted != null) machineTilted.Dispose();
            if (machineScaled != null) machineScaled.Dispose();
            if (logoSource != null) logoSource.Dispose();
            if (logoScaled != null) logoScaled.Dispose();
        }

        // ---- the same buttons and events as before ----

        private void button1_Click(object sender, EventArgs e)
        {
            Application.Exit();
        }

        private void lbRegisterLogin_Click(object sender, EventArgs e)
        {
            frmRegistration reg = new frmRegistration();
            reg.Show();
            this.Hide();
        }

        private void btnSubmitLogin_Click(object sender, EventArgs e)
        {
            string user = txtUsernameLogin.Text.Trim();

            if (user.Length == 0 || txtPasswordLogin.Text.Length == 0)
            {
                CartoonPopup.Display(this, "Enter your username and password.", "Hold on");
                return;
            }

            // Session.Login fills the username, balance, admin flag and phone number in one go
            if (Session.Login(user, txtPasswordLogin.Text))
            {
                frmMain main = new frmMain();
                // Log out shows this form before closing the game, so the app only exits
                // when the game is closed in some other way.
                main.FormClosed += (sender2, args) =>
                {
                    // Exit only if no start form came back (Log out shows one before closing the game)
                    if (!Application.OpenForms.OfType<frmStart>().Any(f => f.Visible))
                        Application.Exit();
                };
                main.Show();
                this.Hide();
            }
            else
            {
                CartoonPopup.Display(this, "Wrong username or password.", "Try again");
                txtPasswordLogin.Clear();
                txtPasswordLogin.Focus();
            }
        }

        private void btnAdmin_Click(object sender, EventArgs e)
        {
            FrmAdmin admin = new FrmAdmin();
            admin.Show();
            this.Hide();
        }
    }
}