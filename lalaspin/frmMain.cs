using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Windows.Forms;

namespace lalaspin
{
    public partial class frmMain : Form
    {
        private const int Rows = 5;
        private const int Cols = 6;
        private const int Scatter = 10; // symbols 1..9 are normal, 10 is the scatter

        // Multipliers of the bet per symbol: { 8-9 matches, 10-11 matches, 12+ matches }
        // Symbol 1 pays the most and symbol 9 pays the least.
        private static readonly double[][] PayTable =
        {
            new[] {  0.25,  0.75,  2.00 }, // 1 J
            new[] {  0.40,  0.90,  4.00 }, // 2 Q
            new[] {  0.50,  1.00,  5.00 }, // 3 K
            new[] {  0.80,  1.20,  8.00 }, // 4 A
            new[] {  1.00,  1.50, 10.00 }, // 5 lifebuoy
            new[] {  1.50,  2.00, 12.00 }, // 6 ink bottle
            new[] {  2.00,  5.00, 15.00 }, // 7 shotgun
            new[] {  2.50, 10.00, 25.00 }, // 8 bomb
            new[] { 10.00, 25.00, 50.00 },
        };

        // How often each symbol shows up (index 0 = symbol 1 ... index 9 = scatter).
        // Higher number = more common. Rare symbols pay more.


        private PictureBox board; // the frame image, the symbols are drawn on top of it
        private readonly int[,] grid = new int[Rows, Cols];
        private readonly RoundButton spinButton = new RoundButton(ButtonIcon.Spin);
        private readonly RoundButton btnBetDown = new RoundButton(ButtonIcon.Minus);
        private readonly RoundButton btnBetUp = new RoundButton(ButtonIcon.Plus);
        private readonly RoundButton btnFast = new RoundButton(ButtonIcon.Fast);
        private readonly Label lblBet = new Label();
        private readonly RoundButton btnSettings = new RoundButton(ButtonIcon.Settings);
        private readonly Panel pnlSettings = new Panel(); // the menu opened by the settings button
        private readonly Panel pnlGame = new Panel();
        private readonly Label lblBalance = new Label();
        private readonly Label lblWin = new Label();
        private readonly Random rng = new Random();

        // all possible bets, smallest first
        private static readonly decimal[] Bets =
        {
            0.50m, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 15, 20, 25, 30, 40, 45, 50,
            75, 100, 125, 150, 175, 200, 225, 250
        };
        private int betIndex = 5; // position in Bets, starts at a bet of 5
        private bool fastSpin;    // true = show the result instantly
        private const int FastSpinWait = 250; // shortest time between two fast spins, in milliseconds
        private readonly Stopwatch sinceFastSpin = new Stopwatch();

        // size of one slot and the space between the grid and the edge of the frame image.
        // If the symbols do not line up with the frame, change FramePadX and FramePadY.
        private const int CellWidth = 96;
        private const int CellHeight = 87;
        private const int FramePadX = 20;
        private const int FramePadY = 27;
        private const int SymbolGap = 10; // bigger number = smaller symbols with more space around them
        // symbols stay square so they are never stretched; they fit the smaller side of the slot
        private static int SymbolSize { get { return Math.Min(CellWidth, CellHeight) - SymbolGap; } }

        // image file names (without extension) in the IMAGES folder, symbol 1 first, scatter last
        private static readonly string[] ImageNames =
        {
            "symbol_letter_J",     // 1
            "symbol_letter_Q",     // 2
            "symbol_letter_K",     // 3
            "symbol_letter_A",     // 4
            "symbol_lifebuoy",     // 5
            "symbol_ink_bottle",   // 6
            "symbol_shotgun",      // 7
            "symbol_bomb",         // 8
            "ship_wheel_symbol",   // 9
            "symbol_glove_spread"  // 10 = scatter
        };

        private readonly Image[] symbolImages = new Image[Scatter + 1]; // index = symbol number
        private Image frameImage;
        private Image backgroundImage; // "background" in the IMAGES folder

