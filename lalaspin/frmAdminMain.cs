using System;
using System.Collections.Generic;
using System.Data.SqlClient;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Windows.Forms;

namespace lalaspin
{
    // one user row from dbo.Users
    public class UserRow
    {
        public int Id;
        public string FirstName;
        public string LastName;
        public int Age;
        public string ContactNo;
        public string Username;
        public string Password;
        public decimal Balance;
        public bool IsAdmin;
        public DateTime CreatedAt;
    }

    // ListBox that does not flicker while scrolling
    public class BufferedListBox : ListBox
    {
        public BufferedListBox()
        {
            SetStyle(ControlStyles.OptimizedDoubleBuffer | ControlStyles.AllPaintingInWmPaint, true);
        }
    }

    // Draws small_frame.png around any rectangle. The four corners are kept as they are and the
    // straight edges are tiled (not stretched), so the rivets stay round at any size.
    public static class ArtFrame
    {
        const int Slice = 68;        // thickness of the border inside small_frame.png
        const int Period = 160;      // distance between two rivets on a straight edge
        const int CellStartX = 60;   // a tile with one rivet in the middle, on the top and bottom edge
        const int CellStartY = 100;  // the same for the left and right edge
        static readonly Color Ink = ColorTranslator.FromHtml("#141414");

        public static void Draw(Graphics g, Image img, Rectangle r, int border, Color paper)
        {
            // picture missing: plain paper with an ink outline, so the form still works
            if (img == null || r.Width <= border * 2 || r.Height <= border * 2)
            {
                using (var b = new SolidBrush(paper)) g.FillRectangle(b, r);
                using (var p = new Pen(Ink, 3f)) g.DrawRectangle(p, r.X + 1, r.Y + 1, r.Width - 3, r.Height - 3);
                return;
            }

            GraphicsState saved = g.Save();
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            // paper behind the frame, the frame covers its edge
            Rectangle hole = Rectangle.Inflate(r, -border / 2, -border / 2);
            using (var b = new SolidBrush(paper)) g.FillRectangle(b, hole);

            int w = img.Width;
            int h = img.Height;
            float tile = Period * border / (float)Slice;

            using (var ia = new ImageAttributes())
            {
                ia.SetWrapMode(WrapMode.TileFlipXY);

                TileAcross(g, img, ia, new Rectangle(r.X + border, r.Y, r.Width - border * 2, border), 0, tile);
                TileAcross(g, img, ia, new Rectangle(r.X + border, r.Bottom - border, r.Width - border * 2, border), h - Slice, tile);
                TileDown(g, img, ia, new Rectangle(r.X, r.Y + border, border, r.Height - border * 2), 0, tile);
                TileDown(g, img, ia, new Rectangle(r.Right - border, r.Y + border, border, r.Height - border * 2), w - Slice, tile);

                // corners last, they cover the ends of the edges
                g.DrawImage(img, new Rectangle(r.X, r.Y, border, border), 0, 0, Slice, Slice, GraphicsUnit.Pixel, ia);
                g.DrawImage(img, new Rectangle(r.Right - border, r.Y, border, border), w - Slice, 0, Slice, Slice, GraphicsUnit.Pixel, ia);
                g.DrawImage(img, new Rectangle(r.X, r.Bottom - border, border, border), 0, h - Slice, Slice, Slice, GraphicsUnit.Pixel, ia);
                g.DrawImage(img, new Rectangle(r.Right - border, r.Bottom - border, border, border), w - Slice, h - Slice, Slice, Slice, GraphicsUnit.Pixel, ia);
            }

            g.Restore(saved);
        }

        private static void TileAcross(Graphics g, Image img, ImageAttributes ia, Rectangle dest, int srcY, float tile)
        {
            GraphicsState st = g.Save();
            g.SetClip(dest, CombineMode.Intersect);

            int n = (int)Math.Floor(dest.Width / tile);
            float start = dest.X + (dest.Width - n * tile) / 2f; // centered, so both ends look the same
            for (int i = -1; i <= n; i++)
            {
                int x1 = (int)Math.Round(start + i * tile);
                int x2 = (int)Math.Round(start + (i + 1) * tile);
                g.DrawImage(img, new Rectangle(x1, dest.Y, x2 - x1, dest.Height),
                            (float)CellStartX, (float)srcY, (float)Period, (float)Slice, GraphicsUnit.Pixel, ia);
            }
            g.Restore(st);
        }

