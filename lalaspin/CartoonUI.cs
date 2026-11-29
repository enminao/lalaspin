using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace lalaspin
{
    // Black-and-white cartoon drawing tools. Other forms can reuse these.
    public static class CartoonUI
    {
        public static readonly Color Ink = Color.FromArgb(20, 20, 20);
        public static readonly Color Dark = Color.FromArgb(43, 43, 43);
        public static readonly Color Hover = Color.FromArgb(74, 74, 74);
        public static readonly Color Metal = Color.FromArgb(166, 166, 166);
        public static readonly Color Paper = Color.FromArgb(230, 230, 230);
        public static readonly Color White = Color.FromArgb(250, 250, 250);

        // Where the pictures are on your computer.
        private const string ImageFolder = @"C:\Users\Ods\source\repos\lalaspin\IMAGES";

        // Loads a picture by file name. Returns null if it cannot be found.
        public static Image LoadImage(string fileName)
        {
            string path = Path.Combine(ImageFolder, fileName);

            // if the project was moved, look for an IMAGES folder above the .exe
            var folder = new DirectoryInfo(Application.StartupPath);
            while (!File.Exists(path) && folder != null)
            {
                path = Path.Combine(folder.FullName, "IMAGES", fileName);
                folder = folder.Parent;
            }

            return File.Exists(path) ? Image.FromFile(path) : null;
        }

        // Puts a picture behind the whole form without squishing it.
        public static void SetBackground(Form form, string fileName)
        {
            form.BackColor = Metal;

            Size size = form.ClientSize;
            using (Image picture = LoadImage(fileName))
            {
                if (picture == null || size.Width == 0 || size.Height == 0) return;

                var scaled = new Bitmap(size.Width, size.Height);
                using (var g = Graphics.FromImage(scaled))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    float zoom = Math.Max((float)size.Width / picture.Width, (float)size.Height / picture.Height);
                    float w = picture.Width * zoom, h = picture.Height * zoom;
                    g.DrawImage(picture, (size.Width - w) / 2, (size.Height - h) / 2, w, h);
                }

                form.BackgroundImage = scaled;
                form.BackgroundImageLayout = ImageLayout.None;
            }
        }

        // Uses the first cartoon-looking font that is installed on this computer.
        public static Font CartoonFont(float pixels)
        {
            string[] wanted = { "Cooper Black", "Arial Rounded MT Bold", "Segoe UI" };
            string name = wanted.FirstOrDefault(w => FontFamily.Families.Any(f => f.Name == w))
                          ?? FontFamily.GenericSansSerif.Name;
            FontStyle style = name == "Segoe UI" ? FontStyle.Bold : FontStyle.Regular;
            return new Font(name, pixels, style, GraphicsUnit.Pixel);
        }

        public static GraphicsPath Rounded(RectangleF r, float radius)
        {
            float d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        // A rounded box with a fill and a thick ink outline.
        public static void Box(Graphics g, RectangleF r, float radius, Color fill, float outline)
        {
            using (var path = Rounded(r, radius))
            using (var brush = new SolidBrush(fill))
            using (var pen = new Pen(Ink, outline))
            {
                g.FillPath(brush, path);
                if (outline > 0) g.DrawPath(pen, path);
            }
        }

        // The riveted metal frame, like small_frame.png, but it fits any size without stretching.
        public static void RivetFrame(Graphics g, Size size, float s)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;

            float shadow = 12 * s;
            var outer = new RectangleF(3 * s, 3 * s, size.Width - shadow - 6 * s, size.Height - shadow - 6 * s);

            using (var path = Rounded(new RectangleF(outer.X + shadow, outer.Y + shadow, outer.Width, outer.Height), 24 * s))
            using (var brush = new SolidBrush(Color.FromArgb(80, 0, 0, 0)))
                g.FillPath(brush, path);

            Box(g, outer, 24 * s, Metal, 6 * s);
            Box(g, RectangleF.Inflate(outer, -28 * s, -28 * s), 12 * s, Paper, 4 * s);

            float edge = 14 * s;
            float[] xs = { outer.Left + edge, outer.Left + outer.Width / 2, outer.Right - edge };
            float[] ys = { outer.Top + edge, outer.Top + outer.Height / 2, outer.Bottom - edge };

            for (int i = 0; i < 3; i++)
                for (int j = 0; j < 3; j++)
                {
                    if (i == 1 && j == 1) continue; // no rivet in the middle of the card
                    float r = 6 * s;
                    Box(g, new RectangleF(xs[i] - r, ys[j] - r, r * 2, r * 2), r - 0.1f, Paper, 3 * s);
                }
        }

        // Big white letters with an ink outline and a shadow, like the A K Q J symbols.
        public static void OutlinedText(Graphics g, string text, Font font, RectangleF area, float s)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (var path = new GraphicsPath())
            using (var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            using (var pen = new Pen(Ink, 8 * s) { LineJoin = LineJoin.Round })
            using (var white = new SolidBrush(White))
            using (var shade = new SolidBrush(Metal))
            {
                path.AddString(text, font.FontFamily, (int)font.Style, font.Size, area, format);

                var state = g.Save();
                g.TranslateTransform(5 * s, 5 * s);
                g.FillPath(shade, path);
                g.Restore(state);

                g.DrawPath(pen, path);
                g.FillPath(white, path);
            }
        }

        // Restyles a normal Button. Its Click event stays the same.
        // Use light = true for the less important button, like "Go back".
        public static void StyleButton(Button button, string text, float s, bool light = false)
        {
            button.Text = text;
            button.Font = CartoonFont(26 * s);
            button.FlatStyle = FlatStyle.Flat;
            button.FlatAppearance.BorderSize = 0;
            button.BackgroundImage = null;
            button.Image = null;
            button.BackColor = Paper;
            button.Cursor = Cursors.Hand;

            button.Paint += (sender, e) =>
            {
                Graphics g = e.Graphics;
                if (button.BackColor != Color.Transparent) g.Clear(Paper);   // was: g.Clear(Paper);
                g.SmoothingMode = SmoothingMode.AntiAlias;

                bool over = button.ClientRectangle.Contains(button.PointToClient(Control.MousePosition));
                bool pressed = over && button.Capture && Control.MouseButtons == MouseButtons.Left;
                float drop = 6 * s;
                float move = pressed ? drop - 2 * s : 0;

                var face = new RectangleF(2 * s, 2 * s, button.Width - drop - 4 * s, button.Height - drop - 4 * s);
                float radius = face.Height / 2 - 0.1f;

                Box(g, new RectangleF(face.X + drop, face.Y + drop, face.Width, face.Height), radius, Metal, 0);
                face.Offset(move, move);
                Color fill = light ? (over ? Metal : White) : (over ? Hover : Dark);
                Color letters = light ? Ink : White;
                Box(g, face, radius, fill, 4 * s);

                // ring that shows which button the keyboard is on
                if (button.Focused)
                    using (var path = Rounded(RectangleF.Inflate(face, -6 * s, -6 * s), radius - 6 * s))
                    using (var pen = new Pen(letters, 2 * s) { DashStyle = DashStyle.Dash })
                        g.DrawPath(pen, path);

                TextRenderer.DrawText(g, button.Text, button.Font, Rectangle.Round(face), letters,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            };
        }
    }

    // A rounded, ink-outlined holder for a normal TextBox.
    public class InkField : Panel
    {
        private readonly TextBox box;
        private readonly float s;

        public InkField(TextBox textBox, float scale)
        {
            box = textBox;
            s = scale;
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = CartoonUI.Paper;
            Cursor = Cursors.IBeam;

            box.Multiline = false;
            box.Dock = DockStyle.None;
            box.Anchor = AnchorStyles.Top | AnchorStyles.Left;
            box.BorderStyle = BorderStyle.None;
            box.BackColor = CartoonUI.White;
            box.ForeColor = CartoonUI.Ink;
            box.Font = new Font("Segoe UI", 20 * s, FontStyle.Regular, GraphicsUnit.Pixel);
            Controls.Add(box);

            box.Enter += (sender, e) => Invalidate();
            box.Leave += (sender, e) => Invalidate();
            Click += (sender, e) => box.Focus();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            if (box == null) return;

            int pad = (int)(16 * s);
            box.SetBounds(pad, (Height - box.PreferredHeight) / 2, Width - pad * 2, box.PreferredHeight);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            // the outline gets thicker on the field you are typing in
            float line = (box.Focused ? 5 : 3) * s;
            var r = new RectangleF(line / 2, line / 2, Width - line - 1, Height - line - 1);
            CartoonUI.Box(e.Graphics, r, 12 * s, CartoonUI.White, line);
        }
    }

    // A cartoon replacement for MessageBox.
    public class CartoonPopup : Form
    {
        private readonly string title;
        private readonly float s;
        private readonly Font titleFont;

        public static void Display(Form owner, string message, string title = "Hold on")
        {
            float scale = Math.Max(0.75f, Math.Min(1.25f, owner.ClientSize.Height / 760f));
            using (var popup = new CartoonPopup(message, title, scale))
                popup.ShowDialog(owner);
        }

        // Asks a question. Returns true only if the "yes" button was clicked.
        public static bool Confirm(Form owner, string message, string title, string yesText, string noText)
        {
            float scale = Math.Max(0.75f, Math.Min(1.25f, owner.ClientSize.Height / 760f));
            using (var popup = new CartoonPopup(message, title, scale, yesText, noText))
                return popup.ShowDialog(owner) == DialogResult.Yes;
        }

        private CartoonPopup(string message, string heading, float scale,
                             string yesText = null, string noText = null)
        {
            title = heading;
            s = scale;
            titleFont = CartoonUI.CartoonFont(42 * s);

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            BackColor = CartoonUI.Paper;

            var text = new Label
            {
                Text = message,
                Font = CartoonUI.CartoonFont(20 * s),
                ForeColor = CartoonUI.Ink,
                BackColor = CartoonUI.Paper,
                TextAlign = ContentAlignment.MiddleCenter,
                UseMnemonic = false
            };

            // the popup grows taller when the message is long, like a database error
            var room = new Size(Px(400), int.MaxValue);
            int textHeight = Math.Max(Px(48),
                TextRenderer.MeasureText(message, text.Font, room, TextFormatFlags.WordBreak).Height + Px(8));
            text.Bounds = new Rectangle(Px(60), Px(116), Px(400), textHeight);

            int buttonTop = text.Bottom + Px(24);
            Controls.Add(text);

            // the safe button: "OK" on a message, or the "no" answer on a question
            var safe = new Button { DialogResult = yesText == null ? DialogResult.OK : DialogResult.No };
            Controls.Add(safe);

            if (yesText == null)
            {
                CartoonUI.StyleButton(safe, "OK", s);
                safe.Bounds = new Rectangle(Px(170), buttonTop, Px(180), Px(64));
            }
            else
            {
                CartoonUI.StyleButton(safe, noText, s);
                safe.Bounds = new Rectangle(Px(60), buttonTop, Px(190), Px(64));

                var yes = new Button { DialogResult = DialogResult.Yes };
                CartoonUI.StyleButton(yes, yesText, s, true);
                yes.Bounds = new Rectangle(Px(270), buttonTop, Px(190), Px(64));
                Controls.Add(yes);
            }

            AcceptButton = safe; // Enter
            CancelButton = safe; // Esc

            ClientSize = new Size(Px(532), safe.Bottom + Px(68));

            // cuts the window into the rounded shape of the frame
            using (var shape = CartoonUI.Rounded(
                new RectangleF(0, 0, ClientSize.Width - 12 * s, ClientSize.Height - 12 * s), 27 * s))
                Region = new Region(shape);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            CartoonUI.RivetFrame(e.Graphics, ClientSize, s);
            CartoonUI.OutlinedText(e.Graphics, title, titleFont,
                new RectangleF(0, Px(44), ClientSize.Width - Px(12), Px(64)), s);
        }

        private int Px(int value)
        {
            return (int)Math.Round(value * s);
        }
    }
}