using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.Linq;
using System.Windows.Forms;

namespace lalaspin
{
    // The settings menu: Top Up, Withdraw, How to Play, History and Log out.
    // pnlSettings (declared in frmMain.cs) is the frame. Inside it there are four pages
    // and only one is visible at a time: the menu list, top up, the QR page and withdraw.
    // The log out popup and the withdraw popup are separate panels in the middle of the game.
    // Top up, QR and withdraw are PlatePanels and use the controls in InkControls.cs.
    public partial class frmMain
    {
        private static readonly Color MenuInk = Color.FromArgb(30, 30, 30);
        private static readonly Color MenuPaper = Color.FromArgb(245, 245, 245);

        // size and place of the riveted plate for top up, QR and withdraw (its bottom edge stays at 548)
        private static readonly Rectangle PlateBounds = new Rectangle(14, 256, 280, 292);

        // history needs more room to be easy to read
        private static readonly Rectangle HistoryBounds = new Rectangle(14, 142, 340, 406);

        private readonly Panel pageMenu = new PlatePanel();
        private readonly Panel pageTopUp = new PlatePanel();
        private readonly Panel pageQr = new PlatePanel();
        private readonly Panel pageWithdraw = new PlatePanel();
        private readonly Panel pageHistory = new PlatePanel();
        private readonly PlateList lstHistory = new PlateList(); // the 20 latest wins, it scrolls by itself
        private readonly Label lblHistoryNote = new Label();
        private readonly Panel pageHowTo = new PlatePanel();     // as big as the slot board
        private readonly PayCell[] payCells = new PayCell[10];   // index = symbol number 1 to 9
        private Label lblHowToBet;                               // "Wins shown are for your current bet of 5"
        private readonly Panel pnlConfirm = new Panel();         // "Log out?" popup
        private readonly Panel pnlWithdrawConfirm = new Panel(); // "Withdraw 1000?" popup

        private readonly PlateField txtTopUp = new PlateField();
        private readonly Label lblTopUpError = new Label();
        private decimal topUpAmount; // typed on the top up page, added when "Continue to App" is clicked
        private Label lblPay;        // "Pay 1000" at the top of the QR page
        private Label lblPhone;      // the user's contact number on the top up page

        private readonly PlateField txtWithdraw = new PlateField();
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

            // the pages sit inside the frame and leave the outline visible (ShowPage sets the real size)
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

        // five paper buttons on the plate, same size and spacing as the other plate pages (x 22 to 258)
        private void BuildMenuPage()
        {
            AddMenuItem("Top Up", 22, () => ShowPage(pageTopUp));
            AddMenuItem("Withdraw", 74, () => ShowPage(pageWithdraw));
            AddMenuItem("How to Play", 126, () => ShowPage(pageHowTo));
            AddMenuItem("History", 178, () => ShowPage(pageHistory));
            AddMenuItem("Log out", 230, () => ShowExitPopup(true));
        }

        private void AddMenuItem(string text, int y, Action onClick)
        {
            var item = new InkButton(false)
            {
                Text = text,
                Location = new Point(22, y),
                Size = new Size(240, 44) // 236 x 40 face plus the shadow
            };
            item.Click += (s, e) => onClick();
            pageMenu.Controls.Add(item);
        }

        // The three plate pages share one grid (280 x 292 plate, content from x 22 to 258):
        //   y 22   header row   - logo placard and contact number (top up, withdraw)
        //   y 104  label        - "Amount"
        //   y 126  field        - 48 tall including its shadow
        //   y 178  error line
        //   y 226  button row   - Back on the left, the main action on the right
        private void BuildTopUpPage()
        {
            string folder = FindImagesFolder();
            var missing = new List<string>();
            gcashLogo = LoadImage(folder, "GCash_logo", 288, 162, missing); // 16:9, drawn at 96 x 54
            Image qrImage = LoadImage(folder, "Rickrolling_QR_code", 400, 400, missing);
            if (missing.Count > 0)
                MessageBox.Show("Could not find these images in the IMAGES folder:\n\n" +
                    string.Join("\n", missing));

            lblPhone = BuildGcashHeader(pageTopUp);
            BuildAmountEntry(pageTopUp, txtTopUp, lblTopUpError, TopUpContinue);
            AddButtonRow(pageTopUp, "Continue", TopUpContinue, () => ShowPage(pageMenu));

            // these pages use the same loaded images, so they are built from here
            BuildQrPageContent(qrImage);
            BuildWithdrawPage();
        }

        private void BuildQrPageContent(Image qrImage)
        {
            // the amount to pay, filled in when the user clicks Continue on the top up page
            lblPay = MakeLabel(pageQr, "Pay 0", 14, 22, 252, 30, 17, FontStyle.Regular,
                ContentAlignment.MiddleCenter);
            lblPay.Font = Ink.Heavy(17);

            // the QR code sits on a placard, 144 x 144 plus the shadow (x 68 centers the face)
            pageQr.Controls.Add(new InkTile(qrImage)
            {
                Location = new Point(68, 58),
                Size = new Size(148, 148)
            });

            // it does not open anything, it only adds the amount
            AddButtonRow(pageQr, "Continue to App", ContinueToApp, () => ShowPage(pageTopUp));
        }

