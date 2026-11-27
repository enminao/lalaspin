using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace lalaspin
{
    // The settings menu: Top Up, Withdraw, How to Play, History and Exit.
    // pnlSettings (declared in frmMain.cs) is the frame. Inside it there are four pages
    // and only one is visible at a time: the menu list, top up, the QR page and withdraw.
    // The exit popup and the withdraw popup are separate panels in the middle of the game.
    public partial class frmMain
    {
        private static readonly Color MenuInk = Color.FromArgb(30, 30, 30);
        private static readonly Color MenuPaper = Color.FromArgb(245, 245, 245);

        private readonly Panel pageMenu = new Panel();
        private readonly Panel pageTopUp = new Panel();
        private readonly Panel pageQr = new Panel();
        private readonly Panel pageWithdraw = new Panel();
        private readonly Panel pageHistory = new Panel();
        private readonly ListView lvHistory = new ListView();    // the 20 latest wins, it scrolls by itself
        private readonly Label lblHistoryNote = new Label();
        private readonly Panel pageHowTo = new Panel();          // as big as the slot board
        private readonly Label[] lblHowToPay = new Label[10];    // index = symbol number 1 to 9
        private Label lblHowToBet;                               // "Wins shown are for your current bet of 5"
        private readonly Panel pnlConfirm = new Panel();         // "Exit game?" popup
        private readonly Panel pnlWithdrawConfirm = new Panel(); // "Withdraw 1000?" popup

        private readonly TextBox txtTopUp = new TextBox();
        private readonly Label lblTopUpError = new Label();
        private decimal topUpAmount; // typed on the top up page, added when "Continue to App" is clicked
        private Label lblPay;        // "Pay 1000" at the top of the QR page
        private Label lblPhone;      // the user's contact number on the top up page

        private readonly TextBox txtWithdraw = new TextBox();
        private readonly Label lblWithdrawError = new Label();
        private decimal withdrawAmount; // typed on the withdraw page, taken from the balance after "Yes"
        private Label lblWithdrawPhone;        // the user's contact number on the withdraw page
        private Label lblWithdrawPhoneConfirm; // the user's contact number in the withdraw popup
        private Label lblWithdrawTitle;        // "Withdraw 1000?" in the withdraw popup
        private Image gcashLogo;               // loaded once, used on the pages and in the withdraw popup

        // ---------- building ----------

        // called from BuildBottomBar, same name as before
        private void BuildSettings()
        {
            pnlSettings.Location = new Point(14, 296);
            pnlSettings.Size = new Size(260, 252);
            pnlSettings.BackColor = MenuPaper;
            pnlSettings.Visible = false;
            pnlSettings.Paint += (s, e) => DrawFrame(e.Graphics, pnlSettings, false);
            pnlSettings.Resize += (s, e) => pnlSettings.Invalidate(); // the frame changes size for How to Play
            pnlGame.Controls.Add(pnlSettings);
            pnlSettings.BringToFront(); // above the slot frame

            // the pages sit inside the frame and leave the outline visible
            foreach (Panel page in new[] { pageMenu, pageTopUp, pageQr, pageWithdraw, pageHistory, pageHowTo })
            {
                page.Location = new Point(4, 4);
                page.Size = new Size(252, 244);
                page.BackColor = MenuPaper;
                pnlSettings.Controls.Add(page);
            }

            BuildMenuPage();
            BuildTopUpPage();   // also builds the QR page and the withdraw page, they share the images
            BuildHowToPage();
            BuildHistoryPage();
            BuildExitPopup();
            BuildWithdrawPopup();
            ShowPage(pageMenu);
        }

        private void BuildMenuPage()
        {
            var btnTopUp = MakeMenuButton(pageMenu, "Top Up", 16, 16, 220, 36);
            btnTopUp.Click += (s, e) => ShowPage(pageTopUp);

            var btnWithdraw = MakeMenuButton(pageMenu, "Withdraw", 16, 60, 220, 36);
            btnWithdraw.Click += (s, e) => ShowPage(pageWithdraw);

            var btnHowTo = MakeMenuButton(pageMenu, "How to Play", 16, 104, 220, 36);
            btnHowTo.Click += (s, e) => ShowPage(pageHowTo);

            var btnHistory = MakeMenuButton(pageMenu, "History", 16, 148, 220, 36);
            btnHistory.Click += (s, e) => ShowPage(pageHistory);

            var btnExit = MakeMenuButton(pageMenu, "Exit", 16, 192, 220, 36);
            btnExit.Click += (s, e) => ShowExitPopup(true);
        }

        private void BuildTopUpPage()
        {
            string folder = FindImagesFolder();
            var missing = new List<string>();
            gcashLogo = LoadImage(folder, "GCash_logo", 214, 120, missing);
            Image qrImage = LoadImage(folder, "Rickrolling_QR_code", 360, 360, missing);
            if (missing.Count > 0)
                MessageBox.Show("Could not find these images in the IMAGES folder:\n\n" +
                    string.Join("\n", missing));

            // logo and the user's contact number
            pageTopUp.Controls.Add(new PictureBox
            {
                Location = new Point(14, 14),
                Size = new Size(107, 60),
                Image = gcashLogo,
                SizeMode = PictureBoxSizeMode.Zoom
            });
            lblPhone = MakeLabel(pageTopUp, "", 126, 29, 122, 30, 11, FontStyle.Bold, ContentAlignment.MiddleLeft);

            // amount
            MakeLabel(pageTopUp, "Amount:", 12, 94, 70, 24, 10, FontStyle.Bold, ContentAlignment.MiddleLeft);
            txtTopUp.Location = new Point(82, 92);
            txtTopUp.Size = new Size(154, 28);
            txtTopUp.Font = new Font("Segoe UI", 11);
            txtTopUp.TabStop = false;
            txtTopUp.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    TopUpContinue();
                    e.SuppressKeyPress = true;
                }
            };
            pageTopUp.Controls.Add(txtTopUp);

            lblTopUpError.Location = new Point(12, 124);
            lblTopUpError.Size = new Size(228, 20);
            lblTopUpError.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            lblTopUpError.ForeColor = Color.FromArgb(170, 30, 30);
            pageTopUp.Controls.Add(lblTopUpError);

            var btnContinue = MakeMenuButton(pageTopUp, "Continue", 46, 152, 160, 38);
            btnContinue.Click += (s, e) => TopUpContinue();

            var btnBack = MakeMenuButton(pageTopUp, "Back", 12, 206, 80, 28);
            btnBack.Click += (s, e) => ShowPage(pageMenu);

            // these pages use the same loaded images, so they are built from here
            BuildQrPageContent(qrImage);
            BuildWithdrawPage(gcashLogo);
        }

        private void BuildQrPageContent(Image qrImage)
        {
            // the amount to pay, filled in when the user clicks Continue on the top up page
            lblPay = MakeLabel(pageQr, "Pay 0", 0, 8, 252, 28, 14, FontStyle.Bold,
                ContentAlignment.MiddleCenter);

            pageQr.Controls.Add(new PictureBox
            {
                Location = new Point(56, 40),
                Size = new Size(140, 140),
                Image = qrImage,
                SizeMode = PictureBoxSizeMode.Zoom
            });

            // clickable text, it does not open anything, it only adds the amount
            var lblContinueApp = MakeLabel(pageQr, "Continue to App", 0, 184, 252, 24, 11,
                FontStyle.Bold | FontStyle.Underline, ContentAlignment.MiddleCenter);
            lblContinueApp.ForeColor = Color.FromArgb(0, 90, 200);
            lblContinueApp.Cursor = Cursors.Hand;
            lblContinueApp.Click += (s, e) => ContinueToApp();

            var btnBack = MakeMenuButton(pageQr, "Back", 12, 212, 80, 26);
            btnBack.Click += (s, e) => ShowPage(pageTopUp);
        }

        // logo and contact number, "Enter Amount:" with a text box, and a Confirm button
        private void BuildWithdrawPage(Image gcashLogo)
        {
            pageWithdraw.Controls.Add(new PictureBox
            {
                Location = new Point(14, 14),
                Size = new Size(107, 60),
                Image = gcashLogo,
                SizeMode = PictureBoxSizeMode.Zoom
            });
            lblWithdrawPhone = MakeLabel(pageWithdraw, "", 126, 29, 122, 30, 11, FontStyle.Bold,
                ContentAlignment.MiddleLeft);

            MakeLabel(pageWithdraw, "Enter Amount:", 8, 94, 98, 24, 10, FontStyle.Bold, ContentAlignment.MiddleLeft);
            txtWithdraw.Location = new Point(106, 92);
            txtWithdraw.Size = new Size(130, 28);
            txtWithdraw.Font = new Font("Segoe UI", 11);
            txtWithdraw.TabStop = false;
            txtWithdraw.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    WithdrawContinue();
                    e.SuppressKeyPress = true;
                }
            };
            pageWithdraw.Controls.Add(txtWithdraw);

            lblWithdrawError.Location = new Point(12, 124);
            lblWithdrawError.Size = new Size(228, 20);
            lblWithdrawError.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            lblWithdrawError.ForeColor = Color.FromArgb(170, 30, 30);
            pageWithdraw.Controls.Add(lblWithdrawError);

            var btnConfirm = MakeMenuButton(pageWithdraw, "Confirm", 46, 152, 160, 38);
            btnConfirm.Click += (s, e) => WithdrawContinue();

            var btnBack = MakeMenuButton(pageWithdraw, "Back", 12, 206, 80, 28);
            btnBack.Click += (s, e) => ShowPage(pageMenu);
        }

        // title and Back on top, then a list of the 20 latest wins. The list shows its own scroll bar
        // when there are more rows than fit.
        private void BuildHistoryPage()
        {
            var btnBack = MakeMenuButton(pageHistory, "Back", 8, 6, 64, 26);
            btnBack.Click += (s, e) => ShowPage(pageMenu);

            MakeLabel(pageHistory, "History", 80, 6, 92, 26, 13, FontStyle.Bold, ContentAlignment.MiddleCenter);

            lblHistoryNote.Location = new Point(8, 34);
            lblHistoryNote.Size = new Size(236, 18);
            lblHistoryNote.Font = new Font("Segoe UI", 9, FontStyle.Italic);
            lblHistoryNote.ForeColor = MenuInk;
            lblHistoryNote.TextAlign = ContentAlignment.MiddleCenter;
            pageHistory.Controls.Add(lblHistoryNote);

            lvHistory.Location = new Point(8, 56);
            lvHistory.Size = new Size(236, 180);
            lvHistory.View = View.Details;
            lvHistory.HeaderStyle = ColumnHeaderStyle.Nonclickable;
            lvHistory.FullRowSelect = true;
            lvHistory.MultiSelect = false;
            lvHistory.BorderStyle = BorderStyle.FixedSingle;
            lvHistory.BackColor = MenuPaper;
            lvHistory.ForeColor = MenuInk;
            lvHistory.Font = new Font("Segoe UI", 9);
            lvHistory.TabStop = false;
            lvHistory.Columns.Add("Time", 94);
            lvHistory.Columns.Add("Bet", 52, HorizontalAlignment.Right);
            lvHistory.Columns.Add("Win", 66, HorizontalAlignment.Right);
            // rows are only for reading, so they never stay highlighted
            lvHistory.ItemSelectionChanged += (s, e) => { if (e.IsSelected) e.Item.Selected = false; };
            pageHistory.Controls.Add(lvHistory);
        }

        // fills the list with the 20 latest wins of the player, newest first
        private void LoadHistory()
        {
            List<WinRecord> wins = Session.GetLatestWins(20);

            lvHistory.BeginUpdate();
            lvHistory.Items.Clear();
            if (wins != null)
            {
                foreach (WinRecord w in wins)
                {
                    var item = new ListViewItem(w.WonAt.ToString("dd MMM HH:mm", CultureInfo.CurrentCulture));
                    item.SubItems.Add(w.FreeSpin ? "Free" : FormatAmount(w.Bet)); // free spins cost nothing
                    item.SubItems.Add(w.Win.ToString("N2"));
                    lvHistory.Items.Add(item);
                }
            }
            lvHistory.EndUpdate();

            lblHistoryNote.Text = wins == null ? "Could not load history"
                                : wins.Count == 0 ? "No wins yet"
                                : "Your " + wins.Count + " latest wins";
        }

        // rules text at the top, the 9 symbols with their wins in the middle, the scatter at the bottom.
        // The page is laid out for the size of the slot board inside its frame: 608 x 481.
        private void BuildHowToPage()
        {
            var btnBack = MakeMenuButton(pageHowTo, "Back", 8, 6, 70, 26);
            btnBack.Click += (s, e) => ShowPage(pageMenu);

            MakeLabel(pageHowTo, "HOW TO PLAY", 84, 6, 440, 26, 15, FontStyle.Bold, ContentAlignment.MiddleCenter);

            MakeLabel(pageHowTo,
                "Symbols pay anywhere on the screen. The total number of the same symbol " +
                "on the screen at the end of a spin decides the value of the win.",
                24, 34, 560, 40, 10, FontStyle.Regular, ContentAlignment.MiddleCenter);

            lblHowToBet = MakeLabel(pageHowTo, "", 24, 72, 560, 18, 9, FontStyle.Italic,
                ContentAlignment.MiddleCenter);

            // 3 x 3 symbols, the best paying symbol first (symbol 9 down to symbol 1)
            const int cellWidth = 202;
            const int cellHeight = 104;
            for (int i = 0; i < 9; i++)
            {
                int symbol = 9 - i;
                int cellX = (i % 3) * cellWidth;
                int cellY = 94 + (i / 3) * cellHeight;

                pageHowTo.Controls.Add(new PictureBox
                {
                    Location = new Point(cellX + (cellWidth - 44) / 2, cellY),
                    Size = new Size(44, 44),
                    Image = symbolImages[symbol],
                    SizeMode = PictureBoxSizeMode.Zoom
                });

                lblHowToPay[symbol] = MakeLabel(pageHowTo, "", cellX, cellY + 46, cellWidth, 52, 9.5f,
                    FontStyle.Bold, ContentAlignment.TopCenter);
            }

            // the scatter
            pageHowTo.Controls.Add(new PictureBox
            {
                Location = new Point(70, 412),
                Size = new Size(56, 56),
                Image = symbolImages[Scatter],
                SizeMode = PictureBoxSizeMode.Zoom
            });
            MakeLabel(pageHowTo, "This is the SCATTER symbol.", 142, 410, 420, 22, 10.5f, FontStyle.Bold,
                ContentAlignment.MiddleLeft);
            MakeLabel(pageHowTo,
                "Land 3 gloves anywhere on the screen to activate the Scatter game. " +
                "Gloves pay nothing by themselves, and free spins cost nothing.",
                142, 432, 420, 40, 9.5f, FontStyle.Regular, ContentAlignment.TopLeft);
        }

        // shows the wins for the bet that is selected right now, so the numbers match what the player can win
        private void UpdateHowToValues()
        {
            decimal bet = Bets[betIndex];
            lblHowToBet.Text = "Wins shown are for your current bet of " + FormatAmount(bet);

            for (int symbol = 1; symbol <= 9; symbol++)
            {
                double[] pay = PayTable[symbol - 1]; // { 8-9, 10-11, 12+ }
                lblHowToPay[symbol].Text =
                    "12+  " + (bet * (decimal)pay[2]).ToString("N2") + Environment.NewLine +
                    "10 - 11  " + (bet * (decimal)pay[1]).ToString("N2") + Environment.NewLine +
                    "8 - 9  " + (bet * (decimal)pay[0]).ToString("N2");
            }
        }

        // the confirmation popup, same panel style as the settings menu with an extra thin line inside
        private void BuildExitPopup()
        {
            pnlConfirm.Size = new Size(380, 190);
            pnlConfirm.Location = new Point((pnlGame.Width - pnlConfirm.Width) / 2, 240);
            pnlConfirm.BackColor = MenuPaper;
            pnlConfirm.Visible = false;
            pnlConfirm.Paint += (s, e) => DrawFrame(e.Graphics, pnlConfirm, true);

            MakeLabel(pnlConfirm, "Exit game?", 20, 20, 340, 32, 15, FontStyle.Bold, ContentAlignment.MiddleCenter);
            MakeLabel(pnlConfirm, "Are you sure you want to leave the game?", 20, 62, 340, 40, 10.5f,
                FontStyle.Regular, ContentAlignment.MiddleCenter);

            var btnYes = MakeMenuButton(pnlConfirm, "Yes", 50, 122, 120, 42);
            btnYes.Click += (s, e) => Close();

            var btnNo = MakeMenuButton(pnlConfirm, "No", 210, 122, 120, 42);
            btnNo.Click += (s, e) => ShowExitPopup(false);

            pnlGame.Controls.Add(pnlConfirm);
        }

        // "Withdraw 1000?" with the user's contact number above it
        private void BuildWithdrawPopup()
        {
            pnlWithdrawConfirm.Size = new Size(380, 190);
            pnlWithdrawConfirm.Location = new Point((pnlGame.Width - pnlWithdrawConfirm.Width) / 2, 240);
            pnlWithdrawConfirm.BackColor = MenuPaper;
            pnlWithdrawConfirm.Visible = false;
            pnlWithdrawConfirm.Paint += (s, e) => DrawFrame(e.Graphics, pnlWithdrawConfirm, true);

            // logo and contact number side by side
            pnlWithdrawConfirm.Controls.Add(new PictureBox
            {
                Location = new Point(104, 16),
                Size = new Size(64, 36),
                Image = gcashLogo,
                SizeMode = PictureBoxSizeMode.Zoom
            });
            lblWithdrawPhoneConfirm = MakeLabel(pnlWithdrawConfirm, "", 176, 18, 190, 32, 12, FontStyle.Bold,
                ContentAlignment.MiddleLeft);
            lblWithdrawTitle = MakeLabel(pnlWithdrawConfirm, "", 20, 56, 340, 36, 16, FontStyle.Bold,
                ContentAlignment.MiddleCenter);

            var btnYes = MakeMenuButton(pnlWithdrawConfirm, "Yes", 50, 122, 120, 42);
            btnYes.Click += (s, e) => WithdrawYes();

            var btnNo = MakeMenuButton(pnlWithdrawConfirm, "No", 210, 122, 120, 42);
            btnNo.Click += (s, e) => ShowWithdrawPopup(false);

            pnlGame.Controls.Add(pnlWithdrawConfirm);
        }

        // ---------- showing and hiding ----------

        // shows one of the pages and hides the others
        private void ShowPage(Panel page)
        {
            // the frame is small for the menu pages and exactly as big as the slot board for How to Play
            pnlSettings.Bounds = page == pageHowTo ? board.Bounds : new Rectangle(14, 296, 260, 252);
            page.Bounds = new Rectangle(4, 4, pnlSettings.Width - 8, pnlSettings.Height - 8);

            pageMenu.Visible = page == pageMenu;
            pageTopUp.Visible = page == pageTopUp;
            pageQr.Visible = page == pageQr;
            pageWithdraw.Visible = page == pageWithdraw;
            pageHowTo.Visible = page == pageHowTo;
            pageHistory.Visible = page == pageHistory;
            page.BringToFront();

            if (page == pageTopUp)
            {
                lblPhone.Text = Session.PhoneNumber ?? "";
                lblTopUpError.Text = "";
                txtTopUp.Focus();
            }
            else if (page == pageWithdraw)
            {
                lblWithdrawPhone.Text = Session.PhoneNumber ?? "";
                lblWithdrawError.Text = "";
                txtWithdraw.Focus();
            }
            else if (page == pageHowTo)
            {
                UpdateHowToValues();
            }
            else if (page == pageHistory)
            {
                LoadHistory();
            }
        }

        private void ShowExitPopup(bool show)
        {
            pnlConfirm.Visible = show;
            if (show) pnlConfirm.BringToFront();
        }

        private void ShowWithdrawPopup(bool show)
        {
            pnlWithdrawConfirm.Visible = show;
            if (show) pnlWithdrawConfirm.BringToFront();
        }

        private void ShowSettings(bool show)
        {
            // Esc, the settings button or the spin button close a popup first, then the menu
            if (!show && (pnlConfirm.Visible || pnlWithdrawConfirm.Visible))
            {
                ShowExitPopup(false);
                ShowWithdrawPopup(false);
                return;
            }

            if (show) ShowBuyPanel(false); // only one menu open at a time
            pnlSettings.Visible = show;

            if (show)
            {
                ShowPage(pageMenu);
                pnlSettings.BringToFront();
            }
            else
            {
                txtTopUp.Clear();
                lblTopUpError.Text = "";
                topUpAmount = 0;
                txtWithdraw.Clear();
                lblWithdrawError.Text = "";
                withdrawAmount = 0;
            }

            btnSettings.Active = show; // the button turns white while the menu is open
            btnSettings.Invalidate();
            if (!show) spinButton.Focus(); // so Space spins again right away
        }

        // ---------- top up ----------

        // "Continue" on the top up page: check the amount, then show the QR page
        private void TopUpContinue()
        {
            if (spinning || inBonus)
            {
                lblTopUpError.Text = "Wait for the spin to finish";
                return;
            }

            if (!TryReadAmount(txtTopUp.Text, out decimal amount))
            {
                lblTopUpError.Text = "Enter an amount above 0, max 2 decimals";
                txtTopUp.Focus();
                return;
            }

            topUpAmount = amount;
            lblPay.Text = "Pay " + FormatAmount(amount);
            ShowPage(pageQr);
        }

        // "Continue to App" on the QR page: nothing opens, the amount is just added
        private void ContinueToApp()
        {
            if (spinning || inBonus || topUpAmount <= 0) return;
            if (!Session.AddMoney(topUpAmount)) return;

            lblBalance.Text = "Balance: " + Session.Balance.ToString("N2");
            lblWin.Text = "Added " + topUpAmount.ToString("N2");
            ShowSettings(false); // closes the menu and clears the pages
        }

        // ---------- withdraw ----------

        // "Confirm" on the withdraw page: check the amount, then ask "Withdraw 1000?"
        private void WithdrawContinue()
        {
            if (spinning || inBonus)
            {
                lblWithdrawError.Text = "Wait for the spin to finish";
                return;
            }

            if (!TryReadAmount(txtWithdraw.Text, out decimal amount))
            {
                lblWithdrawError.Text = "Enter an amount above 0, max 2 decimals";
                txtWithdraw.Focus();
                return;
            }

            if (amount > Session.Balance)
            {
                lblWithdrawError.Text = "Not enough balance";
                txtWithdraw.Focus();
                return;
            }

            withdrawAmount = amount;
            lblWithdrawPhoneConfirm.Text = Session.PhoneNumber ?? "";
            lblWithdrawTitle.Text = "Withdraw " + FormatAmount(amount) + "?";
            ShowWithdrawPopup(true);
        }

        // "Yes" in the withdraw popup: take the amount from the balance in the database
        private void WithdrawYes()
        {
            if (spinning || inBonus) return;

            ShowWithdrawPopup(false); // the popup must be closed first, or ShowSettings(false) would only close it
            if (!Session.Withdraw(withdrawAmount))
            {
                lblWithdrawError.Text = "Could not withdraw";
                return;
            }

            lblBalance.Text = "Balance: " + Session.Balance.ToString("N2");
            lblWin.Text = "Withdrew " + withdrawAmount.ToString("N2");
            ShowSettings(false); // closes the menu and clears the pages
        }

        // ---------- small helpers ----------

        // an amount above 0 with at most 2 decimals
        private static bool TryReadAmount(string text, out decimal amount)
        {
            return decimal.TryParse(text.Trim(), NumberStyles.Number, CultureInfo.CurrentCulture, out amount)
                && amount > 0
                && amount == Math.Round(amount, 2);
        }

        // 1000 or 1000.50, the same style as the bet
        private static string FormatAmount(decimal amount)
        {
            return amount.ToString(amount % 1 == 0 ? "0" : "0.00");
        }

        // thick dark outline like the other panels, with an optional thin line inside
        private static void DrawFrame(Graphics g, Control c, bool innerLine)
        {
            using (var outline = new Pen(MenuInk, 3))
                g.DrawRectangle(outline, 1, 1, c.Width - 3, c.Height - 3);

            if (innerLine)
                using (var thin = new Pen(MenuInk, 1))
                    g.DrawRectangle(thin, 8, 8, c.Width - 17, c.Height - 17);
        }

        // flat button with a dark border, bold text and a grey hover
        private static Button MakeMenuButton(Control parent, string text, int x, int y, int width, int height)
        {
            var button = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(width, height),
                Font = new Font("Segoe UI", 10, FontStyle.Bold),
                FlatStyle = FlatStyle.Flat,
                BackColor = MenuPaper,
                ForeColor = MenuInk,
                Cursor = Cursors.Hand,
                TabStop = false
            };
            button.FlatAppearance.BorderSize = 2;
            button.FlatAppearance.BorderColor = MenuInk;
            button.FlatAppearance.MouseOverBackColor = Color.FromArgb(222, 222, 222);
            button.FlatAppearance.MouseDownBackColor = Color.FromArgb(200, 200, 200);
            parent.Controls.Add(button);
            return button;
        }

        private static Label MakeLabel(Control parent, string text, int x, int y, int width, int height,
            float size, FontStyle style, ContentAlignment align)
        {
            var label = new Label
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(width, height),
                Font = new Font("Segoe UI", size, style),
                ForeColor = MenuInk,
                TextAlign = align
            };
            parent.Controls.Add(label);
            return label;
        }
    }
}