        // drop animation (times in milliseconds). Bigger number = slower.
        private const int FallTime = 300;    // time one symbol needs to fall
        private const int ColumnDelay = 70;  // wait between one column and the next
        private const int RowDelay = 35;     // wait between one symbol and the one above it
        private const int NewDelay = 180;    // wait before new symbols follow the old ones (at least 4 * RowDelay)
        private const int BounceTime = 120;  // length of the little bounce when a symbol lands
        private const int BounceHeight = 6;  // bounce size in pixels, 0 = no bounce
        private const int TotalTime =
            NewDelay + (Cols - 1) * ColumnDelay + (Rows - 1) * RowDelay + FallTime + BounceTime;

        // win effect
        private const int PopTime = 450;       // time to grow and shrink back, in milliseconds
        private const float PopScale = 1.12f;  // biggest size of winning symbols (1 = normal)
        private const float FadeAlpha = 0.35f; // other symbols: 1 = solid, 0 = invisible

        private readonly System.Windows.Forms.Timer animTimer = new System.Windows.Forms.Timer();
        private readonly Stopwatch animClock = new Stopwatch();
        private readonly int[,] oldGrid = new int[Rows, Cols]; // symbols that are falling out
        private HashSet<int> shownWinners = new HashSet<int>();
        private decimal pendingWin;
        private HashSet<int> pendingWinners;
        private HashSet<int> oldWinners = new HashSet<int>(); // win effect of the symbols falling out
        private float oldPop;
        private bool spinning;

        public frmMain()
        {
            InitializeComponent();
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            Text = "Slot Game";
            this.WindowState = FormWindowState.Maximized;
            this.FormBorderStyle = FormBorderStyle.None;

            // the whole game lives in this fixed-size panel, so it looks the same on any screen
            pnlGame.Size = new Size(780, 700);
            Controls.Add(pnlGame);
            DoubleBuffered = true; // no flicker when the background is redrawn
            Resize += (s, e) => CenterGame();
            CenterGame();
            KeyPreview = true;
            KeyDown += MainForm_KeyDown;

            Session.RefreshBalance(); // always start from what is saved in the database

            LoadImages();
            LoadBonusImages(); // scatter feature: small frame, wheel and arrow
            UpdateBackground();
            BuildTopBar();
            BuildGrid();
            BuildBottomBar();
            BuildBonus();      // scatter feature: free spins box and the wheel screen
            animTimer.Interval = 15;
            animTimer.Tick += AnimTimer_Tick;
            FormClosed += (s, e) => animTimer.Dispose();

            FillGrid(false);
            ShowResult(0, new HashSet<int>());
            Shown += (s, e) => spinButton.Select(); // so Space spins right away
        }

        // Looks for the IMAGES folder next to the program, then in each parent folder.
        private static string FindImagesFolder()
        {
            string dir = AppDomain.CurrentDomain.BaseDirectory;
            for (int i = 0; i < 6 && !string.IsNullOrEmpty(dir); i++)
            {
                string candidate = Path.Combine(dir, "IMAGES");
                if (Directory.Exists(candidate)) return candidate;
                dir = Path.GetDirectoryName(dir.TrimEnd(Path.DirectorySeparatorChar));
            }
            return null;
        }

        private void LoadImages()
        {
            string folder = FindImagesFolder();
            var missing = new List<string>();
            int size = SymbolSize;

            for (int s = 1; s <= Scatter; s++)
                symbolImages[s] = LoadImage(folder, ImageNames[s - 1], size, size, missing);

            backgroundImage = LoadImage(folder, "background", 1920, 1080, missing);

            frameImage = LoadImage(folder, "slot_frame",
                Cols * CellWidth + 2 * FramePadX, Rows * CellHeight + 2 * FramePadY, missing);

            if (missing.Count > 0)
                MessageBox.Show("Could not find these images in the IMAGES folder:\n\n" +
                    string.Join("\n", missing));
        }

        // Loads an image by name (any extension) and resizes it. A grey block is used if it is missing.
        private static Bitmap LoadImage(string folder, string name, int w, int h, List<string> missing)
        {
            var result = new Bitmap(w, h);
            string[] files = folder == null ? new string[0] : Directory.GetFiles(folder, name + ".*");

            using (var g = Graphics.FromImage(result))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;

                if (files.Length == 0)
                {
                    missing.Add(name);
                    g.Clear(Color.Gray);
                }
                else
                {
                    using (var img = Image.FromFile(files[0]))
                        g.DrawImage(img, 0, 0, w, h);
                }
            }
            return result;
        }