        // same layout as top up: logo and contact number, "Amount" with a field, and a Confirm button
        private void BuildWithdrawPage()
        {
            lblWithdrawPhone = BuildGcashHeader(pageWithdraw);
            BuildAmountEntry(pageWithdraw, txtWithdraw, lblWithdrawError, WithdrawContinue);
            AddButtonRow(pageWithdraw, "Confirm", WithdrawContinue, () => ShowPage(pageMenu));
        }

        // GCash logo on a placard with the contact number beside it. Returns the number label.
        private Label BuildGcashHeader(Panel page)
        {
            // face 102 x 60 = logo 96 x 54 (16:9) plus the 3 px outline on each side
            page.Controls.Add(new InkTile(gcashLogo)
            {
                Location = new Point(22, 22),
                Size = new Size(106, 64)
            });

            Label caption = MakeLabel(page, "Mobile number", 142, 30, 116, 18, 8.5f, FontStyle.Regular,
                ContentAlignment.MiddleLeft);
            caption.ForeColor = Ink.Muted;

            Label number = MakeLabel(page, "", 142, 48, 116, 26, 12, FontStyle.Regular,
                ContentAlignment.MiddleLeft);
            number.Font = Ink.Heavy(12);
            return number;
        }

        // "Amount", the field and the red error line under it. Enter does the same as the main button.
        private void BuildAmountEntry(Panel page, PlateField field, Label error, Action onEnter)
        {
            MakeLabel(page, "Amount", 22, 104, 236, 20, 10, FontStyle.Bold, ContentAlignment.MiddleLeft);

            field.Location = new Point(22, 126);
            field.Size = new Size(236, 48);
            field.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Enter)
                {
                    onEnter();
                    e.SuppressKeyPress = true;
                }
            };
            page.Controls.Add(field);

