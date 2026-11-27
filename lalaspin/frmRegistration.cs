using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Data.SqlClient;

namespace lalaspin
{
    public partial class frmRegistration : Form
    {
        public frmRegistration()
        {
            InitializeComponent();
            pnlNext.Location = pnlRegistration.Location;
            pnlNext.Size = pnlRegistration.Size;
            pnlNext.Visible = false;
        }

        private void btnConfirmRegister_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtbFirstName.Text) ||
                string.IsNullOrWhiteSpace(txtbLastName.Text) ||
                string.IsNullOrWhiteSpace(txtbAge.Text) ||
                string.IsNullOrWhiteSpace(txtbNumber.Text))
            {
                MessageBox.Show("Please fill in all fields.");
                return;
            }

            // check the age here so the person does not find out on the second page
            if (!int.TryParse(txtbAge.Text, out _))
            {
                MessageBox.Show("Age must be a number.");
                return;
            }

            pnlRegistration.Visible = false;
            pnlNext.Visible = true;
        }

        private void btnRegister_Click(object sender, EventArgs e)
        {
            if (string.IsNullOrWhiteSpace(txtbUsername.Text) ||
                string.IsNullOrWhiteSpace(txtbPassword.Text) ||
                string.IsNullOrWhiteSpace(txtbRePassword.Text))
            {
                MessageBox.Show("Please fill in all fields.");
                return;
            }

            if (txtbPassword.Text != txtbRePassword.Text)
            {
                MessageBox.Show("Passwords do not match.");
                txtbRePassword.Clear();
                txtbRePassword.Focus();
                return;
            }

            if (!int.TryParse(txtbAge.Text, out int age))
            {
                MessageBox.Show("Age must be a number.");
                return;
            }

            // new players always start with a balance of 0.
            // OUTPUT INSERTED.Id gives us the new player's Id so we can fill the session.
            string sql = @"INSERT INTO dbo.Users (FirstName, LastName, Age, ContactNo, Username, [Password], Balance)
                           OUTPUT INSERTED.Id
                           VALUES (@first, @last, @age, @contact, @user, @pass, 0)";

            try
            {
                using (var conn = new SqlConnection(Session.ConnectionString))
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@first", txtbFirstName.Text.Trim());
                    cmd.Parameters.AddWithValue("@last", txtbLastName.Text.Trim());
                    cmd.Parameters.AddWithValue("@age", age);
                    cmd.Parameters.AddWithValue("@contact", txtbNumber.Text.Trim());
                    cmd.Parameters.AddWithValue("@user", txtbUsername.Text.Trim());
                    cmd.Parameters.AddWithValue("@pass", txtbPassword.Text);

                    conn.Open();
                    Session.UserId = (int)cmd.ExecuteScalar();
                }

                Session.Username = txtbUsername.Text.Trim();
                Session.FirstName = txtbFirstName.Text.Trim();
                Session.Balance = 0;
            }
            catch (SqlException ex) when (ex.Number == 2627 || ex.Number == 2601)
            {
                MessageBox.Show("That username is already taken.");
                return; // stay on this form
            }
            catch (Exception ex)
            {
                MessageBox.Show("Database error: " + ex.Message);
                return; // stay on this form
            }

            MessageBox.Show("Registration complete!");

            frmStart start = new frmStart();
            start.Show();
            this.Hide();
        }

        private void textBox2_TextChanged(object sender, EventArgs e)
        {

        }
    }
}
