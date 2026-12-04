using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace lalaspin
{
    public static class ArtShapes
    {
        public static GraphicsPath RoundedRect(Rectangle r, int radius)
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
    }

    // totals over one player's whole win history
    public class HistoryStats
    {
        public int Wins;            // winning normal spins + bonuses
        public int Losses;          // normal spins (and bought bonuses) that paid nothing
        public decimal TotalWon;
        public decimal Biggest;
        public decimal PaidBets;    // total spent: all bets paid, including the cost of a bought bonus
        public decimal NetLoss { get { return PaidBets - TotalWon; } }   // negative = the player is ahead
    }

    // ───────────── right-click menu: an ink-outlined panel, every row spans its full width ─────────────
    public class ArtPopupMenu : Form
    {
        private class Entry
        {
            public string Text;
            public Action Action;
            public bool Enabled;
            public bool Separator;
        }

        const int Border = 4;          // ink outline, the rows start right after it
        const int RowHeight = 36;
        const int SeparatorHeight = 8;
        const int TextInset = 12;
        const int MinWidth = 220;

        static readonly Color Ink = ColorTranslator.FromHtml("#141414");
        static readonly Color Paper = ColorTranslator.FromHtml("#ECECEA");
        static readonly Color DisabledText = ColorTranslator.FromHtml("#8C8C8C");
        static readonly Font FontItem = new Font("Georgia", 10.5f);

        readonly List<Entry> entries = new List<Entry>();
        int hover = -1;
        bool closing;
        Action chosen;
        Form ownerForm;

        public ArtPopupMenu()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            BackColor = Paper;

            FormClosing += (s, e) => closing = true;
            Deactivate += (s, e) => { if (!closing) Close(); };   // a click anywhere else closes it
            FormClosed += (s, e) =>
            {
                // run the chosen action after the menu is gone, so its dialog opens cleanly
                if (chosen != null && ownerForm != null && !ownerForm.IsDisposed)
                    ownerForm.BeginInvoke(chosen);
            };
        }

        public void AddItem(string text, Action action, bool enabled = true)
        {
            entries.Add(new Entry { Text = text, Action = action, Enabled = enabled });
        }

        public void AddSeparator()
        {
            entries.Add(new Entry { Separator = true });
        }

        // opens the menu with its top left corner at a screen point, kept inside the screen
        public void ShowAt(Form owner, Point screenPoint)
        {
            int textWidth = 0;
            int height = Border * 2;
            foreach (Entry en in entries)
            {
                if (en.Separator) { height += SeparatorHeight; continue; }
                height += RowHeight;
                int w = TextRenderer.MeasureText(en.Text, FontItem, new Size(int.MaxValue, 0),
                            TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
                if (w > textWidth) textWidth = w;
            }

            int width = Math.Max(MinWidth, Border * 2 + TextInset * 2 + textWidth);
            ClientSize = new Size(width, height);

            Rectangle area = Screen.FromPoint(screenPoint).WorkingArea;
            int x = screenPoint.X;
            int y = screenPoint.Y;
            if (x + Width > area.Right) x = area.Right - Width;
            if (y + Height > area.Bottom) y = Math.Max(area.Top, screenPoint.Y - Height);
            Location = new Point(x, y);

            ownerForm = owner;
            Show(owner);
            Activate();
        }

        // which row is at this height, or -1 for the border, a separator or empty space
        private int IndexAt(int y)
        {
            int top = Border;
            for (int i = 0; i < entries.Count; i++)
            {
                int h = entries[i].Separator ? SeparatorHeight : RowHeight;
                if (y >= top && y < top + h) return entries[i].Separator ? -1 : i;
                top += h;
            }
            return -1;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.Clear(Paper);

            int y = Border;
            for (int i = 0; i < entries.Count; i++)
            {
                Entry en = entries[i];

                if (en.Separator)
                {
                    using (var pen = new Pen(Ink, 1f))
                        g.DrawLine(pen, Border + 8, y + SeparatorHeight / 2, Width - Border - 8, y + SeparatorHeight / 2);
                    y += SeparatorHeight;
                    continue;
                }

                bool hot = (i == hover) && en.Enabled;
                if (hot)
                {
                    // the highlight spans the whole panel, edge to edge inside the outline
                    using (var b = new SolidBrush(Ink))
                        g.FillRectangle(b, Border, y, Width - Border * 2, RowHeight);
                }

                Color text = !en.Enabled ? DisabledText : (hot ? Color.White : Ink);
                TextRenderer.DrawText(g, en.Text, FontItem,
                    new Rectangle(Border + TextInset, y, Width - Border * 2 - TextInset * 2, RowHeight), text,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding |
                    TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis);

                y += RowHeight;
            }

            using (var pen = new Pen(Ink, Border))
                g.DrawRectangle(pen, Border / 2, Border / 2, Width - Border, Height - Border);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int index = IndexAt(e.Y);
            if (index != hover) { hover = index; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (hover != -1) { hover = -1; Invalidate(); }
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            Choose(IndexAt(e.Y));
        }

        // keyboard: Up and Down move, Enter chooses, Esc closes
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.Escape) { Close(); return true; }
            if (keyData == Keys.Down) { MoveHover(1); return true; }
            if (keyData == Keys.Up) { MoveHover(-1); return true; }
            if (keyData == Keys.Enter) { Choose(hover); return true; }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void MoveHover(int direction)
        {
            int count = entries.Count;
            int i = hover;
            for (int n = 0; n < count; n++)
            {
                i = ((i + direction) % count + count) % count;
                if (!entries[i].Separator && entries[i].Enabled)
                {
                    hover = i;
                    Invalidate();
                    return;
                }
            }
        }

        private void Choose(int index)
        {
            if (index < 0 || index >= entries.Count) return;
            Entry en = entries[index];
            if (en.Separator || !en.Enabled) return;

            chosen = en.Action;
            Close();
        }
    }

    // ───────────── database work for the admin screen ─────────────
    public static class AdminData
    {
        private static SqlParameter Money(string name, decimal value)
        {
            var p = new SqlParameter(name, SqlDbType.Decimal);
            p.Precision = 18;
            p.Scale = 2;
            p.Value = value;
            return p;
        }

        // all wins of one player, newest first. Returns null if it could not be loaded.
        public static List<WinRecord> GetWins(int userId)
        {
            const string sql = @"SELECT WonAt, Bet, WinAmount, IsFreeSpin, IsBonus
                                 FROM dbo.WinHistory
                                 WHERE UserId = @id
                                 ORDER BY Id DESC";
            try
            {
                var list = new List<WinRecord>();
                using (var conn = new SqlConnection(Session.ConnectionString))
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", userId);
                    conn.Open();
                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            list.Add(new WinRecord
                            {
                                WonAt = reader.GetDateTime(0),
                                Bet = reader.GetDecimal(1),
                                Win = reader.GetDecimal(2),
                                FreeSpin = reader.GetBoolean(3),
                                Bonus = reader.GetBoolean(4)
                            });
                        }
                    }
                }
                return list;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not load history: " + ex.Message);
                return null;
            }
        }

        // totals over the player's whole history. Returns null if it could not be loaded.
        public static HistoryStats GetStats(int userId)
        {
            // free spin rows are left out: their wins are already inside the bonus row, multiplier included
            const string sql = @"SELECT
                                    ISNULL(SUM(CASE WHEN IsFreeSpin = 0 AND WinAmount > 0 THEN 1 ELSE 0 END), 0),
                                    ISNULL(SUM(CASE WHEN IsFreeSpin = 0 THEN WinAmount ELSE 0 END), 0),
                                    ISNULL(MAX(CASE WHEN IsFreeSpin = 0 THEN WinAmount END), 0),
                                    ISNULL(SUM(CASE WHEN IsFreeSpin = 0 THEN Bet ELSE 0 END), 0),
                                    ISNULL(SUM(CASE WHEN IsFreeSpin = 0 AND WinAmount = 0 THEN 1 ELSE 0 END), 0)
                                 FROM dbo.WinHistory
                                 WHERE UserId = @id";
            try
            {
                using (var conn = new SqlConnection(Session.ConnectionString))
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", userId);
                    conn.Open();
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (!reader.Read()) return null;
                        return new HistoryStats
                        {
                            Wins = reader.GetInt32(0),
                            TotalWon = reader.GetDecimal(1),
                            Biggest = reader.GetDecimal(2),
                            PaidBets = reader.GetDecimal(3),
                            Losses = reader.GetInt32(4)
                        };
                    }
                }
            }
            catch
            {
                return null;   // GetWins already shows an error if the database is down
            }
        }

        // adds (positive) or removes (negative) money. The balance can never go below 0.
        public static bool AdjustBalance(int userId, decimal delta)
        {
            const string sql = @"UPDATE dbo.Users
                                 SET Balance = Balance + @delta
                                 OUTPUT INSERTED.Balance
                                 WHERE Id = @id AND Balance + @delta >= 0";
            try
            {
                using (var conn = new SqlConnection(Session.ConnectionString))
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.Add(Money("@delta", delta));
                    cmd.Parameters.AddWithValue("@id", userId);
                    conn.Open();

                    if (cmd.ExecuteScalar() == null)
                    {
                        MessageBox.Show("Could not change the balance. The player may not have enough money.");
                        return false;
                    }
                }
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not change the balance: " + ex.Message);
                return false;
            }
        }

        public static bool UpdateDetails(int userId, string first, string last, int age, string contact)
        {
            const string sql = @"UPDATE dbo.Users
                                 SET FirstName = @first, LastName = @last, Age = @age, ContactNo = @contact
                                 WHERE Id = @id";
            try
            {
                using (var conn = new SqlConnection(Session.ConnectionString))
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@first", first);
                    cmd.Parameters.AddWithValue("@last", last);
                    cmd.Parameters.AddWithValue("@age", age);
                    cmd.Parameters.AddWithValue("@contact", contact);
                    cmd.Parameters.AddWithValue("@id", userId);
                    conn.Open();
                    cmd.ExecuteNonQuery();
                }
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save the details: " + ex.Message);
                return false;
            }
        }

        public static bool ResetPassword(int userId, string newPassword)
        {
            const string sql = "UPDATE dbo.Users SET [Password] = @pass WHERE Id = @id";
            try
            {
                using (var conn = new SqlConnection(Session.ConnectionString))
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@pass", newPassword);
                    cmd.Parameters.AddWithValue("@id", userId);
                    conn.Open();
                    cmd.ExecuteNonQuery();
                }
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not reset the password: " + ex.Message);
                return false;
            }
        }

        // deletes the player and their win history together. An admin account is never deleted.
        public static bool DeleteUser(int userId)
        {
            try
            {
                using (var conn = new SqlConnection(Session.ConnectionString))
                {
                    conn.Open();
                    using (SqlTransaction tx = conn.BeginTransaction())
                    {
                        using (var c1 = new SqlCommand("DELETE FROM dbo.WinHistory WHERE UserId = @id", conn, tx))
                        {
                            c1.Parameters.AddWithValue("@id", userId);
                            c1.ExecuteNonQuery();
                        }

                        int rows;
                        using (var c2 = new SqlCommand("DELETE FROM dbo.Users WHERE Id = @id AND IsAdmin = 0", conn, tx))
                        {
                            c2.Parameters.AddWithValue("@id", userId);
                            rows = c2.ExecuteNonQuery();
                        }

                        if (rows == 0)
                        {
                            tx.Rollback();
                            MessageBox.Show("That player could not be deleted.");
                            return false;
                        }

                        tx.Commit();
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not delete the player: " + ex.Message);
                return false;
            }
        }
    }

    // ───────────── text box: rounded ink outline, thicker when it has focus ─────────────
    public class InkTextBox : Panel
    {
        static readonly Color Ink = ColorTranslator.FromHtml("#141414");
        static readonly Color Paper = ColorTranslator.FromHtml("#ECECEA");
        static readonly Color Card = ColorTranslator.FromHtml("#FBFBFA");

        public readonly TextBox Box;
        bool focused;
        Label hintLabel;

        public InkTextBox(int width, int maxLength)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer |
                     ControlStyles.AllPaintingInWmPaint | ControlStyles.ResizeRedraw, true);
            BackColor = Paper;

            Box = new TextBox
            {
                BorderStyle = BorderStyle.None,
                BackColor = Card,
                ForeColor = Ink,
                Font = new Font("Courier New", 10.5f, FontStyle.Bold)
            };
            if (maxLength > 0) Box.MaxLength = maxLength;
            Box.Enter += (s, e) => { focused = true; Invalidate(); };
            Box.Leave += (s, e) => { focused = false; Invalidate(); };
            Controls.Add(Box);

            Size = new Size(width, 40);
            LayoutBox();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (Box != null) LayoutBox();
        }

        private void LayoutBox()
        {
            Box.Width = Width - 24;
            Box.Location = new Point(12, (Height - Box.Height) / 2);
            if (hintLabel != null) hintLabel.Bounds = Box.Bounds;
        }

        // grey text shown while the box is empty
        public string Hint
        {
            get { return hintLabel == null ? "" : hintLabel.Text; }
            set
            {
                if (hintLabel == null)
                {
                    hintLabel = new Label
                    {
                        AutoSize = false,
                        BackColor = Card,
                        ForeColor = ColorTranslator.FromHtml("#6F6F6F"),
                        Font = new Font("Georgia", 10.5f),
                        TextAlign = ContentAlignment.MiddleLeft,
                        UseMnemonic = false,
                        Cursor = Cursors.IBeam
                    };
                    hintLabel.Click += (s, e) => Box.Focus();
                    Controls.Add(hintLabel);
                    hintLabel.BringToFront();
                    Box.TextChanged += (s, e) => hintLabel.Visible = Box.Text.Length == 0;
                }
                hintLabel.Text = value;
                hintLabel.Visible = Box.Text.Length == 0;
                LayoutBox();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            Box.Focus();
            base.OnMouseDown(e);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(BackColor);

            int pw = focused ? 4 : 2;
            var r = new Rectangle(pw / 2, pw / 2, Width - pw, Height - pw);
            using (var path = ArtShapes.RoundedRect(r, 8))
            using (var fill = new SolidBrush(Card))
            using (var pen = new Pen(Ink, pw))
            {
                g.FillPath(fill, path);
                g.DrawPath(pen, path);
            }
        }
    }

    // ───────────── base for the riveted dialogs, everything on the 4px grid ─────────────
    public abstract class ArtDialog : Form
    {
        protected static readonly Color Ink = ColorTranslator.FromHtml("#141414");
        protected static readonly Color Paper = ColorTranslator.FromHtml("#ECECEA");
        protected static readonly Color CardColor = ColorTranslator.FromHtml("#FBFBFA");
        protected static readonly Color Muted = ColorTranslator.FromHtml("#6F6F6F");
        protected static readonly Color Secondary = ColorTranslator.FromHtml("#3F3F3F");

        // type scale: 9 labels, 10.5 body, 15 figures and messages, 18 headings
        protected static readonly Font FontHeading = new Font("Georgia", 18f, FontStyle.Bold);
        protected static readonly Font FontMessage = new Font("Georgia", 15f);
        protected static readonly Font FontBody = new Font("Georgia", 10.5f);
        protected static readonly Font FontLabel = new Font("Georgia", 9f);
        protected static readonly Font FontFigure = new Font("Courier New", 15f, FontStyle.Bold);

        protected const int FrameInset = 16;   // dialog edge to frame
        protected const int FrameBorder = 20;  // thickness of the frame
        protected const int ContentLeft = 56;  // dialog edge to content
        protected const int ContentTop = 128;
        protected int ContentWidth { get { return ClientSize.Width - ContentLeft * 2; } }

        protected readonly Image FrameImage;
        protected readonly string Heading;
        protected readonly string Subtitle;

        // heading and subtitle can be null for a plain message box
        protected ArtDialog(Image frame, Size size, string heading, string subtitle)
        {
            FrameImage = frame;
            Heading = heading;
            Subtitle = subtitle;

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterParent;
            ShowInTaskbar = false;
            DoubleBuffered = true;
            KeyPreview = true;
            BackColor = ColorTranslator.FromHtml("#CFCFCB");
            ClientSize = size;

            KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape)
                {
                    DialogResult = DialogResult.Cancel;
                }
                else if (e.KeyCode == Keys.Enter && !(ActiveControl is FrameButton))
                {
                    e.SuppressKeyPress = true;
                    Submit();
                }
            };
        }

        // Enter inside a text box calls this
        protected virtual void Submit() { }

        protected Label MakeLabel(string text, int x, int y, int w, int h, Font font, Color color)
        {
            return new Label
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                Font = font,
                ForeColor = color,
                BackColor = Paper,
                AutoSize = false,
                AutoEllipsis = true,
                UseMnemonic = false,
                TextAlign = ContentAlignment.MiddleLeft
            };
        }

        protected FrameButton MakeButton(string text)
        {
            return new FrameButton { Text = text, Size = new Size(112, 48), Frame = FrameImage, Border = 12 };
        }

        // buttons sit at the bottom right, listed left to right, 12 apart
        protected void PlaceButtons(params FrameButton[] buttons)
        {
            int y = ClientSize.Height - 104;
            int x = ClientSize.Width - ContentLeft;
            for (int i = buttons.Length - 1; i >= 0; i--)
            {
                x -= buttons[i].Width;
                buttons[i].Location = new Point(x, y);
                Controls.Add(buttons[i]);
                x -= 12;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;

            using (var pen = new Pen(Ink, 3f))
                g.DrawRectangle(pen, 1, 1, ClientSize.Width - 3, ClientSize.Height - 3);

            ArtFrame.Draw(g, FrameImage,
                new Rectangle(FrameInset, FrameInset, ClientSize.Width - FrameInset * 2, ClientSize.Height - FrameInset * 2),
                FrameBorder, Paper);

            if (Heading == null) return;

            const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                                          TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
                                          TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;

            TextRenderer.DrawText(g, Heading, FontHeading, new Rectangle(ContentLeft, 48, ContentWidth, 32), Ink, flags);
            if (!string.IsNullOrEmpty(Subtitle))
                TextRenderer.DrawText(g, Subtitle, FontBody, new Rectangle(ContentLeft, 80, ContentWidth, 24), Muted, flags);

            using (var pen = new Pen(Ink, 2f))
                g.DrawLine(pen, ContentLeft, 112, ContentLeft + ContentWidth, 112);
        }
    }

    // ───────────── a question with two buttons (Back, Delete) ─────────────
    public class ConfirmDialog : ArtDialog
    {
        readonly string message;

        // the Yes button gives DialogResult.Yes, the other one DialogResult.No (Esc counts as No)
        public ConfirmDialog(string message, Image frame, string yesText = "Yes", string noText = "No")
            : base(frame, new Size(480, 252), null, null)
        {
            this.message = message;

            FrameButton btnNo = MakeButton(noText);
            FrameButton btnYes = MakeButton(yesText);
            btnNo.Click += (s, e) => DialogResult = DialogResult.No;
            btnYes.Click += (s, e) => DialogResult = DialogResult.Yes;
            PlaceButtons(btnNo, btnYes);

            // start on the safe choice, so a stray Enter or Space does nothing harmful
            Shown += (s, e) => btnNo.Focus();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            TextRenderer.DrawText(e.Graphics, message, FontMessage,
                new Rectangle(ContentLeft, 52, ContentWidth, 80), Ink,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                TextFormatFlags.WordBreak | TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix);
        }
    }

    // ───────────── generic "fill in some fields" dialog (edit details, reset password) ─────────────
    public class FormField
    {
        public string Label;
        public string Value;
        public int MaxLength;

        public FormField(string label, string value, int maxLength)
        {
            Label = label;
            Value = value;
            MaxLength = maxLength;
        }
    }

    public class FormDialog : ArtDialog
    {
        readonly InkTextBox[] boxes;
        readonly Func<string[], string> validate;
        readonly Label lblError;

        public string[] Values { get; private set; }

        // validate returns an error text, or null when everything is fine
        public FormDialog(Image frame, string heading, string subtitle, FormField[] fields,
                          Func<string[], string> validate)
            : base(frame, new Size(520, 264 + fields.Length * 80), heading, subtitle)
        {
            this.validate = validate;
            boxes = new InkTextBox[fields.Length];

            for (int i = 0; i < fields.Length; i++)
            {
                int y = ContentTop + i * 80;
                Controls.Add(MakeLabel(fields[i].Label, ContentLeft, y, ContentWidth, 20, FontLabel, Muted));

                var box = new InkTextBox(ContentWidth, fields[i].MaxLength);
                box.Location = new Point(ContentLeft, y + 24);
                box.Box.Text = fields[i].Value ?? "";
                boxes[i] = box;
                Controls.Add(box);
            }

            int errorY = ContentTop + fields.Length * 80 - 8;
            lblError = MakeLabel("", ContentLeft, errorY, ContentWidth, 24, FontBody, Ink);
            Controls.Add(lblError);

            FrameButton btnCancel = MakeButton("Cancel");
            FrameButton btnSave = MakeButton("Save");
            btnCancel.Click += (s, e) => DialogResult = DialogResult.Cancel;
            btnSave.Click += (s, e) => TrySave();
            PlaceButtons(btnCancel, btnSave);

            Shown += (s, e) => { boxes[0].Box.Focus(); boxes[0].Box.SelectAll(); };
        }

        protected override void Submit() { TrySave(); }

        private void TrySave()
        {
            var v = new string[boxes.Length];
            for (int i = 0; i < boxes.Length; i++) v[i] = boxes[i].Box.Text;

            string error = validate(v);
            if (error != null)
            {
                lblError.Text = error;
                return;
            }

            Values = v;
            DialogResult = DialogResult.OK;
        }
    }

    // ───────────── edit balance: add or remove money ─────────────
    public class BalanceDialog : ArtDialog
    {
        readonly UserRow user;
        readonly InkTextBox amountBox;
        readonly Label lblError;

        public decimal Amount { get; private set; }
        public bool IsAdd { get; private set; }

        public BalanceDialog(Image frame, UserRow user)
            : base(frame, new Size(520, 416), "Edit balance", user.FirstName + " " + user.LastName + "  (Id " + user.Id + ")")
        {
            this.user = user;

            Controls.Add(MakeLabel("Current balance", ContentLeft, ContentTop, ContentWidth, 20, FontLabel, Muted));
            Controls.Add(MakeLabel(user.Balance.ToString("N2"), ContentLeft, ContentTop + 24, ContentWidth, 32, FontFigure, Ink));

            Controls.Add(MakeLabel("Amount", ContentLeft, ContentTop + 72, ContentWidth, 20, FontLabel, Muted));
            amountBox = new InkTextBox(ContentWidth, 15);
            amountBox.Location = new Point(ContentLeft, ContentTop + 96);
            Controls.Add(amountBox);

            lblError = MakeLabel("", ContentLeft, ContentTop + 144, ContentWidth, 24, FontBody, Ink);
            Controls.Add(lblError);

            FrameButton btnCancel = MakeButton("Cancel");
            FrameButton btnRemove = MakeButton("Remove");
            FrameButton btnAdd = MakeButton("Add");
            btnCancel.Click += (s, e) => DialogResult = DialogResult.Cancel;
            btnRemove.Click += (s, e) => Apply(false);
            btnAdd.Click += (s, e) => Apply(true);
            PlaceButtons(btnCancel, btnRemove, btnAdd);

            Shown += (s, e) => amountBox.Box.Focus();
        }

        private void Apply(bool add)
        {
            decimal amount;
            if (!decimal.TryParse(amountBox.Box.Text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out amount))
            {
                lblError.Text = "Enter the amount as a number";
                return;
            }

            amount = Math.Round(amount, 2);
            if (amount <= 0) { lblError.Text = "The amount must be above 0"; return; }
            if (amount > 1000000000m) { lblError.Text = "That amount is too large"; return; }
            if (!add && amount > user.Balance)
            {
                lblError.Text = "This player only has " + user.Balance.ToString("N2");
                return;
            }

            Amount = amount;
            IsAdd = add;
            DialogResult = DialogResult.OK;
        }
    }

    // ───────────── win history of one player ─────────────
    public class HistoryDialog : ArtDialog
    {
        // column positions inside a row, on the 4px grid
        const int ColDate = 12;
        const int ColBet = 240;
        const int ColWin = 380;
        const int ColTag = 520;

        static readonly Font FontMonoRow = new Font("Courier New", 10.5f, FontStyle.Bold);
        static readonly Font FontPill = new Font("Georgia", 9f, FontStyle.Bold);

        readonly BufferedListBox lst;

        public HistoryDialog(Image frame, UserRow user)
            : base(frame, new Size(840, 656), "Win history", user.FirstName + " " + user.LastName + "  (Id " + user.Id + ")")
        {
            List<WinRecord> wins = AdminData.GetWins(user.Id);

            // six totals across the top, all from the database
            HistoryStats stats = AdminData.GetStats(user.Id);
            Func<decimal, string> money = v => stats == null ? "-" : v.ToString("N2");
            string[] statLabels = { "Wins", "Losses", "Total won", "Biggest win", "Total spent", "Net loss" };
            string[] statValues =
            {
                stats == null ? "-" : stats.Wins.ToString("N0"),
                stats == null ? "-" : stats.Losses.ToString("N0"),
                money(stats == null ? 0m : stats.TotalWon),
                money(stats == null ? 0m : stats.Biggest),
                money(stats == null ? 0m : stats.PaidBets),
                money(stats == null ? 0m : stats.NetLoss)
            };

            // the two counts are short, so they get narrower columns than the money amounts
            float[] weights = { 0.7f, 0.7f, 1.2f, 1.2f, 1.2f, 1.2f };
            float totalWeight = 0f;
            foreach (float wt in weights) totalWeight += wt;

            int statX = ContentLeft;
            for (int i = 0; i < statLabels.Length; i++)
            {
                int colW = (int)(ContentWidth * weights[i] / totalWeight);
                Controls.Add(MakeLabel(statLabels[i], statX, ContentTop, colW, 20, FontLabel, Muted));
                Controls.Add(MakeLabel(statValues[i], statX, ContentTop + 24, colW, 32, FontFigure, Ink));
                statX += colW;
            }

            // column headers
            int headY = ContentTop + 72;
            Controls.Add(MakeLabel("Date", ContentLeft + 2 + ColDate, headY, 200, 20, FontLabel, Muted));
            Controls.Add(MakeLabel("Bet", ContentLeft + 2 + ColBet, headY, 120, 20, FontLabel, Muted));
            Controls.Add(MakeLabel("Win", ContentLeft + 2 + ColWin, headY, 120, 20, FontLabel, Muted));

            // the list, inside an ink outline
            int listTop = headY + 24;
            int listHeight = ClientSize.Height - 120 - listTop;
            var listFrame = new Panel
            {
                BackColor = Ink,
                Padding = new Padding(2),
                Bounds = new Rectangle(ContentLeft, listTop, ContentWidth, listHeight)
            };

            lst = new BufferedListBox
            {
                Dock = DockStyle.Fill,
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 36,
                IntegralHeight = false,
                BorderStyle = BorderStyle.None,
                BackColor = CardColor,
                SelectionMode = SelectionMode.None
            };
            lst.DrawItem += lst_DrawItem;
            if (wins != null) foreach (WinRecord w in wins) lst.Items.Add(w);

            listFrame.Controls.Add(lst);
            Controls.Add(listFrame);

            if (wins == null || wins.Count == 0)
            {
                var empty = MakeLabel(wins == null ? "Could not load the history" : "No wins recorded yet",
                                      listFrame.Left + 2, listFrame.Top + 2, listFrame.Width - 4, listFrame.Height - 4,
                                      FontBody, Muted);
                empty.BackColor = CardColor;
                empty.TextAlign = ContentAlignment.MiddleCenter;
                Controls.Add(empty);
                empty.BringToFront();
            }

            FrameButton btnClose = MakeButton("Close");
            btnClose.Click += (s, e) => DialogResult = DialogResult.Cancel;
            PlaceButtons(btnClose);
        }

        private void lst_DrawItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0) return;

            var w = (WinRecord)lst.Items[e.Index];
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            using (var b = new SolidBrush(CardColor)) g.FillRectangle(b, e.Bounds);
            using (var pen = new Pen(ColorTranslator.FromHtml("#E3E3E0")))
                g.DrawLine(pen, e.Bounds.X, e.Bounds.Bottom - 1, e.Bounds.Right, e.Bounds.Bottom - 1);

            const TextFormatFlags flags = TextFormatFlags.Left | TextFormatFlags.VerticalCenter |
                                          TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix |
                                          TextFormatFlags.SingleLine | TextFormatFlags.EndEllipsis;
            int x = e.Bounds.X;
            int y = e.Bounds.Y;
            int h = e.Bounds.Height;

            TextRenderer.DrawText(g, w.WonAt.ToString("yyyy-MM-dd  HH:mm"), FontBody,
                new Rectangle(x + ColDate, y, 216, h), Ink, flags);
            TextRenderer.DrawText(g, w.Bet.ToString("N2"), FontMonoRow,
                new Rectangle(x + ColBet, y, 128, h), Secondary, flags);
            TextRenderer.DrawText(g, w.Win.ToString("N2"), FontMonoRow,
                new Rectangle(x + ColWin, y, 128, h), Ink, flags);

            string pill = w.Bonus ? "Bonus" : (w.FreeSpin ? "Free spin" : null);
            if (pill != null)
            {
                var tag = new Rectangle(x + ColTag, y + 8, 80, 20);
                using (var path = ArtShapes.RoundedRect(tag, 10))
                using (var fill = new SolidBrush(Ink))
                    g.FillPath(fill, path);
                TextRenderer.DrawText(g, pill, FontPill, tag, Color.White,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter |
                    TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine);
            }
        }
    }
}