            error.Location = new Point(22, 178);
            error.Size = new Size(236, 20);
            error.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            error.ForeColor = Color.FromArgb(170, 30, 30);
            page.Controls.Add(error);
        }

        // Back (paper) on the left, the main action (dark) on the right
        private void AddButtonRow(Panel page, string mainText, Action onMain, Action onBack)
        {
            var back = new InkButton(false)
            {
                Text = "Back",
                Location = new Point(22, 226),
                Size = new Size(88, 48)
            };
            back.Click += (s, e) => onBack();
            page.Controls.Add(back);

            var main = new InkButton(true)
            {
                Text = mainText,
                Location = new Point(118, 226),
                Size = new Size(144, 48)
            };
            main.Click += (s, e) => onMain();
            page.Controls.Add(main);
        }

        // plate page, 340 x 406: title, a note with the count, the list of the 20 latest wins (7 rows
        // show at once, the list scrolls) and Back at the bottom left like the other plate pages
        private void BuildHistoryPage()
        {
            Label title = MakeLabel(pageHistory, "History", 14, 22, 312, 30, 17, FontStyle.Regular,
                ContentAlignment.MiddleCenter);
            title.Font = Ink.Heavy(17);

            lblHistoryNote.Location = new Point(14, 54);
            lblHistoryNote.Size = new Size(312, 20);
            lblHistoryNote.Font = new Font("Segoe UI", 10);
            lblHistoryNote.ForeColor = Ink.Muted;
            lblHistoryNote.TextAlign = ContentAlignment.MiddleCenter;
            pageHistory.Controls.Add(lblHistoryNote);

            lstHistory.Location = new Point(22, 84);
            lstHistory.Size = new Size(300, 248);
            pageHistory.Controls.Add(lstHistory);

            var back = new InkButton(false)
            {
                Text = "Back",
                Location = new Point(22, 340),
                Size = new Size(88, 48)
            };
            back.Click += (s, e) => ShowPage(pageMenu);
            pageHistory.Controls.Add(back);
        }

        // fills the list with the 20 latest wins of the player, newest first
        private void LoadHistory()
        {
            List<WinRecord> wins = Session.GetLatestWins(20);

            var rows = new List<string[]>();
            if (wins != null)
            {
                foreach (WinRecord w in wins)
                    rows.Add(new[]
                    {
                        w.WonAt.ToString("dd MMM HH:mm", CultureInfo.CurrentCulture),
                        w.FreeSpin ? "Free" : FormatAmount(w.Bet), // free spins cost nothing
                        w.Win.ToString("N2")
                    });
            }

            lstHistory.EmptyText = wins == null ? "Could not load history" : "No wins yet";
            lstHistory.SetRows(rows);
            lblHistoryNote.Text = wins != null && wins.Count > 0 ? "Your " + wins.Count + " latest wins" : "";
        }

        // The page fills the slot board (616 x 489) and is a plate like the others.
        //   y 18   Back and the title
        //   y 66   rules text, y 106 the bet note
        //   y 136  the 9 symbols as 3 x 3 PayCells, 84 apart
        //   y 392  a line, then the scatter at y 402
        private void BuildHowToPage()
        {
            var btnBack = new InkButton(false)
            {
                Text = "Back",
                Location = new Point(22, 18),
                Size = new Size(88, 44)
            };
            btnBack.Click += (s, e) => ShowPage(pageMenu);
            pageHowTo.Controls.Add(btnBack);

            Label title = MakeLabel(pageHowTo, "How to Play", 120, 22, 376, 30, 17, FontStyle.Regular,
                ContentAlignment.MiddleCenter);
            title.Font = Ink.Heavy(17);

            MakeLabel(pageHowTo,
                "Symbols pay anywhere on the screen. The total number of the same symbol " +
                "on the screen at the end of a spin decides the value of the win.",
                22, 66, 572, 40, 10.5f, FontStyle.Regular, ContentAlignment.MiddleCenter);

            lblHowToBet = MakeLabel(pageHowTo, "", 22, 106, 572, 20, 10, FontStyle.Regular,
                ContentAlignment.MiddleCenter);
            lblHowToBet.ForeColor = Ink.Muted;

            // 3 x 3 symbols, the best paying symbol first (symbol 9 down to symbol 1)
            for (int i = 0; i < 9; i++)
            {
                int symbol = 9 - i;
                payCells[symbol] = new PayCell(symbolImages[symbol])
                {
                    Location = new Point(22 + (i % 3) * 192, 136 + (i / 3) * 84),
                    Size = new Size(188, 76)
                };
                pageHowTo.Controls.Add(payCells[symbol]);
            }

            // a thin ink line, then the scatter
            pageHowTo.Controls.Add(new Panel
            {
                Location = new Point(22, 392),
                Size = new Size(572, 2),
                BackColor = Ink.Line
            });

            pageHowTo.Controls.Add(new PictureBox
            {
                Location = new Point(34, 402),
                Size = new Size(56, 56),
                Image = symbolImages[Scatter],
                SizeMode = PictureBoxSizeMode.Zoom
            });
            Label scatter = MakeLabel(pageHowTo, "This is the SCATTER symbol", 106, 402, 480, 24, 11.5f,
                FontStyle.Regular, ContentAlignment.MiddleLeft);
            scatter.Font = Ink.Heavy(11.5f);
            MakeLabel(pageHowTo,
                "Land 3 gloves anywhere on the screen to activate the Scatter game. " +
                "Gloves pay nothing by themselves, and free spins cost nothing.",
                106, 428, 480, 36, 10.5f, FontStyle.Regular, ContentAlignment.TopLeft);
        }

        // shows the wins for the bet that is selected right now, so the numbers match what the player can win
        private void UpdateHowToValues()
        {
            decimal bet = Bets[betIndex];
            lblHowToBet.Text = "Wins shown are for your current bet of " + FormatAmount(bet);

            for (int symbol = 1; symbol <= 9; symbol++)
            {
                double[] pay = PayTable[symbol - 1]; // { 8-9, 10-11, 12+ }
                payCells[symbol].SetAmounts(
                    (bet * (decimal)pay[2]).ToString("N2"),
                    (bet * (decimal)pay[1]).ToString("N2"),
                    (bet * (decimal)pay[0]).ToString("N2"));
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

            MakeLabel(pnlConfirm, "Log out?", 20, 20, 340, 32, 15, FontStyle.Bold, ContentAlignment.MiddleCenter);
            MakeLabel(pnlConfirm, "Are you sure you want to log out?", 20, 62, 340, 40, 10.5f,
                FontStyle.Regular, ContentAlignment.MiddleCenter);

            var btnYes = MakeMenuButton(pnlConfirm, "Yes", 50, 122, 120, 42);
            btnYes.Click += (s, e) => LogOut();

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
            // every page is a riveted plate that fills the whole frame and draws its own edge:
            // the slot board size for How to Play, a taller one for History, the standard one for the rest
            pnlSettings.Bounds = page == pageHowTo ? board.Bounds
                               : page == pageHistory ? HistoryBounds
                               : PlateBounds;
            page.Bounds = new Rectangle(0, 0, pnlSettings.Width, pnlSettings.Height);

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

            if (show) { ShowBuyPanel(false); ShowAutoPanel(false); } // only one menu open at a time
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

        // ---------- log out ----------

        // "Yes" in the log out popup: back to the start screen. If the start form was only hidden
        // it is shown again, otherwise a new one is opened.
        private void LogOut()
        {
            Form start = Application.OpenForms.OfType<frmStart>().FirstOrDefault();
            if (start == null) start = new frmStart();

            start.Show();
            start.Activate();
            Close(); // closes only the game form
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