using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace lalaspin
{
    // The look of the Top Up / QR / Withdraw pages: thick ink outlines, flat grey, and a hard
    // offset shadow with no blur, like a cut-out cartoon cel. Same colors as the round buttons.
    internal static class Ink
    {
        public static readonly Color Line = Color.FromArgb(30, 30, 30);
        public static readonly Color Paper = Color.FromArgb(245, 245, 245);
        public static readonly Color Steel = Color.FromArgb(176, 176, 176);
        public static readonly Color Muted = Color.FromArgb(105, 105, 105);
        public const int Shadow = 4; // how far the hard shadow sticks out to the right and down

        private static readonly bool hasBlack = IsInstalled("Segoe UI Black");

        // chunky heavy type for titles, numbers and buttons (falls back to Segoe UI bold)
        public static Font Heavy(float size)
        {
            return new Font(hasBlack ? "Segoe UI Black" : "Segoe UI", size,
                hasBlack ? FontStyle.Regular : FontStyle.Bold);
        }

        private static bool IsInstalled(string name)
        {
            using (var f = new Font(name, 10)) return f.Name == name;
        }
    }

    // A riveted steel plate: ink outline, grey rim with rivets, paper inside.
    internal class PlatePanel : Panel
    {
        public PlatePanel()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = Ink.Paper;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = Width, h = Height;

            using (var steel = new SolidBrush(Ink.Steel)) g.FillRectangle(steel, 0, 0, w, h);
            using (var paper = new SolidBrush(Ink.Paper)) g.FillRectangle(paper, 12, 12, w - 24, h - 24);
            using (var thin = new Pen(Ink.Line, 2)) g.DrawRectangle(thin, 12, 12, w - 25, h - 25);
            using (var heavy = new Pen(Ink.Line, 3)) g.DrawRectangle(heavy, 1, 1, w - 3, h - 3);

            // rivets: four corners and the middle of each side
            float[] xs = { 7.5f, w / 2f, w - 7.5f };
            float[] ys = { 7.5f, h / 2f, h - 7.5f };
            using (var edge = new Pen(Ink.Line, 1.5f))
            using (var cap = new SolidBrush(Color.FromArgb(232, 232, 232)))
                foreach (float x in xs)
                    foreach (float y in ys)
                    {
                        if (x == w / 2f && y == h / 2f) continue;
                        g.FillEllipse(cap, x - 2.5f, y - 2.5f, 5, 5);
                        g.DrawEllipse(edge, x - 2.5f, y - 2.5f, 5, 5);
                    }
        }
    }

    // Flat button with an ink outline and a hard shadow. Pressing it drops the face onto the shadow.
    // Primary = dark face (same as the round buttons), otherwise paper.
    // The control is Shadow pixels bigger than the face on the right and bottom.
    internal class InkButton : Control
    {
        private readonly bool primary;
        private bool hover;
        private bool pressed;

        public InkButton(bool primary)
        {
            this.primary = primary;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            SetStyle(ControlStyles.StandardDoubleClick, false); // every fast click counts
            Font = Ink.Heavy(10);
            Cursor = Cursors.Hand;
            TabStop = false;
        }

        protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Ink.Paper);

            int s = Ink.Shadow;
            var face = new Rectangle(0, 0, Width - s, Height - s);
            if (pressed)
                face.Offset(s, s);
            else
                using (var shadow = new SolidBrush(Ink.Line))
                    g.FillRectangle(shadow, face.X + s, face.Y + s, face.Width, face.Height);

            Color fill = primary ? (hover ? Color.FromArgb(80, 80, 80) : Color.FromArgb(55, 55, 55))
                                 : (hover ? Color.FromArgb(222, 222, 222) : Ink.Paper);
            using (var brush = new SolidBrush(fill)) g.FillRectangle(brush, face);
            using (var outline = new Pen(Ink.Line, 3))
                g.DrawRectangle(outline, face.X + 1, face.Y + 1, face.Width - 3, face.Height - 3);

            TextRenderer.DrawText(g, Text, Font, face, primary ? Color.FromArgb(248, 248, 248) : Ink.Line,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);
        }
    }

    // A text box without the Windows look. It has the same Text, Clear, Focus and KeyDown as a TextBox,
    // so the code that uses it does not change. The hard shadow shows while the field has focus.
    internal class PlateField : Control
    {
        private readonly TextBox box = new TextBox();
        private bool focused;

        public PlateField()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);

            box.BorderStyle = BorderStyle.None;
            box.BackColor = Color.White;
            box.ForeColor = Ink.Line;
            box.Font = Ink.Heavy(14);
            box.TabStop = false;
            box.GotFocus += (s, e) => { focused = true; Invalidate(); };
            box.LostFocus += (s, e) => { focused = false; Invalidate(); };
            Controls.Add(box);
        }

        public override string Text { get { return box.Text; } set { box.Text = value; } }
        public void Clear() { box.Clear(); }
        public new bool Focus() { return box.Focus(); }
        public new event KeyEventHandler KeyDown { add { box.KeyDown += value; } remove { box.KeyDown -= value; } }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int s = Ink.Shadow;
            box.Width = Math.Max(10, Width - s - 24);
            box.Location = new Point(12, (Height - s - box.Height) / 2); // centered in the face
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            box.Focus(); // a click anywhere on the field starts typing
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Ink.Paper);

            int s = Ink.Shadow;
            var face = new Rectangle(0, 0, Width - s, Height - s);
            if (focused)
                using (var shadow = new SolidBrush(Ink.Line))
                    g.FillRectangle(shadow, face.X + s, face.Y + s, face.Width, face.Height);

            g.FillRectangle(Brushes.White, face);
            using (var outline = new Pen(Ink.Line, 3))
                g.DrawRectangle(outline, face.X + 1, face.Y + 1, face.Width - 3, face.Height - 3);
        }
    }

    // An image on a small placard: ink outline and hard shadow. The picture is stretched to fill
    // the inside, so give the control the same shape as the picture:
    // (width - Shadow - 6) : (height - Shadow - 6) should match the image.
    internal class InkTile : Control
    {
        private readonly Image picture;

        public InkTile(Image picture)
        {
            this.picture = picture;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = false;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Ink.Paper);

            int s = Ink.Shadow;
            var face = new Rectangle(0, 0, Width - s, Height - s);
            using (var shadow = new SolidBrush(Ink.Line))
                g.FillRectangle(shadow, face.X + s, face.Y + s, face.Width, face.Height);

            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(picture, Rectangle.Inflate(face, -3, -3));

            using (var outline = new Pen(Ink.Line, 3))
                g.DrawRectangle(outline, face.X + 1, face.Y + 1, face.Width - 3, face.Height - 3);
        }
    }

    // The win history: a header, rows of 30 px (7 visible) and its own ink scroll bar.
    // Scroll with the mouse wheel, or click and drag the bar. Each row is { time, bet, win }.
    // Give it Width = 300 and Height = 248 (296 x 244 face plus the shadow).
    internal class PlateList : Control
    {
        private const int RowHeight = 30;
        private const int HeaderHeight = 28;
        private const int VisibleRows = 7;
        private const int BarWidth = 14; // room kept on the right for the scroll bar

        private readonly List<string[]> rows = new List<string[]>();
        private readonly Font rowFont = new Font("Segoe UI Semibold", 11);
        private readonly Font winFont = Ink.Heavy(11);
        private readonly Font headFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        private int offset;      // index of the first visible row
        private bool dragging;   // the scroll bar is being dragged

        public string EmptyText = ""; // shown in the middle when there are no rows

        public PlateList()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = false;
        }

        public void SetRows(List<string[]> newRows)
        {
            rows.Clear();
            rows.AddRange(newRows);
            offset = 0;
            Invalidate();
        }

        private Rectangle Face { get { return new Rectangle(0, 0, Width - Ink.Shadow, Height - Ink.Shadow); } }
        private int MaxOffset { get { return Math.Max(0, rows.Count - VisibleRows); } }

        private Rectangle Track
        {
            get
            {
                Rectangle f = Face;
                return new Rectangle(f.Right - 3 - BarWidth + 4, f.Y + 3 + HeaderHeight + 6, 6, VisibleRows * RowHeight - 12);
            }
        }

        private int ThumbHeight { get { return Math.Max(24, Track.Height * VisibleRows / Math.Max(1, rows.Count)); } }

        protected override void OnMouseEnter(EventArgs e)
        {
            Focus(); // so the mouse wheel scrolls the list
            base.OnMouseEnter(e);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            offset = Math.Max(0, Math.Min(MaxOffset, offset - Math.Sign(e.Delta)));
            Invalidate();
            base.OnMouseWheel(e);
        }

        private void ScrollTo(int y)
        {
            if (MaxOffset == 0) return;
            Rectangle t = Track;
            double fraction = (y - t.Y - ThumbHeight / 2.0) / (t.Height - ThumbHeight);
            offset = Math.Max(0, Math.Min(MaxOffset, (int)Math.Round(fraction * MaxOffset)));
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (MaxOffset > 0 && e.X >= Face.Right - 3 - BarWidth)
            {
                dragging = true;
                ScrollTo(e.Y);
            }
            base.OnMouseDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (dragging) ScrollTo(e.Y);
            base.OnMouseMove(e);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            dragging = false;
            base.OnMouseUp(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Ink.Paper);

            int s = Ink.Shadow;
            Rectangle f = Face;
            using (var shadow = new SolidBrush(Ink.Line))
                g.FillRectangle(shadow, f.X + s, f.Y + s, f.Width, f.Height);
            g.FillRectangle(Brushes.White, f);

            int left = f.X + 3;
            int top = f.Y + 3;
            int rowsTop = top + HeaderHeight;
            int innerWidth = f.Width - 6;

            // columns: time on the left, bet and win lined up on their right edges
            TextFormatFlags mid = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            TextFormatFlags toLeft = mid | TextFormatFlags.Left;
            TextFormatFlags toRight = mid | TextFormatFlags.Right;

            TextRenderer.DrawText(g, "Time", headFont, new Rectangle(left + 12, top, 110, HeaderHeight), Ink.Muted, toLeft);
            TextRenderer.DrawText(g, "Bet", headFont, new Rectangle(left + 107, top, 40, HeaderHeight), Ink.Muted, toRight);
            TextRenderer.DrawText(g, "Win", headFont, new Rectangle(left + 147, top, 117, HeaderHeight), Ink.Muted, toRight);
            using (var line = new Pen(Ink.Line, 2))
                g.DrawLine(line, left, rowsTop - 1, left + innerWidth, rowsTop - 1);

            g.SetClip(new Rectangle(left, rowsTop, innerWidth, VisibleRows * RowHeight));
            if (rows.Count == 0)
            {
                TextRenderer.DrawText(g, EmptyText, rowFont,
                    new Rectangle(left, rowsTop, innerWidth, VisibleRows * RowHeight), Ink.Muted,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            }

            using (var zebra = new SolidBrush(Color.FromArgb(240, 240, 240)))
                for (int i = 0; i < VisibleRows && offset + i < rows.Count; i++)
                {
                    int index = offset + i;
                    int y = rowsTop + i * RowHeight;
                    string[] row = rows[index];

                    if (index % 2 == 1) g.FillRectangle(zebra, left, y, innerWidth, RowHeight);

                    TextRenderer.DrawText(g, row[0], rowFont, new Rectangle(left + 12, y, 110, RowHeight), Ink.Line, toLeft);
                    TextRenderer.DrawText(g, row[1], rowFont, new Rectangle(left + 107, y, 40, RowHeight),
                        row[1] == "Free" ? Ink.Muted : Ink.Line, toRight); // free spins cost nothing
                    TextRenderer.DrawText(g, row[2], winFont, new Rectangle(left + 147, y, 117, RowHeight), Ink.Line, toRight);
                }
            g.ResetClip();

            // scroll bar, only when there is more than one screen of rows
            if (MaxOffset > 0)
            {
                Rectangle t = Track;
                using (var rail = new SolidBrush(Color.FromArgb(200, 200, 200)))
                    g.FillRectangle(rail, t.X + 2, t.Y, 2, t.Height);
                int thumb = ThumbHeight;
                int thumbY = t.Y + (t.Height - thumb) * offset / MaxOffset;
                using (var ink = new SolidBrush(Ink.Line))
                    g.FillRectangle(ink, t.X, thumbY, t.Width, thumb);
            }

            using (var outline = new Pen(Ink.Line, 3))
                g.DrawRectangle(outline, f.X + 1, f.Y + 1, f.Width - 3, f.Height - 3);
        }
    }

    // One symbol of the How to Play page: the picture on the left, three tiers on the right
    // (12+, 10 - 11, 8 - 9) with the tier in grey and the win lined up on the right edge.
    // Give it Width = 188 and Height = 76.
    internal class PayCell : Control
    {
        private static readonly string[] Tiers = { "12+", "10 - 11", "8 - 9" };

        private readonly Image symbol;
        private readonly string[] amounts = { "", "", "" };
        private readonly Font tierFont = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        private readonly Font amountFont = new Font("Segoe UI", 11, FontStyle.Bold);

        public PayCell(Image symbol)
        {
            this.symbol = symbol;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = false;
        }

        // the wins for the 12+, 10 - 11 and 8 - 9 tiers
        public void SetAmounts(string top, string middle, string low)
        {
            amounts[0] = top;
            amounts[1] = middle;
            amounts[2] = low;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Ink.Paper);

            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(symbol, new Rectangle(0, (Height - 52) / 2, 52, 52));

            TextFormatFlags mid = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            int top = (Height - 60) / 2;
            for (int i = 0; i < 3; i++)
            {
                int y = top + i * 20;
                TextRenderer.DrawText(g, Tiers[i], tierFont, new Rectangle(62, y, 56, 20), Ink.Muted,
                    mid | TextFormatFlags.Left);
                TextRenderer.DrawText(g, amounts[i], amountFont, new Rectangle(62, y, Width - 64, 20), Ink.Line,
                    mid | TextFormatFlags.Right);
            }
        }
    }

    // A read-only box with a grey caption on the left and the value in heavy type on the right.
    // Same outline as PlateField without a shadow, so it reads as a display and not as a field.
    // Give it Width = 236 and Height = 44.
    internal class InkReadout : Control
    {
        private string caption = "";
        private string value = "";
        private readonly Font captionFont = new Font("Segoe UI", 10, FontStyle.Bold);
        private readonly Font valueFont = Ink.Heavy(14);

        public InkReadout()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint |
                     ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = false;
        }

        public void Set(string newCaption, string newValue)
        {
            caption = newCaption;
            value = newValue;
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(Color.White);
            using (var outline = new Pen(Ink.Line, 3))
                g.DrawRectangle(outline, 1, 1, Width - 3, Height - 3);

            TextFormatFlags mid = TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPadding;
            TextRenderer.DrawText(g, caption, captionFont, new Rectangle(14, 0, 80, Height), Ink.Muted, mid | TextFormatFlags.Left);
            TextRenderer.DrawText(g, value, valueFont, new Rectangle(90, 0, Width - 104, Height), Ink.Line, mid | TextFormatFlags.Right);
        }
    }
}