        // draws all symbols, either standing still or in the middle of the drop animation
        private void Board_Paint(object sender, PaintEventArgs e)
        {
            // only draw inside the grid, so falling symbols disappear behind the frame edges
            e.Graphics.SetClip(new Rectangle(FramePadX, FramePadY, Cols * CellWidth, Rows * CellHeight));

            double time = animClock.Elapsed.TotalMilliseconds;
            int dropHeight = Rows * CellHeight;

            e.Graphics.InterpolationMode = InterpolationMode.HighQualityBilinear;

            for (int r = 0; r < Rows; r++)
            {
                for (int c = 0; c < Cols; c++)
                {
                    int x = FramePadX + c * CellWidth + (CellWidth - SymbolSize) / 2;
                    int y = FramePadY + r * CellHeight + (CellHeight - SymbolSize) / 2;

                    if (!spinning)
                    {
                        DrawSymbol(e.Graphics, grid[r, c], x, y, shownWinners, PopProgress());
                        continue;
                    }

                    // left columns start first, and in each column the bottom symbol starts first
                    int delay = c * ColumnDelay + (Rows - 1 - r) * RowDelay;

                    // old symbol: falls from its place out of the bottom, keeping its win effect
                    double oldFall = FallAmount(time - delay);
                    if (oldFall < 1)
                        DrawSymbol(e.Graphics, oldGrid[r, c], x, y + (int)(dropHeight * oldFall),
                            oldWinners, oldPop);

                    // new symbol: falls from above the frame into its place
                    double newTime = time - delay - NewDelay;
                    int newY = y - (int)(dropHeight * (1 - FallAmount(newTime)));

                    double afterLanding = newTime - FallTime;
                    if (afterLanding > 0 && afterLanding < BounceTime)
                        newY -= (int)(BounceHeight * Math.Sin(Math.PI * afterLanding / BounceTime));

                    DrawSymbol(e.Graphics, grid[r, c], x, newY, null, 0);
                }
            }
        }

        // Draws one symbol. If something won, winners pop and all other symbols fade.
        // pop goes from 0 (effect not started) to 1 (effect finished).
        private void DrawSymbol(Graphics g, int symbol, int x, int y, HashSet<int> winners, float pop)
        {
            float scale = 1;
            float alpha = 1;

            if (winners != null && winners.Count > 0) // no win = nothing pops or fades
            {
                if (winners.Contains(symbol))
                    scale = 1 + (PopScale - 1) * (float)Math.Sin(Math.PI * pop); // grows, then back to normal
                else
                    alpha = 1 - (1 - FadeAlpha) * pop;
            }

            // grow from the center of the symbol
            int size = (int)Math.Round(SymbolSize * scale);
            int offset = (size - SymbolSize) / 2;
            var target = new Rectangle(x - offset, y - offset, size, size);
            Image img = symbolImages[symbol];

            using (var attributes = new ImageAttributes())
            {
                attributes.SetColorMatrix(new ColorMatrix { Matrix33 = alpha }); // Matrix33 = opacity
                g.DrawImage(img, target, 0, 0, img.Width, img.Height, GraphicsUnit.Pixel, attributes);
            }
        }

        // progress of the win effect, only valid while the symbols are standing still
        private float PopProgress()
        {
            return (float)Math.Min(1, animClock.Elapsed.TotalMilliseconds / PopTime);
        }

        // 0 = not started, 1 = finished. Squared, so the symbol speeds up like it has gravity.
        private static double FallAmount(double time)
        {
            double p = Math.Max(0, Math.Min(1, time / FallTime));
            return p * p;
        }

        private void AnimTimer_Tick(object sender, EventArgs e)
        {
            if (spinning)
            {
                if (animClock.ElapsedMilliseconds >= TotalTime)
                {
                    spinning = false;
                    ShowResult(pendingWin, pendingWinners); // only now reveal the win and the new balance
                    return;
                }
            }
            else if (animClock.ElapsedMilliseconds >= PopTime)
            {
                animTimer.Stop(); // the win effect is finished
                animClock.Stop();
            }

            board.Invalidate(); // redraw the next frame
        }



