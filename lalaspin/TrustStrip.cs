using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace lalaspin
{
    // Three small notices along the bottom of a screen: the age limit with a "Play responsibly"
    // link, the payment method, and the copyright. Its background is see-through, so it sits
    // right on the background picture. Other forms can reuse it.
    public class TrustStrip : Control
    {
        // raised when "Play responsibly" is clicked, the form decides what opens
        public event EventHandler ResponsibleClicked;

        private const string GCashFile = "GCash_logo.png"; // in the IMAGES folder
        private const string AgeText = "21+";              // matches rule 1 of the Terms of use
        private const string ResponsibleText = "Play responsibly";
        private const string GCashText = "Top up with GCash";
        private readonly string copyrightText = "\u00A9 " + DateTime.Now.Year + " Lalaspin";

        private readonly float s;
        private readonly Font textFont, linkFont, badgeFont;
        private Bitmap gcashMark;
        private int leftEdge, rightEdge;
        private Rectangle leftPill, middlePill, rightPill;
        private bool overLeft;

        // sizes in layout units, they grow with the screen like the rest of the form
        private const float PillHeight = 46, SidePadding = 20, Gap = 12, BadgeSize = 36;
        private const float TextSize = 20, BadgeTextSize = 14;

        public TrustStrip(float scale)
        {
            s = scale;
            SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint |
                     ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.Selectable, false);
            BackColor = Color.Transparent;
            TabStop = false;

            textFont = CartoonUI.CartoonFont(TextSize * s);
            linkFont = new Font(textFont, textFont.Style | FontStyle.Underline);
            badgeFont = CartoonUI.CartoonFont(BadgeTextSize * s);

            using (Image logo = CartoonUI.LoadImage(GCashFile))
                if (logo != null) gcashMark = CropMark(logo);
        }

        // The file is a big blue card with the G on top and the word GCash below it.
        // Only the G is kept, because the word is too small to read at this size and the
        // text next to it already says GCash.
        private static Bitmap CropMark(Image logo)
        {
            var area = new Rectangle((int)(logo.Width * 0.2938f), 0,
                                     (int)(logo.Width * 0.4195f), (int)(logo.Height * 0.642f));
            var mark = new Bitmap(320, (int)Math.Round(320f * area.Height / area.Width));
            using (var g = Graphics.FromImage(mark))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                g.DrawImage(logo, new Rectangle(0, 0, mark.Width, mark.Height), area, GraphicsUnit.Pixel);
            }
            return mark;
        }

        // Where the first and last pill line up, in the strip's own pixels.
        public void SetEdges(int left, int right)
        {
            leftEdge = left;
            rightEdge = right;
            Invalidate();
        }

        private int Px(float value)
        {
            return (int)Math.Round(value * s);
        }

        private int TextWidth(string text, Font font)
        {
            return TextRenderer.MeasureText(text, font, new Size(int.MaxValue, int.MaxValue),
                                            TextFormatFlags.NoPadding | TextFormatFlags.SingleLine).Width;
        }

        private void LayoutPills()
        {
            int h = Px(PillHeight);
            int top = (Height - h) / 2;
            int pad = Px(SidePadding), gap = Px(Gap), badge = Px(BadgeSize);
            int chipWidth = gcashMark == null ? 0 : (int)Math.Round(badge * (float)gcashMark.Width / gcashMark.Height);

            int leftWidth = pad + badge + gap + TextWidth(ResponsibleText, linkFont) + pad;
            int middleWidth = pad + (chipWidth > 0 ? chipWidth + gap : 0) + TextWidth(GCashText, textFont) + pad;
            int rightWidth = pad + TextWidth(copyrightText, textFont) + pad;

            leftPill = new Rectangle(leftEdge, top, leftWidth, h);
            middlePill = new Rectangle((Width - middleWidth) / 2, top, middleWidth, h);
            rightPill = new Rectangle(rightEdge - rightWidth, top, rightWidth, h);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            LayoutPills();

            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            const TextFormatFlags centered = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                                             TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            const TextFormatFlags leftAligned = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                                                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            int pad = Px(SidePadding), gap = Px(Gap), badge = Px(BadgeSize);

            // left: the age badge and the link to the Terms of use
            DrawPill(g, leftPill, overLeft ? CartoonUI.Metal : CartoonUI.White);
            var circle = new Rectangle(leftPill.X + pad - Px(4), leftPill.Y + (leftPill.Height - badge) / 2, badge, badge);
            CartoonUI.Box(g, circle, badge / 2f - 0.1f, CartoonUI.Dark, 3 * s);
            TextRenderer.DrawText(g, AgeText, badgeFont, circle, CartoonUI.White, centered);
            var linkArea = new Rectangle(circle.Right + gap, leftPill.Y, leftPill.Right - circle.Right - gap - pad, leftPill.Height);
            TextRenderer.DrawText(g, ResponsibleText, linkFont, linkArea, CartoonUI.Ink, leftAligned);

            // middle: the payment method
            DrawPill(g, middlePill, CartoonUI.White);
            int x = middlePill.X + pad;
            if (gcashMark != null)
            {
                int chipWidth = (int)Math.Round(badge * (float)gcashMark.Width / gcashMark.Height);
                var chip = new Rectangle(x, middlePill.Y + (middlePill.Height - badge) / 2, chipWidth, badge);
                using (var path = CartoonUI.Rounded(chip, 7 * s))
                {
                    var state = g.Save();
                    g.SetClip(path, CombineMode.Replace);
                    g.DrawImage(gcashMark, chip);
                    g.Restore(state);
                    using (var pen = new Pen(CartoonUI.Ink, 3 * s))
                        g.DrawPath(pen, path);
                }
                x = chip.Right + gap;
            }
            TextRenderer.DrawText(g, GCashText, textFont,
                new Rectangle(x, middlePill.Y, middlePill.Right - x - pad, middlePill.Height), CartoonUI.Ink, leftAligned);

            // right: the copyright
            DrawPill(g, rightPill, CartoonUI.White);
            TextRenderer.DrawText(g, copyrightText, textFont, rightPill, CartoonUI.Ink, centered);
        }

        // A white pill with an ink outline and a soft drop shadow, like the light buttons.
        private void DrawPill(Graphics g, Rectangle bounds, Color fill)
        {
            float drop = 4 * s;
            RectangleF face = RectangleF.Inflate(bounds, -1.5f * s, -1.5f * s);
            float radius = face.Height / 2 - 0.1f;

            CartoonUI.Box(g, new RectangleF(face.X + drop, face.Y + drop, face.Width, face.Height),
                          radius, Color.FromArgb(80, 0, 0, 0), 0);
            CartoonUI.Box(g, face, radius, fill, 3 * s);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            LayoutPills();
            SetOverLeft(leftPill.Contains(e.Location));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            SetOverLeft(false);
        }

        private void SetOverLeft(bool value)
        {
            if (value == overLeft) return;
            overLeft = value;
            Cursor = value ? Cursors.Hand : Cursors.Default;
            Invalidate();
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            LayoutPills();
            if (e.Button == MouseButtons.Left && leftPill.Contains(e.Location))
                ResponsibleClicked?.Invoke(this, EventArgs.Empty);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                textFont.Dispose();
                linkFont.Dispose();
                badgeFont.Dispose();
                if (gcashMark != null) gcashMark.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}