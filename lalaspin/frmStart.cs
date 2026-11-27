using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Data.SqlClient;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using static System.Collections.Specialized.BitVector32;

namespace lalaspin
{
    public partial class frmStart : Form
    {

        public frmStart()
        {
            InitializeComponent();


            //Form properties
            this.WindowState = FormWindowState.Maximized;
            this.FormBorderStyle = FormBorderStyle.None;
            this.TopMost = true;




            //Label properties -- Click Here
            lbRegisterLogin.Cursor = Cursors.Hand;
            lbRegisterLogin.ForeColor = Color.Blue;
            lbRegisterLogin.Font = new Font(lbRegisterLogin.Font, FontStyle.Underline);
            lbRegisterLogin.MouseEnter += (s, e) => lbRegisterLogin.ForeColor = Color.DarkRed;
            lbRegisterLogin.MouseLeave += (s, e) => lbRegisterLogin.ForeColor = Color.Blue;

        }


        private void button1_Click(object sender, EventArgs e)
        {
            Application.Exit();
        }

        private void lbRegisterLogin_Click(object sender, EventArgs e)
        {
            frmRegistration reg = new frmRegistration();
            reg.Show();
            this.Hide();
        }

        private readonly string connectionString =
    @"Data Source=.\SQLEXPRESS;Initial Catalog=RegistrationDB;Integrated Security=True";

        private void btnSubmitLogin_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtUsernameLogin.Text) ||
                string.IsNullOrWhiteSpace(txtPasswordLogin.Text))
            {
                MessageBox.Show("Please enter your username and password.");
                return;
            }

            string sql = @"SELECT Id, Username, FirstName
                   FROM Users
                   WHERE Username = @user AND [Password] = @pass";

            try
            {
                using (var conn = new SqlConnection(connectionString))
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@user", txtUsernameLogin.Text.Trim());
                    cmd.Parameters.AddWithValue("@pass", txtPasswordLogin.Text);

                    conn.Open();
                    using (var reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            Session.UserId = reader.GetInt32(0);
                            Session.Username = reader.GetString(1);
                            Session.FirstName = reader.GetString(2);

                            frmMain main = new frmMain();
                            main.FormClosed += (s, args) => Application.Exit();
                            main.Show();
                            this.Hide();
                        }
                        else
                        {
                            MessageBox.Show("Wrong username or password.");
                            txtPasswordLogin.Clear();
                            txtPasswordLogin.Focus();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Database error: " + ex.Message);
            }
        }

        private void btnAdmin_Click(object sender, EventArgs e)
        {
            FrmAdmin admin = new FrmAdmin();
            admin.Show();
            this.Hide();
        }
    }
}