        // balance on the left, win in the middle, bet on the right
        private void BuildTopBar()
        {
            lblBalance.Location = new Point(92, 14);
            lblBalance.BackColor = Color.Transparent;
            lblBalance.Size = new Size(205, 30);
            lblBalance.Font = new Font("Segoe UI", 13, FontStyle.Bold);
            pnlGame.Controls.Add(lblBalance);

            lblWin.Location = new Point(298, 8);
            lblWin.BackColor = Color.Transparent;
            lblWin.Size = new Size(184, 36);
            lblWin.TextAlign = ContentAlignment.MiddleCenter;
            lblWin.Font = new Font("Segoe UI", 12, FontStyle.Bold);
            pnlGame.Controls.Add(lblWin);

            lblBet.Location = new Point(488, 14);
            lblBet.BackColor = Color.Transparent;
            lblBet.Size = new Size(200, 30);
            lblBet.TextAlign = ContentAlignment.TopRight;
            lblBet.Font = new Font("Segoe UI", 13, FontStyle.Bold);
            pnlGame.Controls.Add(lblBet);
        }

        private void BuildGrid()
        {
            board = new PictureBox // PictureBox is double buffered, so the animation does not flicker
            {
                Location = new Point((pnlGame.Width - (Cols * CellWidth + 2 * FramePadX)) / 2, 48),
                Size = new Size(Cols * CellWidth + 2 * FramePadX, Rows * CellHeight + 2 * FramePadY),
                Image = frameImage,
                BackColor = Color.Transparent // shows the background around the frame corners
            };
            board.Paint += Board_Paint;
            pnlGame.Controls.Add(board);
        }

        private void BuildBottomBar()
        {
            AddRoundButton(spinButton, 390, 625, 124);
            // a manual spin stops auto spin and closes every menu first
            spinButton.Click += (s, e) => { StopAuto(); ShowSettings(false); ShowBuyPanel(false); ShowAutoPanel(false); Spin(); };

            AddRoundButton(btnBetDown, 276, 625, 62);
            btnBetDown.Click += (s, e) => ChangeBet(-1);

            AddRoundButton(btnBetUp, 504, 625, 62);
            btnBetUp.Click += (s, e) => ChangeBet(1);

            AddRoundButton(btnFast, 624, 625, 66); // mirrors Buy Bonus, auto spin mirrors the settings button
            btnFast.Click += (s, e) =>
            {
                fastSpin = !fastSpin;
                btnFast.Active = fastSpin; // the button turns white while fast spin is on
                btnFast.Invalidate();
            };

            UpdateBet();

            AddRoundButton(btnSettings, 70, 625, 66);
            btnSettings.Click += (s, e) => { if (!inBonus) ShowSettings(!pnlSettings.Visible); }; // no menu during free spins

            BuildAutoSpin(); // the auto spin button and panel are built in frmMain.AutoSpin.cs

            BuildSettings(); // the settings menu is built in frmMain.Menu.cs
        }

        // places a round button by its center point
        private void AddRoundButton(RoundButton button, int centerX, int centerY, int size)
        {
            button.Size = new Size(size, size);
            button.Location = new Point(centerX - size / 2, centerY - size / 2);
            pnlGame.Controls.Add(button);
        }

        // step is -1 for a smaller bet and 1 for a bigger bet
        private void ChangeBet(int step)
        {
            if (spinning || inBonus) return; // the bet is locked during free spins
            betIndex = Math.Max(0, Math.Min(Bets.Length - 1, betIndex + step));
            UpdateBet();
        }

        private void UpdateBet()
        {
            decimal bet = Bets[betIndex];
            lblBet.Text = "Bet: " + bet.ToString(bet % 1 == 0 ? "0" : "0.00");

            // fade the button when there is no smaller / bigger bet
            btnBetDown.Dimmed = betIndex == 0;
            btnBetUp.Dimmed = betIndex == Bets.Length - 1;
            btnBetDown.Invalidate();
            btnBetUp.Invalidate();

            UpdateBuyPanel(); // the buy bonus panel shows the same bet
        }

