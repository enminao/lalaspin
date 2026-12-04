using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace lalaspin
{
    public partial class frmAdminMain
    {
        enum SortMode { Id, Balance, FirstName, Newest }
        enum RoleFilter { All, PlayersOnly, AdminsOnly }

        static readonly Font FontFilter = new Font("Georgia", 11f, FontStyle.Bold);

        InkTextBox searchBox;
        Label lblNoMatch;
        FrameButton btnFilter;
        SortMode sortMode = SortMode.Id;
        RoleFilter roleFilter = RoleFilter.All;
        List<UserRow> allUsers = new List<UserRow>();   // everyone in the database, the list shows the matching ones

        private void BuildSearch()
        {
            searchBox = new InkTextBox(320, 40);
            searchBox.Hint = "Search name, username or Id";
            searchBox.Box.TextChanged += (s, e) => ApplyFilter(false);

            // Esc empties the search box
            searchBox.Box.KeyDown += (s, e) =>
            {
                if (e.KeyCode == Keys.Escape && searchBox.Box.Text.Length > 0)
                {
                    searchBox.Box.Clear();
                    e.SuppressKeyPress = true;
                    e.Handled = true;
                }
            };

            // same riveted frame as the Back button, opens the sort and filter menu
            btnFilter = new FrameButton
            {
                Text = "Filter",
                Size = new Size(112, 44),
                Frame = frameImage,
                Border = 10,
                Font = FontFilter
            };
            btnFilter.Click += btnFilter_Click;

            lblNoMatch = new Label
            {
                AutoSize = false,
                BackColor = Paper,
                ForeColor = TextMuted,
                Font = FontValue,
                TextAlign = ContentAlignment.MiddleCenter,
                UseMnemonic = false,
                Visible = false
            };

            Controls.Add(searchBox);
            Controls.Add(btnFilter);
            Controls.Add(lblNoMatch);
            lblNoMatch.BringToFront();
        }

        // search box and filter button sit in the header, after the title and before the user count
        private void LayoutSearch()
        {
            if (searchBox == null) return;

            int left = frameRect.X + FrameBorder + 16;
            int right = frameRect.Right - FrameBorder - 16;
            int top = frameRect.Y + FrameBorder;

            int titleWidth = TextRenderer.MeasureText("Players", FontTitle, new Size(int.MaxValue, 0),
                                 TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix).Width;
            int x = left + 56 + titleWidth + 32;
            int maxRight = right - 160;              // keep room for the user count
            int gap = 12;
            int width = Math.Min(320, maxRight - x - btnFilter.Width - gap);

            bool fits = width >= 160;
            searchBox.Visible = fits;
            btnFilter.Visible = fits;
            if (fits)
            {
                searchBox.SetBounds(x, top + 12, width, 40);
                btnFilter.SetBounds(x + width + gap, top + 10, btnFilter.Width, btnFilter.Height);
            }

            lblNoMatch.Bounds = lstUsers.Bounds;
        }

        // the sort and filter menu, built fresh each time (see ArtPopupMenu in AdminDialogs.cs)
        private void btnFilter_Click(object sender, EventArgs e)
        {
            var pop = new ArtPopupMenu();

            pop.AddItem("Sort by", () => { }, false);
            pop.AddItem(Mark(sortMode == SortMode.Id) + "Id", () => SetSort(SortMode.Id));
            pop.AddItem(Mark(sortMode == SortMode.Balance) + "Balance, high to low", () => SetSort(SortMode.Balance));
            pop.AddItem(Mark(sortMode == SortMode.FirstName) + "First name, A to Z", () => SetSort(SortMode.FirstName));
            pop.AddItem(Mark(sortMode == SortMode.Newest) + "Newest first", () => SetSort(SortMode.Newest));

            pop.AddSeparator();

            pop.AddItem("Show", () => { }, false);
            pop.AddItem(Mark(roleFilter == RoleFilter.All) + "Everyone", () => SetRole(RoleFilter.All));
            pop.AddItem(Mark(roleFilter == RoleFilter.PlayersOnly) + "Players only", () => SetRole(RoleFilter.PlayersOnly));
            pop.AddItem(Mark(roleFilter == RoleFilter.AdminsOnly) + "Admin only", () => SetRole(RoleFilter.AdminsOnly));

            pop.ShowAt(this, btnFilter.PointToScreen(new Point(0, btnFilter.Height + 4)));
        }

        // a dot in front of the choice that is on now
        private static string Mark(bool on)
        {
            return on ? "\u2022  " : "     ";
        }

        private void SetSort(SortMode mode)
        {
            sortMode = mode;
            UpdateFilterButton();
            ApplyFilter(false);
        }

        private void SetRole(RoleFilter role)
        {
            roleFilter = role;
            UpdateFilterButton();
            ApplyFilter(false);
        }

        // the button shows a dot when anything other than the default view is on
        private void UpdateFilterButton()
        {
            bool changed = sortMode != SortMode.Id || roleFilter != RoleFilter.All;
            btnFilter.Text = changed ? "Filter \u2022" : "Filter";
            btnFilter.Invalidate();
        }

        // called by LoadUsers with everyone from the database
        private void SetUsers(List<UserRow> rows)
        {
            allUsers = rows;
            ApplyFilter(true);
        }

        // shows the players that match the search box and the filter, in the chosen order
        private void ApplyFilter(bool keepScroll)
        {
            string query = searchBox == null ? "" : searchBox.Box.Text.Trim();

            IEnumerable<UserRow> q = allUsers.Where(u => Matches(u, query));

            if (roleFilter == RoleFilter.PlayersOnly) q = q.Where(u => !u.IsAdmin);
            else if (roleFilter == RoleFilter.AdminsOnly) q = q.Where(u => u.IsAdmin);

            // OrderBy is stable, and Id is the last tie-breaker so the order never jumps around
            switch (sortMode)
            {
                case SortMode.Balance:
                    q = q.OrderByDescending(u => u.Balance).ThenBy(u => u.Id);
                    break;
                case SortMode.FirstName:
                    q = q.OrderBy(u => u.FirstName ?? "", StringComparer.CurrentCultureIgnoreCase)
                         .ThenBy(u => u.LastName ?? "", StringComparer.CurrentCultureIgnoreCase)
                         .ThenBy(u => u.Id);
                    break;
                case SortMode.Newest:
                    q = q.OrderByDescending(u => u.CreatedAt).ThenByDescending(u => u.Id);
                    break;
                default:
                    q = q.OrderBy(u => u.Id);
                    break;
            }

            List<UserRow> shown = q.ToList();

            int scroll = lstUsers.TopIndex;

            lstUsers.BeginUpdate();
            lstUsers.Items.Clear();
            foreach (UserRow u in shown) lstUsers.Items.Add(u);
            if (keepScroll && scroll < lstUsers.Items.Count) lstUsers.TopIndex = scroll;
            lstUsers.EndUpdate();

            bool narrowed = query.Length > 0 || roleFilter != RoleFilter.All;
            string noun = allUsers.Count == 1 ? " user" : " users";
            countText = narrowed ? shown.Count + " of " + allUsers.Count + noun : allUsers.Count + noun;

            if (lblNoMatch != null)
            {
                lblNoMatch.Text = allUsers.Count == 0 ? "No players yet" : "No players match";
                lblNoMatch.Visible = shown.Count == 0;
            }

            Invalidate();
        }

        private static bool Matches(UserRow u, string query)
        {
            if (query.Length == 0) return true;

            string name = (u.FirstName + " " + u.LastName).Trim();
            return ContainsText(name, query) ||
                   ContainsText(u.Username, query) ||
                   u.Id.ToString() == query;
        }

        private static bool ContainsText(string text, string query)
        {
            return text != null && text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // Ctrl+F jumps to the search box
        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == (Keys.Control | Keys.F) && searchBox != null && searchBox.Visible)
            {
                searchBox.Box.Focus();
                searchBox.Box.SelectAll();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }
    }
}
