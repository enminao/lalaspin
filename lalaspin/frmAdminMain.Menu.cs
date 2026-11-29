using System;
using System.Drawing;
using System.Windows.Forms;

namespace lalaspin
{
    public partial class frmAdminMain
    {
        int selectedUserId;   // the card that is highlighted
        UserRow menuUser;     // the player the menu was opened on
        ContextMenuStrip menu;
        ToolStripMenuItem miHistory, miBalance, miDetails, miPassword, miDelete;

        private void BuildMenu()
        {
            menu = new ContextMenuStrip
            {
                Renderer = new ArtMenuRenderer(),
                ShowImageMargin = false,
                Font = new Font("Georgia", 10.5f),
                Padding = new Padding(4),
                MinimumSize = new Size(220, 0)
            };

            miHistory = MakeItem("View history", (s, e) => ShowHistory(menuUser));
            miBalance = MakeItem("Edit balance", (s, e) => EditBalance(menuUser));
            miDetails = MakeItem("Edit details", (s, e) => EditDetails(menuUser));
            miPassword = MakeItem("Reset password", (s, e) => ResetPassword(menuUser));
            miDelete = MakeItem("Delete player", (s, e) => DeletePlayer(menuUser));

            menu.Items.AddRange(new ToolStripItem[]
            {
                miHistory, miBalance, miDetails, miPassword,
                new ToolStripSeparator(),
                miDelete
            });

            lstUsers.MouseDown += lstUsers_MouseDown;
        }

        // rows are about 36 tall: 8 above and below the text, 12 on the sides
        private ToolStripMenuItem MakeItem(string text, EventHandler onClick)
        {
            var item = new ToolStripMenuItem(text) { Padding = new Padding(12, 8, 12, 8) };
            item.Click += onClick;
            return item;
        }

        // click selects a card, right click also opens the menu
        private void lstUsers_MouseDown(object sender, MouseEventArgs e)
        {
            int index = lstUsers.IndexFromPoint(e.Location);
            if (index == ListBox.NoMatches)
            {
                selectedUserId = 0;
                lstUsers.Invalidate();
                return;
            }

            var user = (UserRow)lstUsers.Items[index];
            selectedUserId = user.Id;
            lstUsers.Invalidate();

            if (e.Button != MouseButtons.Right) return;

            menuUser = user;
            // an admin account and the account you are logged in with cannot be deleted
            miDelete.Enabled = !(user.IsAdmin || user.Id == Session.UserId);
            menu.Show(lstUsers, e.Location);
        }

        private static string FullName(UserRow u)
        {
            return (u.FirstName + " " + u.LastName).Trim();
        }

        private void ShowHistory(UserRow u)
        {
            using (var dlg = new HistoryDialog(frameImage, u))
                dlg.ShowDialog(this);
        }

        private void EditBalance(UserRow u)
        {
            using (var dlg = new BalanceDialog(frameImage, u))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                decimal delta = dlg.IsAdd ? dlg.Amount : -dlg.Amount;
                if (!AdminData.AdjustBalance(u.Id, delta)) return;
            }

            if (u.Id == Session.UserId) Session.RefreshBalance();
            LoadUsers();
        }

        private void EditDetails(UserRow u)
        {
            var fields = new[]
            {
                new FormField("First name", u.FirstName, 50),
                new FormField("Last name", u.LastName, 50),
                new FormField("Age", u.Age.ToString(), 3),
                new FormField("Contact number", u.ContactNo, 20)
            };

            Func<string[], string> check = v =>
            {
                if (v[0].Trim().Length == 0 || v[1].Trim().Length == 0) return "Enter a first and last name";
                int age;
                if (!int.TryParse(v[2].Trim(), out age) || age < 1 || age > 120) return "Age must be a number from 1 to 120";
                if (v[3].Trim().Length == 0) return "Enter a contact number";
                return null;
            };

            using (var dlg = new FormDialog(frameImage, "Edit details", "Username: " + u.Username, fields, check))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;

                string[] v = dlg.Values;
                int newAge = int.Parse(v[2].Trim());
                if (!AdminData.UpdateDetails(u.Id, v[0].Trim(), v[1].Trim(), newAge, v[3].Trim())) return;

                if (u.Id == Session.UserId)
                {
                    Session.FirstName = v[0].Trim();
                    Session.PhoneNumber = v[3].Trim();
                }
            }

            LoadUsers();
        }

        private void ResetPassword(UserRow u)
        {
            var fields = new[] { new FormField("New password", "", 50) };

            Func<string[], string> check = v =>
                string.IsNullOrWhiteSpace(v[0]) ? "Enter a new password" : null;

            using (var dlg = new FormDialog(frameImage, "Reset password", FullName(u) + "  (" + u.Username + ")", fields, check))
            {
                if (dlg.ShowDialog(this) != DialogResult.OK) return;
                if (!AdminData.ResetPassword(u.Id, dlg.Values[0])) return;
            }

            LoadUsers();
        }

        private void DeletePlayer(UserRow u)
        {
            if (u.IsAdmin || u.Id == Session.UserId)
            {
                MessageBox.Show("This account cannot be deleted");
                return;
            }

            using (var dlg = new ConfirmDialog("Delete " + FullName(u) + " and their win history?", frameImage, "Delete", "Cancel"))
            {
                if (dlg.ShowDialog(this) != DialogResult.Yes) return;
            }

            if (!AdminData.DeleteUser(u.Id)) return;

            if (selectedUserId == u.Id) selectedUserId = 0;
            LoadUsers();
        }
    }
}
