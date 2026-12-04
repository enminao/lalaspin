using System;
using System.Diagnostics;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace lalaspin
{
    // Auto spin: the round button next to fast spin opens a plate panel with the number of spins.
    // Pick a preset or type your own amount, press Start. The game then spins by itself.
    // Click the auto spin button again (or the spin button, or Space) to stop.
    public partial class frmMain
    {
        private static readonly int[] AutoPresets = { 10, 25, 50, 75, 100, 200, 500, 1000 };
        private const int MaxAutoSpins = 10000;

        private readonly RoundButton btnAuto = new RoundButton(ButtonIcon.Auto);
        private readonly Panel pnlAuto = new PlatePanel();
        private readonly PlateField txtAuto = new PlateField();
        private readonly Label lblAutoError = new Label();
        private readonly Label lblAutoLeft = new Label(); // "Left: 37" above the button while it runs
        private readonly System.Windows.Forms.Timer autoTimer = new System.Windows.Forms.Timer();
        private readonly Stopwatch autoIdle = new Stopwatch(); // time since the game stood still
        private int autoLeft;    // spins still to play, 0 = auto spin is off
        private int spinsDone;   // goes up by one for every spin that really started (see Spin)

        private bool AutoPanelOpen { get { return pnlAuto.Visible; } }
        private bool AutoRunning { get { return autoLeft > 0; } }

        // ---------- building ----------

        // called from BuildBottomBar
        private void BuildAutoSpin()
        {
            AddRoundButton(btnAuto, 710, 625, 66); // mirrors the settings button
            btnAuto.Click += (s, e) =>
            {
                if (AutoRunning) { StopAuto(); return; } // a click while it runs = stop
                if (inBonus) return;                     // no menu during free spins
                ShowAutoPanel(!AutoPanelOpen);
            };

            // small counter above the button, inside the white box
            lblAutoLeft.Location = new Point(670, 563);
            lblAutoLeft.Size = new Size(80, 20);
            lblAutoLeft.BackColor = Color.Transparent;
            lblAutoLeft.ForeColor = MenuInk;
            lblAutoLeft.Font = new Font("Segoe UI", 9, FontStyle.Bold);
            lblAutoLeft.TextAlign = ContentAlignment.MiddleCenter;
            pnlGame.Controls.Add(lblAutoLeft);

            // plate panel 280 wide like the other plates, bottom edge at 548, right edge on the white box (766)
            pnlAuto.Bounds = new Rectangle(486, 200, 280, 348);
            pnlAuto.BackColor = MenuPaper;
            pnlAuto.Visible = false;
            pnlGame.Controls.Add(pnlAuto);

            MakeLabel(pnlAuto, "Auto Spin", 14, 22, 252, 30, 17, FontStyle.Regular,
                ContentAlignment.MiddleCenter).Font = Ink.Heavy(17);

            MakeLabel(pnlAuto, "Number of spins", 22, 60, 236, 20, 10, FontStyle.Bold,
                ContentAlignment.MiddleLeft);

            // 4 x 2 presets, 53 wide and 8 apart = 236 (x 22 to 258). Clicking one fills the text box.
            for (int i = 0; i < AutoPresets.Length; i++)
            {
                int amount = AutoPresets[i];
                var preset = new InkButton(false)
                {
                    Text = amount.ToString(),
                    Location = new Point(22 + (i % 4) * 61, 84 + (i / 4) * 46),
                    Size = new Size(53, 42)
                };
                preset.Click += (s, e) =>
                {
                    txtAuto.Text = amount.ToString();
                    lblAutoError.Text = "";
                    txtAuto.Focus();
                };
                pnlAuto.Controls.Add(preset);
            }

            MakeLabel(pnlAuto, "Or type your own", 22, 184, 236, 20, 10, FontStyle.Bold,
                ContentAlignment.MiddleLeft);

            txtAuto.Location = new Point(22, 206);
            txtAuto.Size = new Size(236, 48);
            txtAuto.KeyPress += (s, e) =>
            {
                // digits only (Backspace is a control character, so it still works)
                if (!char.IsControl(e.KeyChar) && !char.IsDigit(e.KeyChar)) e.Handled = true;
            };
            txtAuto.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    StartAutoFromPanel();
                    e.SuppressKeyPress = true;
                }
            };
            pnlAuto.Controls.Add(txtAuto);

            lblAutoError.Location = new Point(22, 256);
            lblAutoError.Size = new Size(236, 18);
            lblAutoError.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            lblAutoError.ForeColor = Color.FromArgb(170, 30, 30);
            pnlAuto.Controls.Add(lblAutoError);

            // Back (paper) on the left, Start (dark) on the right, same as the other plate pages
            var back = new InkButton(false) { Text = "Back", Location = new Point(22, 282), Size = new Size(88, 48) };
            back.Click += (s, e) => ShowAutoPanel(false);
            pnlAuto.Controls.Add(back);

            var start = new InkButton(true) { Text = "Start", Location = new Point(118, 282), Size = new Size(140, 48) };
            start.Click += (s, e) => StartAutoFromPanel();
            pnlAuto.Controls.Add(start);

            autoTimer.Interval = 100;
            autoTimer.Tick += AutoTimer_Tick;
            FormClosed += (s, e) => autoTimer.Dispose();
        }

        // ---------- showing and hiding ----------

        private void ShowAutoPanel(bool show)
        {
            if (show)
            {
                ShowSettings(false); // only one menu open at a time
                ShowBuyPanel(false);
                lblAutoError.Text = "";
                pnlAuto.Visible = true;
                pnlAuto.BringToFront();
                txtAuto.Focus();
            }
            else
            {
                pnlAuto.Visible = false;
                txtAuto.Clear();
                lblAutoError.Text = "";
                spinButton.Focus(); // so Space spins again right away
            }

            btnAuto.Active = show || AutoRunning; // white while the panel is open or auto spin runs
            btnAuto.Invalidate();
        }

        // ---------- start and stop ----------

        private void StartAutoFromPanel()
        {
            int count;
            if (!int.TryParse(txtAuto.Text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out count)
                || count < 1 || count > MaxAutoSpins)
            {
                lblAutoError.Text = "Enter 1 to " + MaxAutoSpins.ToString("N0") + " spins";
                txtAuto.Focus();
                return;
            }

            autoLeft = count;
            autoIdle.Reset();
            ShowAutoPanel(false);
            UpdateAutoLabel();
            btnAuto.Active = true;
            btnAuto.Invalidate();
            autoTimer.Start();
        }

        private void StopAuto()
        {
            if (!AutoRunning && !autoTimer.Enabled) return;
            autoLeft = 0;
            autoTimer.Stop();
            autoIdle.Reset();
            UpdateAutoLabel();
            btnAuto.Active = AutoPanelOpen;
            btnAuto.Invalidate();
        }

        private void UpdateAutoLabel()
        {
            lblAutoLeft.Text = AutoRunning ? "Left: " + autoLeft.ToString("N0") : "";
        }

        // Every 100 ms: if the game stands still, start the next spin.
        private void AutoTimer_Tick(object sender, EventArgs e)
        {
            // wait while a spin, free spins or the bonus wheel are running
            if (spinning || inBonus) { autoIdle.Reset(); return; }

            if (!AutoRunning) { StopAuto(); return; } // the last spin has finished

            // menus pause auto spin, it continues when they close
            if (pnlSettings.Visible || BuyPanelOpen || AutoPanelOpen) { autoIdle.Reset(); return; }

            if (Session.Balance < Bets[betIndex])
            {
                StopAuto();
                lblWin.Text = "Auto stopped: not enough balance";
                return;
            }

            // a short rest so the player can see the win effect (and the free spins can start)
            if (!autoIdle.IsRunning) { autoIdle.Restart(); return; }
            if (autoIdle.ElapsedMilliseconds < (fastSpin ? 300 : 700)) return;

            int before = spinsDone;
            Spin(true);
            if (spinsDone != before) // the spin really started
            {
                autoLeft--;
                UpdateAutoLabel();
                autoIdle.Reset();
            }
        }
    }
}