        private static void TileDown(Graphics g, Image img, ImageAttributes ia, Rectangle dest, int srcX, float tile)
        {
            GraphicsState st = g.Save();
            g.SetClip(dest, CombineMode.Intersect);

            int n = (int)Math.Floor(dest.Height / tile);
            float start = dest.Y + (dest.Height - n * tile) / 2f;
            for (int i = -1; i <= n; i++)
            {
                int y1 = (int)Math.Round(start + i * tile);
                int y2 = (int)Math.Round(start + (i + 1) * tile);
                g.DrawImage(img, new Rectangle(dest.X, y1, dest.Width, y2 - y1),
                            (float)srcX, (float)CellStartY, (float)Slice, (float)Period, GraphicsUnit.Pixel, ia);
            }
            g.Restore(st);
        }
    }

    // a button made from the same riveted frame: paper at rest, ink when the mouse is over it
    public class FrameButton : Control
    {
        public Image Frame;
        public int Border = 12;
        bool hot;
        bool down;

        public FrameButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.SupportsTransparentBackColor | ControlStyles.Selectable |
                     ControlStyles.StandardClick | ControlStyles.ResizeRedraw, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            TabStop = true;
            Font = new Font("Georgia", 13f, FontStyle.Bold);
        }

        protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = false; down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
        protected override void OnLostFocus(EventArgs e) { Invalidate(); base.OnLostFocus(e); }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Space) OnClick(EventArgs.Empty);
            base.OnKeyDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;

            Color paper = ColorTranslator.FromHtml("#ECECEA");
            Color text = ColorTranslator.FromHtml("#141414");
            if (down) { paper = ColorTranslator.FromHtml("#3A3A3A"); text = Color.White; }
            else if (hot) { paper = ColorTranslator.FromHtml("#141414"); text = Color.White; }

            ArtFrame.Draw(g, Frame, ClientRectangle, Border, paper);

            TextRenderer.DrawText(g, Text, Font, ClientRectangle, text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);

            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -Border - 2, -Border - 2));
        }
    }

    public partial class frmAdminMain : Form
    {
        // colors: grayscale like the artwork, ink black is the only strong color
        static readonly Color Ink = ColorTranslator.FromHtml("#141414");
        static readonly Color Paper = ColorTranslator.FromHtml("#ECECEA");
        static readonly Color CardColor = ColorTranslator.FromHtml("#FBFBFA");
        static readonly Color ShadowColor = ColorTranslator.FromHtml("#B9B9B5");
        static readonly Color TextSecondary = ColorTranslator.FromHtml("#3F3F3F");
        static readonly Color TextMuted = ColorTranslator.FromHtml("#6F6F6F");
        static readonly Color FallbackSky = ColorTranslator.FromHtml("#CFCFCB");

        // fonts: Georgia for words, Courier New for numbers
        static readonly Font FontTitle = new Font("Georgia", 22f, FontStyle.Bold);
        static readonly Font FontCount = new Font("Georgia", 11f);
        static readonly Font FontName = new Font("Georgia", 14f, FontStyle.Bold);
        static readonly Font FontTag = new Font("Georgia", 8.5f, FontStyle.Bold);
        static readonly Font FontLabel = new Font("Georgia", 8.5f);
        static readonly Font FontValue = new Font("Georgia", 10.5f);
        static readonly Font FontMono = new Font("Courier New", 10.5f, FontStyle.Bold);

        const int FrameBorder = 28;
        const int HeaderHeight = 80;
        const int ItemHeight = 116;
        const int PageMargin = 32;

        // the pictures, loaded once
        static Image bgImage;
        static Image frameImage;
        static Image wheelImage;
        static bool assetsLoaded;

        Bitmap bgCache;
        Rectangle frameRect;
        string countText = "";
        BufferedListBox lstUsers;
        FrameButton btnBack;

        public frmAdminMain()
        {
            InitializeComponent();
            LoadAssets();
            BuildUi();

            Text = "Slot Game";
            this.WindowState = FormWindowState.Maximized;
            this.FormBorderStyle = FormBorderStyle.None;

            LayoutUi();
            LoadUsers();
        }

        // Looks for the pictures in an IMAGES folder next to the program.
        // If you keep them in Properties.Resources instead, return that image here.
        private static Image LoadAsset(string fileName)
        {
            string[] folders =
            {
                Path.Combine(Application.StartupPath, "IMAGES"),
                Application.StartupPath,
                Path.GetFullPath(Path.Combine(Application.StartupPath, @"..\..\IMAGES")),
                Path.GetFullPath(Path.Combine(Application.StartupPath, @"..\..\..\IMAGES"))
            };

            foreach (string folder in folders)
            {
                string path = Path.Combine(folder, fileName);
                if (!File.Exists(path)) continue;
                try
                {
                    using (var fs = new FileStream(path, FileMode.Open, FileAccess.Read))
                    using (var tmp = Image.FromStream(fs))
                        return new Bitmap(tmp); // a copy, so the file is not locked
                }
                catch { }
            }
            return null;
        }

        private static void LoadAssets()
        {
            if (assetsLoaded) return;
            bgImage = LoadAsset("background.png");
            frameImage = LoadAsset("small_frame.png");
            wheelImage = LoadAsset("ship_wheel_symbol.png");
            assetsLoaded = true;
        }

        private void BuildUi()
        {
            DoubleBuffered = true;
            ResizeRedraw = true;
            BackColor = FallbackSky;

            lstUsers = new BufferedListBox
            {
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = ItemHeight,
                IntegralHeight = false,
                BorderStyle = BorderStyle.None,
                BackColor = Paper,
                SelectionMode = SelectionMode.None
            };
            lstUsers.DrawItem += lstUsers_DrawItem;

            btnBack = new FrameButton
            {
                Text = "Back",
                Size = new Size(140, 56),
                Frame = frameImage,
                Border = 12
            };
            btnBack.Click += btnBack_Click;

            Controls.Add(lstUsers);
            Controls.Add(btnBack);

            BuildMenu(); // the right-click menu, in frmAdminMain.Menu.cs
            BuildSearch(); // the search box and filter button, in frmAdminMain.Search.cs

            Resize += (s, e) => LayoutUi();
            FormClosed += (s, e) =>
            {
                if (bgCache != null) { bgCache.Dispose(); bgCache = null; }
            };
        }

        // keeps everything centered, also when the window size changes
        private void LayoutUi()
        {
            if (ClientSize.Width <= 0 || ClientSize.Height <= 0) return;

            int backTop = ClientSize.Height - PageMargin - btnBack.Height;
            int frameWidth = Math.Min(960, ClientSize.Width - PageMargin * 2);
            int frameLeft = (ClientSize.Width - frameWidth) / 2;
            int frameHeight = Math.Max(backTop - 16 - PageMargin, 320);
            frameRect = new Rectangle(frameLeft, PageMargin, frameWidth, frameHeight);

            int inset = FrameBorder + 16;
            int listTop = frameRect.Y + FrameBorder + HeaderHeight;
            int listBottom = frameRect.Bottom - FrameBorder - 16;
            lstUsers.SetBounds(frameRect.X + inset, listTop, frameRect.Width - inset * 2,
                               Math.Max(listBottom - listTop, ItemHeight));

            btnBack.Location = new Point(frameRect.Right - btnBack.Width, backTop);

            LayoutSearch();
            RebuildBackground();
            Invalidate();
        }

        // the harbor picture, scaled to cover the window and kept at the bottom edge
        private void RebuildBackground()
        {
            if (bgCache != null) { bgCache.Dispose(); bgCache = null; }
            if (ClientSize.Width <= 0 || ClientSize.Height <= 0 || bgImage == null) return;

            bgCache = new Bitmap(ClientSize.Width, ClientSize.Height);
            using (var g = Graphics.FromImage(bgCache))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                float scale = Math.Max(ClientSize.Width / (float)bgImage.Width,
                                       ClientSize.Height / (float)bgImage.Height);
                float w = bgImage.Width * scale;
                float h = bgImage.Height * scale;
                g.DrawImage(bgImage, (ClientSize.Width - w) / 2f, ClientSize.Height - h, w, h);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;

            if (bgCache != null) g.DrawImageUnscaled(bgCache, 0, 0);
            else g.Clear(FallbackSky);

            if (frameRect.IsEmpty) return;

            ArtFrame.Draw(g, frameImage, frameRect, FrameBorder, Paper);

            // header: ship wheel, title, user count, one ink line underneath
            int left = frameRect.X + FrameBorder + 16;
            int right = frameRect.Right - FrameBorder - 16;
            int top = frameRect.Y + FrameBorder;

            if (wheelImage != null)
            {
                GraphicsState st = g.Save();
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(wheelImage, new Rectangle(left, top + 12, 44, 44));
                g.Restore(st);
            }

            const TextFormatFlags flags = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
                                          TextFormatFlags.SingleLine | TextFormatFlags.VerticalCenter;

            TextRenderer.DrawText(g, "Players", FontTitle,
                new Rectangle(left + 56, top + 8, 400, 52), Ink, flags | TextFormatFlags.Left);
            TextRenderer.DrawText(g, countText, FontCount,
                new Rectangle(right - 200, top + 8, 200, 52), TextMuted, flags | TextFormatFlags.Right);

            using (var pen = new Pen(Ink, 2f))
                g.DrawLine(pen, left, top + 68, right, top + 68);
        }

        private void LoadUsers()
        {
            const string sql = @"SELECT Id, FirstName, LastName, Age, ContactNo, Username, [Password], Balance, IsAdmin, CreatedAt
                                 FROM dbo.Users
                                 ORDER BY Id";
            try
            {
                var rows = new List<UserRow>();
                using (var conn = new SqlConnection(Session.ConnectionString))
                using (var cmd = new SqlCommand(sql, conn))
                {
                    conn.Open();
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            rows.Add(new UserRow
                            {
                                Id = reader.GetInt32(0),
                                FirstName = Convert.ToString(reader[1]),
                                LastName = Convert.ToString(reader[2]),
                                Age = reader.GetInt32(3),
                                ContactNo = Convert.ToString(reader[4]),
                                Username = Convert.ToString(reader[5]),
                                Password = Convert.ToString(reader[6]),
                                Balance = reader.GetDecimal(7),
                                IsAdmin = reader.GetBoolean(8),
                                CreatedAt = reader.GetDateTime(9)
                            });
                        }
                    }
                }

                SetUsers(rows); // fills the list and applies the search and filter, in frmAdminMain.Search.cs
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load users: " + ex.Message);
            }
        }

        // draws one user as a card: ink outline, flat shadow, no soft effects
        private void lstUsers_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;

            var u = (UserRow)lstUsers.Items[e.Index];
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (var paperBrush = new SolidBrush(Paper))
                g.FillRectangle(paperBrush, e.Bounds);

            Rectangle b = e.Bounds;
            var card = new Rectangle(b.X + 2, b.Y + 6, b.Width - 14, b.Height - 14);
            var shadow = new Rectangle(card.X + 3, card.Y + 3, card.Width, card.Height);

            // the clicked card gets a thicker outline and a solid ink shadow
            bool selected = (u.Id == selectedUserId);

            using (var sp = RoundedRect(Rectangle.Inflate(shadow, -1, -1), 10))
            using (var sb = new SolidBrush(selected ? Ink : ShadowColor))
                g.FillPath(sb, sp);

            using (var cp = RoundedRect(Rectangle.Inflate(card, -1, -1), 10))
            using (var fb = new SolidBrush(CardColor))
            using (var pen = new Pen(Ink, selected ? 5f : 3f))
            {
                g.FillPath(fb, cp);
                g.DrawPath(pen, cp);
            }

            const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.NoPadding |
                                          TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis |
                                          TextFormatFlags.SingleLine;
            int pad = 16;
            int inner = card.Width - pad * 2;

            // name, with a small ink tag when it is the admin
            string fullName = (u.FirstName + " " + u.LastName).Trim();
            Size nameSize = TextRenderer.MeasureText(g, fullName, FontName, new Size(int.MaxValue, 0),
                                                     TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
            TextRenderer.DrawText(g, fullName, FontName,
                new Rectangle(card.X + pad, card.Y + 10, Math.Max(inner - 180, 40), 28), Ink, flags);

            if (u.IsAdmin)
            {
                var tag = new Rectangle(card.X + pad + nameSize.Width + 10, card.Y + 14, 52, 20);
                using (var tp = RoundedRect(tag, 10))
                using (var tb = new SolidBrush(Ink))
                    g.FillPath(tb, tp);
                TextRenderer.DrawText(g, "Admin", FontTag, tag, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }

            TextRenderer.DrawText(g, "Id " + u.Id, FontMono,
                new Rectangle(card.Right - pad - 120, card.Y + 14, 120, 24), TextMuted,
                flags | TextFormatFlags.Right);

            // fields in one row, label above value
            string[] labels = { "Username", "Password", "Age", "Contact", "Balance", "Created" };
            string[] values = { u.Username, u.Password, u.Age.ToString(), u.ContactNo, u.Balance.ToString("N2"),
                                u.CreatedAt.ToString("dd MMM yyyy") };
            Font[] fonts = { FontValue, FontMono, FontMono, FontMono, FontMono, FontMono };
            Color[] colors = { Ink, TextSecondary, Ink, Ink, Ink, Ink };
            float[] weights = { 1.3f, 1.3f, 0.5f, 1.3f, 1.0f, 1.2f };

            float total = 0f;
            foreach (float wt in weights) total += wt;

            float x = card.X + pad;
            for (int i = 0; i < labels.Length; i++)
            {
                int colWidth = (int)(inner * weights[i] / total);
                TextRenderer.DrawText(g, labels[i], FontLabel,
                    new Rectangle((int)x, card.Y + 50, colWidth - 8, 16), TextMuted, flags);
                TextRenderer.DrawText(g, values[i], fonts[i],
                    new Rectangle((int)x, card.Y + 68, colWidth - 8, 22), colors[i], flags);
                x += colWidth;
            }
        }

        private static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            int d = radius * 2;
            var path = new GraphicsPath();
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d - 1, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d - 1, r.Bottom - d - 1, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d - 1, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private void btnBack_Click(object sender, EventArgs e)
        {
            using (var dlg = new ConfirmDialog("Do you want to go back?", frameImage, "Go back", "Stay"))
            {
                if (dlg.ShowDialog(this) != DialogResult.Yes) return;
            }

            new frmStart().Show();
            this.Close();
        }
    }
}