        private void MainForm_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape && (pnlSettings.Visible || BuyPanelOpen || AutoPanelOpen))
            {
                ShowSettings(false); // Esc closes the menus first
                ShowBuyPanel(false);
                ShowAutoPanel(false);
                e.Handled = true;
                e.SuppressKeyPress = true;
                return;
            }

            if (e.KeyCode == Keys.F11 ||
                (e.KeyCode == Keys.Escape && FormBorderStyle == FormBorderStyle.None))
            {
                ToggleFullScreen();
                e.Handled = true;
                return;
            }

            if (e.KeyCode == Keys.Space && !(ActiveControl is TextBox))
            {
                StopAuto(); // a manual spin stops auto spin
                Spin();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        private void CenterGame()
        {
            pnlGame.Location = new Point(
                Math.Max(0, (ClientSize.Width - pnlGame.Width) / 2),
                Math.Max(0, (ClientSize.Height - pnlGame.Height) / 2));
            UpdateBackground();
        }

        // Draws the background once for the current window size, so the animation stays fast.
        private void UpdateBackground()
        {
            // not loaded yet, or the window is minimized
            if (backgroundImage == null || ClientSize.Width <= 0 || ClientSize.Height <= 0) return;

            // fill the whole window without stretching (the extra part is cut off evenly)
            float scale = Math.Max((float)ClientSize.Width / backgroundImage.Width,
                                   (float)ClientSize.Height / backgroundImage.Height);
            float w = backgroundImage.Width * scale;
            float h = backgroundImage.Height * scale;

            var window = new Bitmap(ClientSize.Width, ClientSize.Height);
            using (var g = Graphics.FromImage(window))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.DrawImage(backgroundImage, (ClientSize.Width - w) / 2, (ClientSize.Height - h) / 2, w, h);
            }

            // the game panel shows the part of the background behind it, plus a white box
            var panel = new Bitmap(pnlGame.Width, pnlGame.Height);
            using (var g = Graphics.FromImage(panel))
            using (var fill = new SolidBrush(Color.FromArgb(230, 245, 245, 245)))
            using (var outline = new Pen(Color.FromArgb(30, 30, 30), 3))
            {
                g.DrawImage(window, new Rectangle(0, 0, panel.Width, panel.Height),
                    new Rectangle(pnlGame.Location, panel.Size), GraphicsUnit.Pixel);

                var box = new Rectangle(14, 556, 752, 138); // behind the bottom controls
                g.FillRectangle(fill, box);
                g.DrawRectangle(outline, box);
            }

            Image oldWindow = BackgroundImage;
            Image oldPanel = pnlGame.BackgroundImage;
            BackgroundImageLayout = ImageLayout.None;
            BackgroundImage = window;
            pnlGame.BackgroundImage = panel;
            if (oldWindow != null) oldWindow.Dispose();
            if (oldPanel != null) oldPanel.Dispose();
        }

        // F11 switches between a maximized window and true full screen without a title bar
        private void ToggleFullScreen()
        {
            if (FormBorderStyle == FormBorderStyle.None)
            {
                FormBorderStyle = FormBorderStyle.Sizable;
                WindowState = FormWindowState.Maximized;
            }
            else
            {
                WindowState = FormWindowState.Normal;
                FormBorderStyle = FormBorderStyle.None;
                WindowState = FormWindowState.Maximized;
            }
        }





        // Returns the total win as a multiplier of the bet and the symbols that won.
        private double Evaluate(HashSet<int> winners)
        {
            int[] counts = new int[Scatter + 1];
            for (int r = 0; r < Rows; r++)
                for (int c = 0; c < Cols; c++)
                    counts[grid[r, c]]++;

            double multiplier = 0;

            for (int s = 1; s <= 9; s++)
            {
                int n = counts[s];
                if (n < 8) continue;
                int tier = n >= 12 ? 2 : n >= 10 ? 1 : 0;
                multiplier += PayTable[s - 1][tier];
                winners.Add(s);
            }

            // 3 gloves pay nothing themselves, they start the free spins (or add more spins)
            if (counts[Scatter] >= 3) winners.Add(Scatter);

            return multiplier;
        }

        // automatic is true only for the free spins and for auto spin, which start by themselves.
        // Free spins cost nothing, auto spins cost the bet like a normal spin.
        private void Spin(bool automatic = false)
        {
            if (spinning) return; // wait until the symbols have landed
            if (inBonus && !automatic) return; // free spins play by themselves
            if (pnlSettings.Visible || BuyPanelOpen || AutoPanelOpen) return; // no spinning while a menu is open
            // holding Space must not spend the balance faster than the player can see
            if (!automatic && fastSpin && sinceFastSpin.IsRunning && sinceFastSpin.ElapsedMilliseconds < FastSpinWait) return;

            decimal bet = inBonus ? bonusBet : Bets[betIndex];
            decimal cost = inBonus ? 0 : bet; // free spins cost nothing

            if (!inBonus && Session.Balance < bet)
            {
                lblWin.Text = "Not enough balance";
                return;
            }

            Array.Copy(grid, oldGrid, grid.Length); // remember what is on screen now
            FillGrid();
            spinsDone++; // auto spin counts this to know the spin really started

            var winners = new HashSet<int>();
            decimal win = Math.Round((decimal)Evaluate(winners) * bet, 2);

            // save first, so the screen never shows a result the database does not have.
            // During free spins nothing is saved here: the wins are added up in bonusWin
            // and paid once, after the wheel (see frmMain.Scatter.cs).
            decimal balanceAfterBet = Session.Balance - cost;
            if (!inBonus && !Session.SaveBalance(balanceAfterBet + win))
            {
                Array.Copy(oldGrid, grid, grid.Length); // keep showing the previous symbols
                return;
            }

            // history: every normal spin, win or lose. A free spin only when it wins.
            // (the whole bonus is saved once more at the end, see LogBonus in frmMain.Scatter.cs)
            if (!inBonus || win > 0) LogSpin(bet, win, inBonus, false);

            if (inBonus)
            {
                freeSpinsLeft--; // this spin is used up
                UpdateSpinCounter();
            }

            if (fastSpin)
            {
                ShowResult(win, winners); // no drop animation
                sinceFastSpin.Restart();
                return;
            }

            // start the drop animation
            oldWinners = shownWinners;
            oldPop = PopProgress(); // must be read before the clock restarts
            pendingWin = win;
            pendingWinners = winners;
            spinning = true;
            lblBalance.Text = "Balance: " + balanceAfterBet.ToString("N2");
            lblWin.Text = "";
            animClock.Restart();
            animTimer.Start();
        }

        private void ShowResult(decimal win, HashSet<int> winners)
        {
            shownWinners = winners;
            if (winners.Count > 0)
            {
                animClock.Restart(); // start the win effect
                animTimer.Start();
            }
            else
            {
                animTimer.Stop();
                animClock.Reset();
            }
            board.Invalidate();

            lblBalance.Text = "Balance: " + Session.Balance.ToString("N2");
            lblWin.Text = win > 0 ? "WIN " + win.ToString("N2") : "No win";

            OnResultShown(win, winners); // scatter feature: starts, continues or ends the free spins
        }

        private enum ButtonIcon { Spin, Minus, Plus, Fast, Auto, Settings }

        // a round cartoon button in black and white, drawn with code (no image files needed)
        private class RoundButton : Control
        {
            public bool Active; // inverted colors (used by fast spin and auto spin)
            public bool Dimmed; // faded look

            private readonly ButtonIcon icon;
            private bool hover;
            private bool pressed;

            public RoundButton(ButtonIcon icon)
            {
                this.icon = icon;
                SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint |
                         ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
                SetStyle(ControlStyles.StandardDoubleClick, false); // every fast click counts
                BackColor = Color.Transparent;
                Cursor = Cursors.Hand;
                TabStop = false;
            }

            protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
            protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
            protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
            protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                // everything below is drawn as if the button is 100 x 100, then scaled to its real size
                g.ScaleTransform(Width / 100f, Height / 100f);
                if (pressed) // shrink a little while the mouse is down
                {
                    g.TranslateTransform(4, 4);
                    g.ScaleTransform(0.92f, 0.92f);
                }

                int alpha = Dimmed ? 110 : 255;
                Color ink = Color.FromArgb(alpha, 20, 20, 20);
                // light = white face with a dark mark. Fast spin is the other way around:
                // white while it is OFF (slashed bolt), dark while it is ON.
                bool light = icon == ButtonIcon.Fast ? !Active : Active;
                Color face = light ? Color.FromArgb(alpha, 245, 245, 245)
                                   : Color.FromArgb(alpha, hover ? 80 : 55, hover ? 80 : 55, hover ? 80 : 55);
                Color mark = light ? ink : Color.FromArgb(alpha, 248, 248, 248);

                // thick black outline, grey rim, then the face
                FillCircle(g, ink, 1, 98);
                FillCircle(g, Color.FromArgb(alpha, 180, 180, 180), 6, 88);
                FillCircle(g, ink, 12, 76);
                FillCircle(g, face, 15, 70);

                // small shine, like on the bomb symbol
                using (var shine = RoundPen(Color.FromArgb(alpha / 2, 255, 255, 255), 3))
                    g.DrawArc(shine, 20, 20, 60, 60, 200, 50);

                if (icon == ButtonIcon.Spin)
                {
                    DrawArrow(g, mark, ink, 23, 50, 310, 9, 10);
                }
                else if (icon == ButtonIcon.Auto) // the old fast spin icon: two curved arrows and a play triangle
                {
                    DrawArrow(g, mark, ink, 23, 195, 125, 7, 8);
                    DrawArrow(g, mark, ink, 23, 15, 125, 7, 8);
                    PointF[] play = { new PointF(43, 39), new PointF(62, 50), new PointF(43, 61) };
                    using (var brush = new SolidBrush(mark)) g.FillPolygon(brush, play);
                }
                else if (icon == ButtonIcon.Fast) // a lightning bolt, with a slash through it while fast spin is off
                {
                    PointF[] bolt =
                    {
                        new PointF(56, 22), new PointF(33, 54), new PointF(48, 54),
                        new PointF(42, 78), new PointF(68, 44), new PointF(53, 44), new PointF(62, 22)
                    };
                    using (var edge = RoundPen(ink, 5))
                    using (var brush = new SolidBrush(mark))
                    {
                        g.DrawPolygon(edge, bolt);
                        g.FillPolygon(brush, bolt);
                    }

                    if (!Active)
                    {
                        using (var back = RoundPen(ink, 15))
                        using (var front = RoundPen(mark, 7))
                        {
                            g.DrawLine(back, 28, 28, 72, 72);
                            g.DrawLine(front, 28, 28, 72, 72);
                        }
                    }
                }
                else if (icon == ButtonIcon.Settings) // three lines, a menu icon
                {
                    using (var pen = RoundPen(mark, 8))
                        for (int y = 35; y <= 65; y += 15)
                            g.DrawLine(pen, 33, y, 67, y);
                }
                else // minus or plus
                {
                    DrawSign(g, ink, 19);
                    DrawSign(g, mark, 11);
                }
            }

            private void DrawSign(Graphics g, Color color, float thickness)
            {
                using (var pen = RoundPen(color, thickness))
                {
                    g.DrawLine(pen, 33, 50, 67, 50);
                    if (icon == ButtonIcon.Plus) g.DrawLine(pen, 50, 33, 50, 67);
                }
            }

            // a curved arrow around the center, going clockwise (angles in degrees, 0 = right)
            private static void DrawArrow(Graphics g, Color color, Color ink, float radius,
                float start, float sweep, float thickness, float head)
            {
                double end = (start + sweep) * Math.PI / 180;
                float cos = (float)Math.Cos(end), sin = (float)Math.Sin(end);
                float x = 50 + radius * cos, y = 50 + radius * sin;
                PointF[] tip =
                {
                    new PointF(x + head * cos, y + head * sin),
                    new PointF(x - head * sin * 1.4f, y + head * cos * 1.4f),
                    new PointF(x - head * cos, y - head * sin)
                };
                var circle = new RectangleF(50 - radius, 50 - radius, radius * 2, radius * 2);

                using (var back = RoundPen(ink, thickness + 5))
                using (var front = RoundPen(color, thickness))
                using (var edge = RoundPen(ink, 5))
                using (var brush = new SolidBrush(color))
                {
                    g.DrawArc(back, circle, start, sweep);
                    g.DrawPolygon(edge, tip);
                    g.DrawArc(front, circle, start, sweep);
                    g.FillPolygon(brush, tip);
                }
            }

            private static void FillCircle(Graphics g, Color color, float position, float size)
            {
                using (var brush = new SolidBrush(color))
                    g.FillEllipse(brush, position, position, size, size);
            }

            private static Pen RoundPen(Color color, float width)
            {
                return new Pen(color, width)
                {
                    StartCap = LineCap.Round,
                    EndCap = LineCap.Round,
                    LineJoin = LineJoin.Round
                };
            }
        }
    }
}