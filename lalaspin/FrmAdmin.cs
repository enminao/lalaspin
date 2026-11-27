using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace lalaspin
{
    public partial class FrmAdmin : Form
    {
        public FrmAdmin()
        {
            InitializeComponent();

        }

        private void btnAdminLogin_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtbUsername.Text) ||
                string.IsNullOrWhiteSpace(txtbPassword.Text))
            {
                MessageBox.Show("Please fill in all fields.");
                return;
            }

            if (!Session.Login(txtbUsername.Text, txtbPassword.Text))
            {
                MessageBox.Show("Invalid username or password.");
                return;
            }

            if (Session.IsAdmin)
                new frmAdminMain().Show();
            else
                new frmStart().Show();

            this.Hide();
        }
    }
}
