using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace lalaspin
{
    // The text area inside a CartoonSheet. It draws headings, numbered items, label and value rows,
    // blank lines to write on, and a logo header, one after the other.
    public class SheetBody : Control
    {
        private enum Kind { Heading, Item, Field, Rule, Gap, Slots, Logo }

        private class Block
        {
            public Kind Kind;
            public string Text, Value, Marker;
            public string[] Names;
            public int Space;
            public Image Picture;
        }

        private readonly List<Block> blocks = new List<Block>();
        private readonly float s;
        private readonly Font headingFont, bodyFont, boldFont, titleFont;

        public SheetBody(float scale)
        {
            s = scale;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = CartoonUI.Paper;
            TabStop = false;

            headingFont = CartoonUI.CartoonFont(24 * s);
            titleFont = CartoonUI.CartoonFont(36 * s);
            bodyFont = new Font("Segoe UI", 18 * s, FontStyle.Regular, GraphicsUnit.Pixel);
            boldFont = new Font("Segoe UI", 18 * s, FontStyle.Bold, GraphicsUnit.Pixel);
        }

        public void AddHeading(string text) { blocks.Add(new Block { Kind = Kind.Heading, Text = text }); }
        public void AddRule() { blocks.Add(new Block { Kind = Kind.Rule }); }
        public void AddGap(int space) { blocks.Add(new Block { Kind = Kind.Gap, Space = space }); }

        // marker is the number or bullet in front, leave it empty for a plain paragraph
        public void AddItem(string marker, string text) { blocks.Add(new Block { Kind = Kind.Item, Marker = marker, Text = text }); }

        // an empty value shows a blank line to write on
        public void AddField(string label, string value) { blocks.Add(new Block { Kind = Kind.Field, Text = label, Value = value }); }

        // numbered rows in two columns, an empty name shows a blank line
        public void AddSlots(string[] names) { blocks.Add(new Block { Kind = Kind.Slots, Names = names }); }

        public void AddLogo(string name, string version, Image picture)
        {
            blocks.Add(new Block { Kind = Kind.Logo, Text = name, Value = version, Picture = picture });
        }

        public int Measure(int width)
        {
            return Run(null, width);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            Run(e.Graphics, Width);
        }

        private int P(int value)
        {
            return (int)Math.Round(value * s);
        }

        private void DrawBlank(Graphics g, int x1, int x2, int y)
        {
            using (var pen = new Pen(CartoonUI.Ink, 2 * s) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                g.DrawLine(pen, x1, y, x2, y);
        }

        // Lays everything out from the top. With a Graphics it also draws, without one it only measures.
        private int Run(Graphics g, int width)
        {
            const TextFormatFlags pad = TextFormatFlags.NoPadding | TextFormatFlags.Left;
            const TextFormatFlags wrap = pad | TextFormatFlags.WordBreak | TextFormatFlags.Top;
            const TextFormatFlags line = pad | TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
            Color ink = CartoonUI.Ink;
            int y = 0;

            foreach (Block b in blocks)
            {
                switch (b.Kind)
                {
                    case Kind.Gap:
                        y += P(b.Space);
                        break;

                    case Kind.Rule:
                        if (g != null)
                            using (var pen = new Pen(ink, 3 * s) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                                g.DrawLine(pen, P(2), y + P(6), width - P(2), y + P(6));
                        y += P(14);
                        break;

                    case Kind.Heading:
                        if (g != null)
                            TextRenderer.DrawText(g, b.Text, headingFont, new Rectangle(0, y, width, P(36)), ink, line);
                        y += P(36);
                        break;

                    case Kind.Item:
                    {
                        int markerWidth = string.IsNullOrEmpty(b.Marker) ? 0 : P(28);
                        int textWidth = width - markerWidth;
                        int height = TextRenderer.MeasureText(b.Text, bodyFont, new Size(textWidth, int.MaxValue), wrap).Height;
                        if (g != null)
                        {
                            if (markerWidth > 0)
                                TextRenderer.DrawText(g, b.Marker, boldFont, new Rectangle(0, y, markerWidth, height), ink, pad | TextFormatFlags.Top);
                            TextRenderer.DrawText(g, b.Text, bodyFont, new Rectangle(markerWidth, y, textWidth, height), ink, wrap);
                        }
                        y += height + P(8);
                        break;
                    }

                    case Kind.Field:
                    {
                        int labelWidth = P(110);
                        if (g != null)
                        {
                            TextRenderer.DrawText(g, b.Text, boldFont, new Rectangle(0, y, labelWidth, P(32)), ink, line);
                            if (string.IsNullOrEmpty(b.Value))
                                DrawBlank(g, labelWidth, width, y + P(26));
                            else
                                TextRenderer.DrawText(g, b.Value, bodyFont, new Rectangle(labelWidth, y, width - labelWidth, P(32)), ink, line);
                        }
                        y += P(32);
                        break;
                    }

                    case Kind.Slots:
                    {
                        int gap = P(28);
                        int columnWidth = (width - gap) / 2;
                        int numberWidth = P(30);
                        if (g != null)
                            for (int i = 0; i < b.Names.Length; i++)
                            {
                                int x = (i % 2) * (columnWidth + gap);
                                int top = y + (i / 2) * P(32);
                                TextRenderer.DrawText(g, (i + 1) + ".", boldFont, new Rectangle(x, top, numberWidth, P(32)), ink, line);
                                if (string.IsNullOrEmpty(b.Names[i]))
                                    DrawBlank(g, x + numberWidth, x + columnWidth, top + P(26));
                                else
                                    TextRenderer.DrawText(g, b.Names[i], bodyFont,
                                        new Rectangle(x + numberWidth, top, columnWidth - numberWidth, P(32)), ink, line);
                            }
                        y += ((b.Names.Length + 1) / 2) * P(32);
                        break;
                    }

                    case Kind.Logo:
                    {
                        int box = P(104);
                        if (g != null)
                        {
                            if (b.Picture != null)
                            {
                                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                                g.DrawImage(b.Picture, new Rectangle(0, y, box, box));
                            }
                            int x = box + P(20);
                            TextRenderer.DrawText(g, b.Text, titleFont, new Rectangle(x, y + P(20), width - x, P(48)), ink, line);
                            TextRenderer.DrawText(g, b.Value, bodyFont, new Rectangle(x, y + P(68), width - x, P(28)), ink, line);
                        }
                        y += box;
                        break;
                    }
                }
            }
            return y;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                headingFont.Dispose();
                titleFont.Dispose();
                bodyFont.Dispose();
                boldFont.Dispose();
                foreach (Block b in blocks)
                    if (b.Picture != null) b.Picture.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    // A bigger cartoon popup with a title, a text area and one OK button.
    // It shrinks itself if the screen is too short, so nothing needs a scroll bar.
    public class CartoonSheet : Form
    {
        // Fill these in when you have the names. A blank one shows an empty line to write on.
        private static readonly string[] Members = { "", "", "", "", "", "" };
        private const string Adviser = "";

        private const string TeamName = "Group 1 - Grupo ng mga Halimaw";
        private const string Subject = "EDP";
        private const string School = "STI Tarlac";
        private const string Version = "Version 1.0";
        private const string Phone = "09673629123";
        private const string Email = "batumbakal@gmail.com";
        private const string LogoFile = "retro_slot_machine_deep.png";

        private readonly string title;
        private readonly float s;
        private readonly Font titleFont;

        // Terms of use, with the responsible play notes at the bottom.
        public static void ShowTerms(Form owner)
        {
            Open(owner, "Terms of use", 680, body =>
            {
                body.AddItem("1.", "You must be 21 or older to create an account.");
                body.AddItem("2.", "Keep your username and password private. Everything done with your account is your responsibility.");
                body.AddItem("3.", "Every spin is random. A past result does not change the next one.");
                body.AddItem("4.", "Top-ups cannot be refunded once they are added to your balance.");
                body.AddItem("5.", "Accounts that cheat or tamper with the game may be closed.");
                body.AddItem("6.", "These terms may change at any time.");

                body.AddGap(4);
                body.AddRule();
                body.AddGap(6);
                body.AddHeading("Responsible play");
                body.AddItem("\u2022", "Play for fun, not to make money.");
                body.AddItem("\u2022", "Only play with money you can afford to lose.");
                body.AddItem("\u2022", "Set a limit before you start and stop when you reach it.");
                body.AddItem("\u2022", "Take a break when it stops being fun.");
                body.AddItem("\u2022", "If gambling is causing you stress or problems, talk to someone you trust.");
            });
        }

        // About the game and the team, with the contact details at the bottom.
        public static void ShowAbout(Form owner)
        {
            Open(owner, "About", 680, body =>
            {
                body.AddLogo("Lalaspin", Version, CartoonUI.LoadImage(LogoFile));
                body.AddGap(10);
                body.AddField("Made by", TeamName);
                body.AddField("Subject", Subject);
                body.AddField("School", School);
                body.AddField("Prof.", Adviser);

                body.AddGap(6);
                body.AddRule();
                body.AddGap(6);
                body.AddHeading("Members");
                body.AddSlots(Members);

                body.AddGap(6);
                body.AddRule();
                body.AddGap(6);
                body.AddHeading("Contact us");
                body.AddItem("", "Questions or trouble with the game? Reach us here.");
                body.AddField("Phone", Phone);
                body.AddField("Email", Email);
            });
        }

        // Builds the popup. If it is taller than the screen, it is built again a little smaller.
        private static void Open(Form owner, string title, int baseWidth, Action<SheetBody> fill)
        {
            float scale = Math.Max(0.6f, Math.Min(1.1f, owner.ClientSize.Height / 900f));
            int limit = (int)(owner.ClientSize.Height * 0.94);

            for (int attempt = 0; ; attempt++)
            {
                CartoonSheet sheet = new CartoonSheet(title, baseWidth, scale, fill);
                bool fits = sheet.ClientSize.Height <= limit || scale <= 0.6f || attempt >= 2;
                if (fits)
                {
                    using (sheet) sheet.ShowDialog(owner);
                    return;
                }

                scale = Math.Max(0.6f, scale * limit / sheet.ClientSize.Height);
                sheet.Dispose();
            }
        }

        private CartoonSheet(string heading, int baseWidth, float scale, Action<SheetBody> fill)
        {
            title = heading;
            s = scale;
            titleFont = CartoonUI.CartoonFont(42 * s);

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            BackColor = CartoonUI.Paper;

            int width = Px(baseWidth);
            int contentWidth = width - Px(12) - Px(112); // the frame shadow and a margin on both sides

            var body = new SheetBody(s);
            fill(body);
            int bodyHeight = body.Measure(contentWidth);
            body.Bounds = new Rectangle(Px(56), Px(124), contentWidth, bodyHeight);
            Controls.Add(body);

            var ok = new Button { DialogResult = DialogResult.OK };
            CartoonUI.StyleButton(ok, "OK", s);
            ok.Bounds = new Rectangle((width - Px(12) - Px(180)) / 2, body.Bottom + Px(20), Px(180), Px(64));
            Controls.Add(ok);

            AcceptButton = ok; // Enter
            CancelButton = ok; // Esc

            ClientSize = new Size(width, ok.Bottom + Px(68));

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

        protected override void Dispose(bool disposing)
        {
            if (disposing) titleFont.Dispose();
            base.Dispose(disposing);
        }

        private int Px(int value)
        {
            return (int)Math.Round(value * s);
        }
    }
}
