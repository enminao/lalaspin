using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace lalaspin
{
    // The scatter feature, kept out of frmMain.cs.
    //
    // Flow:
    //   1. Exactly 3 gloves on the grid  -> "FREE SPINS" starts with 10 free spins.
    //   2. Free spins play by themselves, they cost nothing and use the bet that started the feature.
    //      3 more gloves during the free spins add 5 more spins.
    //   3. When the spins run out, the bonus wheel pops up. The arrow spins and lands on a multiplier.
    //      The multiplier is picked first with WheelWeights, then the arrow is aimed at that slice.
    //   4. Free spin wins are shown on every spin but NOT added to the balance. They are added up,
    //      and when the wheel stops the player gets: total free spin win * multiplier, paid once.
    //
    // Return to player (about 95%): see the notes above WinChance in the game-math file.
    public partial class frmMain
    {
        // ----- settings you can change -----

        private const int FreeSpinsStart = 10;  // free spins given by the first 3 gloves
        private const int RetriggerSpins = 5;   // extra spins when 3 gloves land during free spins

        // Multiplier of each wheel slice, clockwise starting at the slice at the top of wheel_bonus.png.
        private static readonly double[] WheelMultipliers = { 1.5, 2, 5, 3.5, 2.5, 3 };

        // How often each slice is picked (same order as WheelMultipliers). Bigger number = more often.
        // Average multiplier = (1.5*27 + 2*26 + 5*5 + 3.5*9 + 2.5*18 + 3*15) / 100 = 2.39
        // If you change these, the return to player changes too (see the game-math file).
        private static readonly int[] WheelWeights = { 27, 26, 5, 9, 18, 15 };

        private const int WheelSpinTime = 5500; // how long the arrow spins, in milliseconds
        private const int WheelTurns = 5;       // full turns the arrow makes before it stops

        // ----- sizes. Change these if the images do not look right -----

        // the "free spins" box under the grid (small_frame.png)
        private const int CounterWidth = 106;
        private const int CounterHeight = 50;
        private const int CounterOverlap = 24;  // how far the box climbs over the bottom edge of the grid frame

        // the bonus wheel (wheel_bonus.png is square) and the arrow (wheel_arrow.png is 256 x 512)
        private const int WheelSize = 420;
        private const int WheelCenterY = 360;   // wheel center, measured from the top of the game panel
        private const int ArrowW = 120;         // arrow image size after it is scaled down
        private const int ArrowH = 241;
        private const float ArrowPivotX = 58;   // the round end of the arrow, inside the scaled image
        private const float ArrowPivotY = 197;  // (that point sits on the wheel center and the arrow turns around it)

        // ----- state -----

        private bool inBonus;        // true from the 3 gloves until the wheel is finished
        private bool bonusBusy;      // true while a message or the wheel is on screen
        private int freeSpinsLeft;
        private decimal bonusBet;    // the bet that started the feature
        private decimal bonusWin;    // total won in the free spins, before the wheel

        private int wheelSlot;       // slice picked for this wheel spin
        private float wheelTarget;   // how many degrees the arrow turns in total

        private Image smallFrameImage;
        private Image wheelImage;
        private Image arrowImage;
        private SpinCounter spinCounter;
        private BonusOverlay bonusOverlay;

        private readonly System.Windows.Forms.Timer wheelTimer = new System.Windows.Forms.Timer();
        private readonly Stopwatch wheelClock = new Stopwatch();

        // ----- setup (called from the frmMain constructor) -----

        private void LoadBonusImages()
        {
            string folder = FindImagesFolder();
            var missing = new List<string>();

            smallFrameImage = LoadImage(folder, "small_frame", CounterWidth, CounterHeight, missing);
            wheelImage = LoadImage(folder, "wheel_bonus", WheelSize, WheelSize, missing);
            arrowImage = LoadImage(folder, "wheel_arrow", ArrowW, ArrowH, missing);
            buyBonusImage = LoadImage(folder, "buy_bonus_button", 256, 256, missing);

            if (missing.Count > 0)
                MessageBox.Show("Could not find these images in the IMAGES folder:\n\n" +
                    string.Join("\n", missing));
        }

        private void BuildBonus()
        {
            BuildBuyBonus(); // the buy bonus button and its panel

            // the free spins box sits on the bottom edge of the slot frame
            spinCounter = new SpinCounter
            {
                Frame = smallFrameImage,
                Size = new Size(CounterWidth, CounterHeight),
                Location = new Point(board.Left + (board.Width - CounterWidth) / 2,
                                     board.Bottom - CounterOverlap),
                Visible = false
            };
            pnlGame.Controls.Add(spinCounter);
            spinCounter.BringToFront();

            // covers the whole game panel for the messages and the wheel
            bonusOverlay = new BonusOverlay
            {
                Location = Point.Empty,
                Size = pnlGame.Size,
                Wheel = wheelImage,
                Arrow = arrowImage,
                Visible = false
            };
            pnlGame.Controls.Add(bonusOverlay);
            bonusOverlay.BringToFront();

            wheelTimer.Interval = 15;
            wheelTimer.Tick += WheelTimer_Tick;
            FormClosed += (s, e) => wheelTimer.Dispose();
        }

        // runs one time after the given number of milliseconds
        private void After(int milliseconds, Action action)
        {
            var timer = new System.Windows.Forms.Timer { Interval = Math.Max(1, milliseconds) };
            timer.Tick += (s, e) =>
            {
                timer.Stop();
                timer.Dispose();
                if (!IsDisposed) action();
            };
            timer.Start();
        }

        // ----- free spins -----

        // Called by ShowResult every time a result is shown on the grid.
        private void OnResultShown(decimal win, HashSet<int> winners)
        {
            bool gloves = winners.Contains(Scatter);

            if (!inBonus)
            {
                if (gloves) StartBonus();
                return;
            }

            // a free spin just finished
            bonusWin += win;

            if (gloves)
            {
                freeSpinsLeft += RetriggerSpins;
                UpdateSpinCounter();
                lblWin.Text = "+" + RetriggerSpins + " FREE SPINS";
            }

            int wait = fastSpin ? (win > 0 || gloves ? 500 : 300)
                                : (win > 0 || gloves ? 1100 : 600);
            After(wait, BonusNextStep);
        }

        private void StartBonus()
        {
            inBonus = true;
            bonusBusy = true;
            bonusBet = Bets[betIndex];
            bonusWin = 0;
            freeSpinsLeft = FreeSpinsStart;

            ShowSettings(false);
            ShowBuyPanel(false);
            lblWin.Text = "FREE SPINS!";

            // the spin button, bet buttons and buy button look switched off until the feature is over
            spinButton.Dimmed = true;
            btnBetDown.Dimmed = true;
            btnBetUp.Dimmed = true;
            btnBuyBonus.Dimmed = true;
            spinButton.Invalidate();
            btnBetDown.Invalidate();
            btnBetUp.Invalidate();
            btnBuyBonus.Invalidate();

            UpdateSpinCounter();
            spinCounter.Visible = true;
            spinCounter.BringToFront();

            // let the gloves pop for a moment, then show the message
            After(1000, () =>
            {
                ShowMessage("FREE SPINS", FreeSpinsStart + " free spins");
                After(2200, () =>
                {
                    bonusOverlay.Visible = false;
                    bonusBusy = false;
                    BonusNextStep();
                });
            });
        }

        // plays the next free spin, or the wheel when there are none left
        private void BonusNextStep()
        {
            if (!inBonus || bonusBusy) return;

            // wait until the last spin is finished
            if (spinning || pnlSettings.Visible)
            {
                After(200, BonusNextStep);
                return;
            }

            if (freeSpinsLeft > 0) Spin(true);
            else StartWheel();
        }

        private void UpdateSpinCounter()
        {
            spinCounter.Spins = freeSpinsLeft;
            spinCounter.Invalidate();
        }

        private void ShowMessage(string title, string subtitle)
        {
            bonusOverlay.ShowWheel = false;
            bonusOverlay.Title = title;
            bonusOverlay.Subtitle = subtitle;
            bonusOverlay.Footer = "";
            bonusOverlay.Visible = true;
            bonusOverlay.BringToFront();
            bonusOverlay.Invalidate();
        }

        // ----- bonus wheel -----

        private void StartWheel()
        {
            bonusBusy = true;

            if (bonusWin <= 0) // nothing to multiply, so skip the wheel
            {
                ShowMessage("FREE SPINS OVER", "No win this time");
                After(2200, () => EndBonus(0));
                return;
            }

            // decide the result first, then aim the arrow at the middle of that slice
            wheelSlot = PickIndex(WheelWeights);
            float aim = wheelSlot * 60 + rng.Next(-20, 21); // 60 degrees per slice, stay off the lines
            wheelTarget = WheelTurns * 360 + aim;

            bonusOverlay.ShowWheel = true;
            bonusOverlay.Title = "BONUS WHEEL";
            bonusOverlay.Subtitle = "Free spins win: " + bonusWin.ToString("N2");
            bonusOverlay.Footer = "";
            bonusOverlay.NeedleAngle = 0;
            bonusOverlay.Visible = true;
            bonusOverlay.BringToFront();
            bonusOverlay.Invalidate();

            After(1300, () =>
            {
                wheelClock.Restart();
                wheelTimer.Start();
            });
        }

        private void WheelTimer_Tick(object sender, EventArgs e)
        {
            double p = Math.Min(1, wheelClock.ElapsedMilliseconds / (double)WheelSpinTime);
            double eased = 1 - Math.Pow(1 - p, 3); // fast at the start, slows down at the end

            bonusOverlay.NeedleAngle = (float)(wheelTarget * eased);
            bonusOverlay.InvalidateWheel();

            if (p >= 1)
            {
                wheelTimer.Stop();
                wheelClock.Stop();
                WheelLanded();
            }
        }

        private void WheelLanded()
        {
            double multiplier = WheelMultipliers[wheelSlot];
            decimal total = Math.Round(bonusWin * (decimal)multiplier, 2);

            PayWheel(total, 1); // the free spin wins were not paid yet, so the whole total is paid now

            bonusOverlay.Footer = "x" + multiplier.ToString("0.##", CultureInfo.InvariantCulture) +
                                  " = " + total.ToString("N2");
            bonusOverlay.Invalidate();

            After(3000, () => EndBonus(total));
        }

        // adds the bonus win to the balance, tries again a few times if saving fails
        private void PayWheel(decimal amount, int attempt)
        {
            if (amount <= 0 || Session.SaveBalance(Session.Balance + amount)) return;
            if (attempt < 3) After(1500, () => PayWheel(amount, attempt + 1));
        }

        private void EndBonus(decimal total)
        {
            bonusOverlay.Visible = false;
            spinCounter.Visible = false;
            inBonus = false;
            bonusBusy = false;

            spinButton.Dimmed = false;
            spinButton.Invalidate();
            btnBuyBonus.Dimmed = false;
            btnBuyBonus.Invalidate();
            UpdateBet(); // puts the bet buttons back to normal

            lblBalance.Text = "Balance: " + Session.Balance.ToString("N2");
            lblWin.Text = total > 0 ? "BONUS WIN " + total.ToString("N2") : "No win";
            spinButton.Focus(); // so Space spins again right away
        }

        // ----- buy bonus -----

        // Buying costs the bet times this number, and the free spins start right away.
        private const int BuyBonusMultiplier = 25;

        // the round buy bonus button next to the settings button (center and size in the game panel)
        private const int BuyButtonCenterX = 155;
        private const int BuyButtonCenterY = 625;
        private const int BuyButtonSize = 72;

        private Image buyBonusImage;
        private ImageButton btnBuyBonus;    // opens the panel
        private ImageButton btnBuyConfirm;  // the big button inside the panel, buys the bonus
        private RoundButton btnBuyDown;
        private RoundButton btnBuyUp;
        private Panel pnlBuy;
        private readonly Label lblBuyBet = new Label();
        private readonly Label lblBuyCost = new Label();

        private bool BuyPanelOpen { get { return pnlBuy != null && pnlBuy.Visible; } }

        private void BuildBuyBonus()
        {
            btnBuyBonus = new ImageButton
            {
                Picture = buyBonusImage,
                Size = new Size(BuyButtonSize, BuyButtonSize),
                Location = new Point(BuyButtonCenterX - BuyButtonSize / 2, BuyButtonCenterY - BuyButtonSize / 2)
            };
            btnBuyBonus.Click += (s, e) =>
            {
                if (spinning || inBonus) return;
                ShowBuyPanel(!BuyPanelOpen);
            };
            pnlGame.Controls.Add(btnBuyBonus);

            // the panel opens above the button, like the settings menu
            var panel = new Panel
            {
                Location = new Point(25, 288),
                Size = new Size(260, 260),
                BackColor = Color.FromArgb(245, 245, 245),
                Visible = false
            };
            panel.Paint += (s, e) =>
            {
                using (var outline = new Pen(Color.FromArgb(30, 30, 30), 3))
                {
                    e.Graphics.DrawRectangle(outline, 1, 1, panel.Width - 3, panel.Height - 3);
                    e.Graphics.DrawRectangle(outline, Rectangle.Inflate(lblBuyBet.Bounds, 2, 2));
                    e.Graphics.DrawRectangle(outline, Rectangle.Inflate(lblBuyCost.Bounds, 2, 2));
                }
            };

            // top box = the bet, bottom box = what the bonus costs
            lblBuyBet.Location = new Point(30, 24);
            lblBuyBet.Size = new Size(200, 44);
            lblBuyBet.BackColor = Color.White;
            lblBuyBet.TextAlign = ContentAlignment.MiddleCenter;
            lblBuyBet.Font = new Font("Segoe UI", 14, FontStyle.Bold);
            panel.Controls.Add(lblBuyBet);

            lblBuyCost.Location = new Point(30, 82);
            lblBuyCost.Size = new Size(200, 36);
            lblBuyCost.BackColor = Color.White;
            lblBuyCost.TextAlign = ContentAlignment.MiddleCenter;
            lblBuyCost.Font = new Font("Segoe UI", 11, FontStyle.Bold);
            panel.Controls.Add(lblBuyCost);

            // minus, the big buy button, plus
            btnBuyDown = new RoundButton(ButtonIcon.Minus);
            PlaceInPanel(panel, btnBuyDown, 46, 195, 56);
            btnBuyDown.Click += (s, e) => ChangeBet(-1);

            btnBuyConfirm = new ImageButton { Picture = buyBonusImage };
            PlaceInPanel(panel, btnBuyConfirm, 130, 195, 100);
            btnBuyConfirm.Click += (s, e) => BuyBonus();

            btnBuyUp = new RoundButton(ButtonIcon.Plus);
            PlaceInPanel(panel, btnBuyUp, 214, 195, 56);
            btnBuyUp.Click += (s, e) => ChangeBet(1);

            pnlGame.Controls.Add(panel);
            panel.BringToFront();
            pnlBuy = panel; // set last, so UpdateBuyPanel only runs when everything exists
            UpdateBuyPanel();
        }

        // places a control inside a panel by its center point
        private static void PlaceInPanel(Panel panel, Control control, int centerX, int centerY, int size)
        {
            control.Size = new Size(size, size);
            control.Location = new Point(centerX - size / 2, centerY - size / 2);
            panel.Controls.Add(control);
        }

        private void ShowBuyPanel(bool show)
        {
            if (pnlBuy == null) return;
            bool wasOpen = pnlBuy.Visible;

            if (show)
            {
                ShowSettings(false); // only one menu open at a time
                UpdateBuyPanel();
            }

            pnlBuy.Visible = show;
            if (show) pnlBuy.BringToFront();
            else if (wasOpen) spinButton.Focus(); // so Space spins again right away
        }

        // shows the current bet and what the bonus costs at that bet
        private void UpdateBuyPanel()
        {
            if (pnlBuy == null) return;

            decimal bet = Bets[betIndex];
            lblBuyBet.Text = "Bet: " + bet.ToString(bet % 1 == 0 ? "0" : "0.00");
            lblBuyCost.Text = "Cost: " + (bet * BuyBonusMultiplier).ToString("N2");

            btnBuyDown.Dimmed = betIndex == 0;
            btnBuyUp.Dimmed = betIndex == Bets.Length - 1;
            btnBuyDown.Invalidate();
            btnBuyUp.Invalidate();
        }

        private void BuyBonus()
        {
            if (spinning || inBonus || bonusBusy) return;

            decimal cost = Bets[betIndex] * BuyBonusMultiplier;

            if (Session.Balance < cost)
            {
                lblWin.Text = "Not enough balance";
                return;
            }

            // take the money first; if saving fails nothing starts
            if (!Session.SaveBalance(Session.Balance - cost)) return;

            ShowBuyPanel(false);

            // play one normal drop that lands exactly 3 gloves. When it finishes, ShowResult sees
            // the gloves and starts the free spins, the same as when the player hits them.
            Array.Copy(grid, oldGrid, grid.Length);
            FillGloveGrid();
            var winners = new HashSet<int> { Scatter };

            if (fastSpin)
            {
                ShowResult(0, winners); // no drop animation
                return;
            }

            oldWinners = shownWinners;
            oldPop = PopProgress(); // must be read before the clock restarts
            pendingWin = 0;         // the gloves pay nothing by themselves
            pendingWinners = winners;
            spinning = true;
            lblBalance.Text = "Balance: " + Session.Balance.ToString("N2");
            lblWin.Text = "";
            animClock.Restart();
            animTimer.Start();
        }

        // Fills the grid with exactly 3 gloves and fillers that cannot win (same rules as FillGrid).
        private void FillGloveGrid()
        {
            int[] spots = new int[Rows * Cols];
            for (int i = 0; i < spots.Length; i++) spots[i] = i;
            for (int i = spots.Length - 1; i > 0; i--)
            {
                int j = rng.Next(i + 1);
                int temp = spots[i];
                spots[i] = spots[j];
                spots[j] = temp;
            }

            int[] used = new int[Scatter + 1];
            for (int k = 0; k < spots.Length; k++)
            {
                int symbol = k < 3 ? Scatter : RandomFiller(Scatter, used);
                used[symbol]++;
                grid[spots[k] / Cols, spots[k] % Cols] = symbol;
            }
        }

        // ----- the controls drawn by this feature -----

        // A round picture used as a button (buy_bonus_button.png). It shrinks a little while pressed
        // and looks faded while Dimmed is true.
        private class ImageButton : Control
        {
            public Image Picture;
            public bool Dimmed;
            private bool pressed;

            public ImageButton()
            {
                SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint |
                         ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
                SetStyle(ControlStyles.StandardDoubleClick, false);
                SetStyle(ControlStyles.Selectable, false);
                BackColor = Color.Transparent;
                Cursor = Cursors.Hand;
                TabStop = false;
            }

            protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
            protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
            protected override void OnMouseLeave(EventArgs e) { pressed = false; Invalidate(); base.OnMouseLeave(e); }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                if (Picture == null) return;

                Graphics g = e.Graphics;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                g.SmoothingMode = SmoothingMode.AntiAlias;

                float scale = pressed ? 0.92f : 1f;
                float w = Width * scale, h = Height * scale;
                var target = new RectangleF((Width - w) / 2, (Height - h) / 2, w, h);

                using (var attributes = new System.Drawing.Imaging.ImageAttributes())
                {
                    attributes.SetColorMatrix(new System.Drawing.Imaging.ColorMatrix
                    {
                        Matrix33 = Dimmed ? 0.45f : 1f // Matrix33 = opacity
                    });
                    g.DrawImage(Picture, Rectangle.Round(target), 0, 0, Picture.Width, Picture.Height,
                        GraphicsUnit.Pixel, attributes);
                }
            }
        }

        // The "free spins left" box: small_frame.png with the number inside.
        private class SpinCounter : Control
        {
            public Image Frame;
            public int Spins;

            public SpinCounter()
            {
                SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint |
                         ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
                BackColor = Color.Transparent;
                TabStop = false;
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;

                if (Frame != null) g.DrawImage(Frame, 0, 0, Width, Height);

                // the white part inside the frame image
                var inner = new RectangleF(Width * 0.09f, Height * 0.15f, Width * 0.82f, Height * 0.70f);
                var top = new RectangleF(inner.X, inner.Y, inner.Width, inner.Height * 0.40f);
                var bottom = new RectangleF(inner.X, inner.Y + inner.Height * 0.36f,
                                            inner.Width, inner.Height * 0.64f);

                using (var small = new Font("Segoe UI", 6.5f, FontStyle.Bold))
                using (var big = new Font("Segoe UI", 10.5f, FontStyle.Bold))
                using (var brush = new SolidBrush(Color.FromArgb(20, 20, 20)))
                using (var format = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                })
                {
                    g.DrawString("FREE SPINS", small, brush, top, format);
                    g.DrawString(Spins.ToString(), big, brush, bottom, format);
                }
            }
        }

        // Dark layer over the game with a big message, or the bonus wheel with the arrow.
        private class BonusOverlay : Control
        {
            public bool ShowWheel;
            public string Title = "";
            public string Subtitle = "";
            public string Footer = "";
            public float NeedleAngle; // degrees, 0 = arrow points straight up, turns clockwise
            public Image Wheel;
            public Image Arrow;

            public BonusOverlay()
            {
                SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint |
                         ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
                TabStop = false;
            }

            // redraw only the wheel while the arrow is spinning
            public void InvalidateWheel()
            {
                int half = WheelSize / 2 + 20;
                Invalidate(new Rectangle(Width / 2 - half, WheelCenterY - half, half * 2, half * 2));
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;

                // the game panel's own background, made darker
                Image back = Parent == null ? null : Parent.BackgroundImage;
                if (back != null) g.DrawImage(back, 0, 0, Width, Height);
                else g.Clear(Color.Gray);
                using (var dim = new SolidBrush(Color.FromArgb(190, 0, 0, 0)))
                    g.FillRectangle(dim, ClientRectangle);

                if (!ShowWheel)
                {
                    DrawOutlined(g, Title, 70, new RectangleF(0, 240, Width, 110));
                    DrawOutlined(g, Subtitle, 38, new RectangleF(0, 350, Width, 70));
                    return;
                }

                DrawOutlined(g, Title, 46, new RectangleF(0, 20, Width, 70));

                float cx = Width / 2f;
                if (Wheel != null)
                    g.DrawImage(Wheel, cx - WheelSize / 2f, WheelCenterY - WheelSize / 2f, WheelSize, WheelSize);

                // the arrow turns around its round end, which sits on the wheel center
                if (Arrow != null)
                {
                    GraphicsState state = g.Save();
                    g.TranslateTransform(cx, WheelCenterY);
                    g.RotateTransform(NeedleAngle);
                    g.DrawImage(Arrow, -ArrowPivotX, -ArrowPivotY, ArrowW, ArrowH);
                    g.Restore(state);
                }

                DrawOutlined(g, Subtitle, 28, new RectangleF(0, 592, Width, 46));
                DrawOutlined(g, Footer, 38, new RectangleF(0, 636, Width, 56));
            }

            // white text with a thick black outline, like the rest of the cartoon look
            private static void DrawOutlined(Graphics g, string text, float pixelSize, RectangleF area)
            {
                if (string.IsNullOrEmpty(text)) return;

                using (var path = new GraphicsPath())
                using (var family = new FontFamily("Segoe UI"))
                using (var format = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                })
                {
                    path.AddString(text, family, (int)FontStyle.Bold, pixelSize, area, format);
                    using (var pen = new Pen(Color.FromArgb(20, 20, 20), pixelSize / 7f) { LineJoin = LineJoin.Round })
                        g.DrawPath(pen, path);
                    g.FillPath(Brushes.White, path);
                }
            }
        }
    }
}