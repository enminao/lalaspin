using System;
using System.Collections.Generic;
using System.Data.SqlClient;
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

        // the "10 FREE SPINS" picture shown when the free spins start (free_spins_banner.png is 4:3)
        private const int BannerW = 700;
        private const int BannerH = 525;

        // the picture behind the bonus wheel (most_background.png, scaled to 1440 x 810).
        // StageFocusX/Y is the spot where all its rays meet. It is placed on the wheel center.
        private const int StageW = 1440;
        private const int StageH = 810;
        private const int StageFocusX = 720;
        private const int StageFocusY = 394;

        // the TUMBLE panel: where it sits, measured from the top left corner of the game panel.
        // It is on the right of the grid, over the lighthouse, so it is outside the game panel itself.
        private const int TumbleX = 800;
        private const int TumbleY = 269;
        private const int TumbleW = 200;
        private const int TumbleH = 126;

        // the TUMBLE panel flies to the "Free spins win" plate when the bonus wheel comes up
        private const int FlyDelay = 0;       // wait after the wheel screen appears, in milliseconds (0 = it leaves right away)
        private const int FlyTime = 550;      // how long the flight takes
        private const int LandPopTime = 300;  // the plate text pops when the panel lands
        private const int FlyArc = 70;        // how high the panel curves up while it flies, in pixels

        // ----- state -----

        private readonly System.Windows.Forms.Timer flyTimer = new System.Windows.Forms.Timer();
        private readonly Stopwatch flyClock = new Stopwatch();
        private Point flyFrom, flyTo;
        private bool flyLanded;
        private TumblePanel tumblePanel;
        private Image bannerImage;
        private Image stageImage;
        private bool inBonus;        // true from the 3 gloves until the wheel is finished
        private bool bonusBusy;      // true while a message or the wheel is on screen
        private int freeSpinsLeft;
        private decimal bonusBet;    // the bet that started the feature
        private decimal bonusWin;    // total won in the free spins, before the wheel
        private decimal bonusCost;   // what a bought bonus cost (0 when the gloves landed by themselves)

        private int wheelSlot;       // slice picked for this wheel spin
        private float wheelTarget;   // how many degrees the arrow turns in total

        private Image smallFrameImage;
        private Image wheelImage;
        private Image arrowImage;
        private SpinCounter spinCounter;
        private BonusOverlay bonusOverlay;

        private readonly System.Windows.Forms.Timer wheelTimer = new System.Windows.Forms.Timer();
        private readonly Stopwatch wheelClock = new Stopwatch();

        // ----- history (dbo.WinHistory, shown on the admin Win history screen) -----

        // saves one row in dbo.WinHistory
        private static void LogSpin(decimal bet, decimal win, bool freeSpin, bool bonus)
        {
            const string sql = @"INSERT INTO dbo.WinHistory (UserId, Bet, WinAmount, IsFreeSpin, IsBonus)
                                 VALUES (@uid, @bet, @win, @free, @bonus)";
            try
            {
                using (var conn = new SqlConnection(Session.ConnectionString))
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@uid", Session.UserId);
                    cmd.Parameters.AddWithValue("@bet", bet);
                    cmd.Parameters.AddWithValue("@win", win);
                    cmd.Parameters.AddWithValue("@free", freeSpin);
                    cmd.Parameters.AddWithValue("@bonus", bonus);
                    conn.Open();
                    cmd.ExecuteNonQuery();
                }
            }
            catch { } // the history must never stop the game
        }

        // one row for the whole feature: free spin total x wheel multiplier
        private void LogBonus(decimal total)
        {
            if (total > 0 || bonusCost > 0) LogSpin(bonusCost, total, false, true);
            bonusCost = 0;
        }

        // ----- setup (called from the frmMain constructor) -----

        private void LoadBonusImages()
        {
            string folder = FindImagesFolder();
            var missing = new List<string>();

            smallFrameImage = LoadImage(folder, "small_frame", CounterWidth, CounterHeight, missing);
            Bitmap wheel = LoadImage(folder, "wheel_bonus", WheelSize, WheelSize, missing);
            RemoveFaintPixels(wheel, 60); // otherwise its grain shows as a light square on the new background
            wheelImage = wheel;
            arrowImage = LoadImage(folder, "wheel_arrow", ArrowW, ArrowH, missing);
            buyBonusImage = LoadImage(folder, "buy_bonus_button", 256, 256, missing);
            bannerImage = LoadImage(folder, "free_spins_banner", BannerW, BannerH, missing);
            stageImage = LoadImage(folder, "most_background", StageW, StageH, missing);

            if (missing.Count > 0)
                MessageBox.Show("Could not find these images in the IMAGES folder:\n\n" +
                    string.Join("\n", missing));
        }

        // wheel_bonus.png has a very faint grain in its transparent area. On a light background that
        // shows as a square around the wheel, so every almost-transparent pixel is made fully transparent.
        private static void RemoveFaintPixels(Bitmap bitmap, int threshold)
        {
            var area = new Rectangle(0, 0, bitmap.Width, bitmap.Height);
            System.Drawing.Imaging.BitmapData data = bitmap.LockBits(area,
                System.Drawing.Imaging.ImageLockMode.ReadWrite,
                System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            try
            {
                byte[] bytes = new byte[data.Stride * data.Height];
                System.Runtime.InteropServices.Marshal.Copy(data.Scan0, bytes, 0, bytes.Length);
                for (int i = 3; i < bytes.Length; i += 4) // every 4th byte is the alpha (see-through) value
                    if (bytes[i] < threshold) bytes[i] = 0;
                System.Runtime.InteropServices.Marshal.Copy(bytes, 0, data.Scan0, bytes.Length);
            }
            finally
            {
                bitmap.UnlockBits(data);
            }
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
                Banner = bannerImage,
                Stage = stageImage,
                Visible = false
            };
            pnlGame.Controls.Add(bonusOverlay);
            bonusOverlay.BringToFront();

            // the TUMBLE panel is on the form, not in the game panel, because its spot is outside the game panel
            tumblePanel = new TumblePanel { Size = new Size(TumbleW, TumbleH), Visible = false };
            Controls.Add(tumblePanel);
            PlaceTumblePanel();
            tumblePanel.BringToFront();
            pnlGame.LocationChanged += (s, e) => PlaceTumblePanel(); // the game panel moves when the window changes size

            flyTimer.Interval = 15;
            flyTimer.Tick += FlyTimer_Tick;
            FormClosed += (s, e) => flyTimer.Dispose();

            wheelTimer.Interval = 15;
            wheelTimer.Tick += WheelTimer_Tick;
            FormClosed += (s, e) => wheelTimer.Dispose();
        }

        // keeps the TUMBLE panel at the same spot next to the game panel
        private void PlaceTumblePanel()
        {
            if (tumblePanel == null) return;
            tumblePanel.Location = new Point(pnlGame.Left + TumbleX, pnlGame.Top + TumbleY);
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
            tumblePanel.SetTotal(bonusWin, win > 0); // visual only: the running total of the free spins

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

            PlaceTumblePanel();
            bonusOverlay.ShowTumble = false;
            tumblePanel.SetTotal(0, false); // starts at 0.00
            tumblePanel.Visible = true;
            tumblePanel.BringToFront();

            // let the gloves pop for a moment, then show the message
            After(1000, () =>
            {
                ShowMessage("FREE SPINS", "", true); // the picture says "10 free spins"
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

        // banner = true shows the free_spins_banner picture instead of the title and subtitle text
        private void ShowMessage(string title, string subtitle, bool banner = false)
        {
            bonusOverlay.ShowWheel = false;
            bonusOverlay.ShowBanner = banner;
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
                LogBonus(0); // only saved when the bonus was bought (it cost money and paid nothing)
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
            bonusOverlay.Subtitle = ""; // the plate stays empty until the TUMBLE panel lands on it
            bonusOverlay.SubtitleScale = 1f;
            bonusOverlay.Footer = "";
            bonusOverlay.NeedleAngle = 0;
            bonusOverlay.Visible = true;
            bonusOverlay.BringToFront();
            bonusOverlay.Invalidate();

            After(FlyDelay, StartFlight);
        }

        // The TUMBLE panel on the right is outside the game panel, so it cannot fly over the wheel screen
        // as a normal control (a control only has the background of the form behind it, that is what
        // showed a box around it). From here the wheel screen draws the panel itself, so there is
        // nothing behind it to get wrong.
        private void StartFlight()
        {
            // the flight is measured inside the game panel, from the middle of the panel
            flyFrom = new Point(670, 250);
            flyTo = new Point(390, 632); // the middle of the plate under the wheel
            flyLanded = false;

            tumblePanel.Visible = false;
            bonusOverlay.TumbleTotal = bonusWin;
            bonusOverlay.TumbleCenter = flyFrom;
            bonusOverlay.TumbleScale = 1f;
            bonusOverlay.ShowTumble = true;
            bonusOverlay.Invalidate();

            flyClock.Restart();
            flyTimer.Start();
        }

        private void FlyTimer_Tick(object sender, EventArgs e)
        {
            long t = flyClock.ElapsedMilliseconds;

            if (t < FlyTime)
            {
                // slow start, fast middle, slow landing, with a curve upwards
                double p = (double)t / FlyTime;
                double eased = p < 0.5 ? 2 * p * p : 1 - Math.Pow(-2 * p + 2, 2) / 2;

                float x = (float)(flyFrom.X + (flyTo.X - flyFrom.X) * eased);
                float y = (float)(flyFrom.Y + (flyTo.Y - flyFrom.Y) * eased - Math.Sin(Math.PI * eased) * FlyArc);
                bonusOverlay.TumbleCenter = new PointF(x, y);
                bonusOverlay.TumbleScale = 1f - 0.4f * (float)eased; // gets smaller, like it drops into the plate
                bonusOverlay.Invalidate();
                return;
            }

            if (!flyLanded)
            {
                // landed: the panel is gone and the plate shows the total
                flyLanded = true;
                bonusOverlay.ShowTumble = false;
                bonusOverlay.Subtitle = "Free spins win: " + bonusWin.ToString("N2");
                bonusOverlay.Invalidate();
            }

            double q = (double)(t - FlyTime) / LandPopTime;
            if (q < 1)
            {
                bonusOverlay.SubtitleScale = 1f + 0.18f * (float)Math.Sin(Math.PI * q); // the text pops
                bonusOverlay.InvalidatePlate();
                return;
            }

            flyTimer.Stop();
            flyClock.Stop();
            bonusOverlay.SubtitleScale = 1f;
            bonusOverlay.InvalidatePlate();

            // a short pause, then the arrow starts to spin
            After(250, () =>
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
            LogBonus(total);    // one history row with the whole bonus win, so it counts as one big win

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
            tumblePanel.Visible = false;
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
        private readonly InkReadout lblBuyBet = new InkReadout();   // "Bet" and the current bet
        private readonly InkReadout lblBuyCost = new InkReadout();  // "Cost" of the bonus at that bet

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

            // the panel opens above the button as a riveted plate, like the settings menu
            // (same width as the menu pages, its bottom edge stays at 548)
            var panel = new PlatePanel
            {
                Bounds = new Rectangle(14, 264, 280, 284),
                Visible = false
            };

            Label title = MakeLabel(panel, "Buy Bonus", 14, 22, 252, 28, 15, FontStyle.Regular,
                ContentAlignment.MiddleCenter);
            title.Font = Ink.Heavy(15);

            // top box = the bet, bottom box = what the bonus costs
            lblBuyBet.Location = new Point(22, 58);
            lblBuyBet.Size = new Size(236, 44);
            panel.Controls.Add(lblBuyBet);

            lblBuyCost.Location = new Point(22, 110);
            lblBuyCost.Size = new Size(236, 44);
            panel.Controls.Add(lblBuyCost);

            // minus, the big buy button, plus
            btnBuyDown = new RoundButton(ButtonIcon.Minus);
            PlaceInPanel(panel, btnBuyDown, 56, 214, 52);
            btnBuyDown.Click += (s, e) => ChangeBet(-1);

            btnBuyConfirm = new ImageButton { Picture = buyBonusImage };
            PlaceInPanel(panel, btnBuyConfirm, 140, 214, 96);
            btnBuyConfirm.Click += (s, e) => BuyBonus();

            btnBuyUp = new RoundButton(ButtonIcon.Plus);
            PlaceInPanel(panel, btnBuyUp, 224, 214, 52);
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
            lblBuyBet.Set("Bet", FormatAmount(bet));
            lblBuyCost.Set("Cost", (bet * BuyBonusMultiplier).ToString("N2"));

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
            bonusCost = cost; // saved in the history with the bonus row, see LogBonus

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

        // The TUMBLE panel: a riveted plate (CartoonUI.RivetFrame) with the word TUMBLE and the total
        // of all free spin wins so far. The number pops a little every time a win is added.
        private class TumblePanel : Control
        {
            private decimal total;
            private readonly System.Windows.Forms.Timer popTimer = new System.Windows.Forms.Timer();
            private readonly Stopwatch popClock = new Stopwatch();
            private const int TumblePopTime = 350; // milliseconds

            public TumblePanel()
            {
                SetStyle(ControlStyles.SupportsTransparentBackColor | ControlStyles.UserPaint |
                         ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
                SetStyle(ControlStyles.Selectable, false);
                BackColor = Color.Transparent;
                TabStop = false;

                popTimer.Interval = 15;
                popTimer.Tick += (s, e) =>
                {
                    if (popClock.ElapsedMilliseconds >= TumblePopTime)
                    {
                        popTimer.Stop();
                        popClock.Stop();
                    }
                    Invalidate();
                };
            }

            protected override void Dispose(bool disposing)
            {
                if (disposing) popTimer.Dispose();
                base.Dispose(disposing);
            }

            // pop = true makes the number grow and shrink back once
            public void SetTotal(decimal value, bool pop)
            {
                total = value;
                if (pop)
                {
                    popClock.Restart();
                    popTimer.Start();
                }
                Invalidate();
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                base.OnPaint(e);

                float numberScale = 1;
                if (popClock.IsRunning)
                {
                    double p = Math.Min(1, popClock.ElapsedMilliseconds / (double)TumblePopTime);
                    numberScale = 1 + 0.22f * (float)Math.Sin(Math.PI * p);
                }

                DrawTumblePlate(e.Graphics, Size, total, numberScale);
            }

            // The plate itself. The wheel screen uses this too, to draw the panel while it flies.
            public static void DrawTumblePlate(Graphics g, Size size, decimal total, float numberScale)
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                CartoonUI.RivetFrame(g, size, 0.5f);

                // the word TUMBLE
                using (var titleFont = CartoonUI.CartoonFont(30))
                    CartoonUI.OutlinedText(g, "TUMBLE", titleFont, new RectangleF(0, 16, size.Width - 6, 36), 0.45f);

                // the total, in the biggest size that fits inside the plate
                string text = total.ToString("N2");
                float pixels = 46;
                Font font = CartoonUI.CartoonFont(pixels);
                while (pixels > 18 && g.MeasureString(text, font).Width > 150)
                {
                    font.Dispose();
                    pixels -= 2;
                    font = CartoonUI.CartoonFont(pixels);
                }

                // grows from the middle of the number while it pops
                var area = new RectangleF(0, 52, size.Width - 6, 56);
                float mx = area.X + area.Width / 2, my = area.Y + area.Height / 2;

                GraphicsState state = g.Save();
                g.TranslateTransform(mx, my);
                g.ScaleTransform(numberScale, numberScale);
                g.TranslateTransform(-mx, -my);
                CartoonUI.OutlinedText(g, text, font, area, 0.55f);
                g.Restore(state);
                font.Dispose();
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
            public Image Banner;      // the "10 FREE SPINS" picture
            public Image Stage;       // the sunburst picture behind the wheel
            public bool ShowBanner;   // true = draw the picture instead of the message text
            public float SubtitleScale = 1f; // above 1 makes the plate text bigger for a moment (the pop)

            // the TUMBLE panel while it flies to the plate (drawn here, see StartFlight)
            public bool ShowTumble;
            public PointF TumbleCenter;     // middle of the panel, inside this screen
            public float TumbleScale = 1f;
            public decimal TumbleTotal;

            public BonusOverlay()
            {
                SetStyle(ControlStyles.Opaque | ControlStyles.UserPaint |
                         ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
                TabStop = false;
            }

            // redraw only the plate under the wheel
            public void InvalidatePlate()
            {
                Invalidate(new Rectangle(120, 578, 540, 122));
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

                if (Stage != null)
                {
                    // the sunburst picture, its rays come out of the middle of the screen
                    g.DrawImage(Stage, Width / 2 - StageFocusX, WheelCenterY - StageFocusY, StageW, StageH);
                }
                else
                {
                    // picture missing: the game panel's own background, made darker
                    Image back = Parent == null ? null : Parent.BackgroundImage;
                    if (back != null) g.DrawImage(back, 0, 0, Width, Height);
                    else g.Clear(Color.Gray);
                    using (var dim = new SolidBrush(Color.FromArgb(190, 0, 0, 0)))
                        g.FillRectangle(dim, ClientRectangle);
                }

                if (!ShowWheel)
                {
                    if (ShowBanner && Banner != null)
                    {
                        // the "10 FREE SPINS" picture
                        g.DrawImage(Banner, (Width - BannerW) / 2f, (Height - BannerH) / 2f, BannerW, BannerH);
                    }
                    else
                    {
                        // a title in the lettering of the pop-up windows, and the line under it on a plate
                        using (var titleFont = CartoonUI.CartoonFont(64))
                            CartoonUI.OutlinedText(g, Title, titleFont, new RectangleF(0, 230, Width, 120), 1f);
                        DrawPlate(g, new Rectangle(190, 370, 400, 80), Subtitle, "", 1f);
                    }
                }
                else
                {
                    // title in the same lettering as the pop-up windows (CartoonUI.cs)
                    using (var titleFont = CartoonUI.CartoonFont(60))
                        CartoonUI.OutlinedText(g, Title, titleFont, new RectangleF(0, 10, Width, 90), 1f);

                    float cx = Width / 2f;

                    // soft shadow under the wheel
                    using (var shade = new SolidBrush(Color.FromArgb(70, 20, 20, 20)))
                        g.FillEllipse(shade, cx - WheelSize * 0.44f + 10, WheelCenterY - WheelSize * 0.44f + 16,
                            WheelSize * 0.88f, WheelSize * 0.88f);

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

                    // riveted plate under the wheel with the free spin win and, at the end, the result
                    DrawPlate(g, new Rectangle(130, 588, 520, 100), Subtitle, Footer, SubtitleScale);

                    // the flying TUMBLE panel, on top of everything
                    if (ShowTumble)
                    {
                        GraphicsState flying = g.Save();
                        g.TranslateTransform(TumbleCenter.X, TumbleCenter.Y);
                        g.ScaleTransform(TumbleScale, TumbleScale);
                        g.TranslateTransform(-TumbleW / 2f, -TumbleH / 2f);
                        TumblePanel.DrawTumblePlate(g, new Size(TumbleW, TumbleH), TumbleTotal, 1f);
                        g.Restore(flying);
                    }
                }

                // ink border around the whole screen, like the menus
                using (var border = new Pen(CartoonUI.Ink, 6))
                    g.DrawRectangle(border, 1, 1, Width - 3, Height - 3);
            }

            // CartoonUI.RivetFrame as a plate with one or two lines of text inside
            private static void DrawPlate(Graphics g, Rectangle plate, string top, string bottom, float textScale)
            {
                const float scale = 0.4f; // makes the frame edge and rivets small enough for a plate

                GraphicsState state = g.Save();
                g.TranslateTransform(plate.X, plate.Y);
                CartoonUI.RivetFrame(g, plate.Size, scale);
                g.Restore(state);

                var text = new RectangleF(plate.X + 18, plate.Y + 12, plate.Width - 41, plate.Height - 29);
                bool two = !string.IsNullOrEmpty(bottom);

                // the text grows from its middle while it pops
                GraphicsState textState = g.Save();
                if (textScale != 1f)
                {
                    float mx = text.X + text.Width / 2, my = text.Y + text.Height / 2;
                    g.TranslateTransform(mx, my);
                    g.ScaleTransform(textScale, textScale);
                    g.TranslateTransform(-mx, -my);
                }

                using (var small = CartoonUI.CartoonFont(24))
                using (var big = CartoonUI.CartoonFont(36))
                using (var brush = new SolidBrush(CartoonUI.Ink))
                using (var format = new StringFormat
                {
                    Alignment = StringAlignment.Center,
                    LineAlignment = StringAlignment.Center
                })
                {
                    if (!two)
                    {
                        g.DrawString(top, small, brush, text, format);
                    }
                    else
                    {
                        var upper = new RectangleF(text.X, text.Y, text.Width, text.Height * 0.40f);
                        var lower = new RectangleF(text.X, text.Y + text.Height * 0.40f, text.Width, text.Height * 0.60f);
                        g.DrawString(top, small, brush, upper, format);
                        g.DrawString(bottom, big, brush, lower, format);
                    }
                }

                g.Restore(textState);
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