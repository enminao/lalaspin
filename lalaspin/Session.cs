using System;
using System.Collections.Generic;
using System.Data;
using System.Data.SqlClient;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace lalaspin
{
    // one row of the win history
    public class WinRecord
    {
        public DateTime WonAt;
        public decimal Bet;
        public decimal Win;
        public bool FreeSpin;

        public bool Bonus;
    }

    public static class Session
    {
        public static bool IsAdmin;
        public static int UserId;
        public static string Username;
        public static string FirstName;
        public static string PhoneNumber;
        public static decimal Balance;

        // one shared connection string for every form
        public const string ConnectionString =
            @"Data Source=.\SQLEXPRESS;Initial Catalog=RegistrationDB;Integrated Security=True";

        // Checks the username and password and fills the session. Call this from your login screen.
        public static bool Login(string username, string password)
        {
            const string sql = @"SELECT Id, Username, FirstName, Balance, IsAdmin, ContactNo
                     FROM dbo.Users
                     WHERE Username = @user AND [Password] = @pass";
            try
            {
                using (var conn = new SqlConnection(ConnectionString))
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@user", username.Trim());
                    cmd.Parameters.AddWithValue("@pass", password);
                    conn.Open();

                    using (var reader = cmd.ExecuteReader())
                    {
                        if (!reader.Read()) return false;

                        UserId = reader.GetInt32(0);
                        Username = reader.GetString(1);
                        FirstName = reader.GetString(2);
                        Balance = reader.GetDecimal(3);
                        IsAdmin = reader.GetBoolean(4);
                        PhoneNumber = Convert.ToString(reader[5]); // empty text if the value is NULL
                        return true;
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Database error: " + ex.Message);
                return false;
            }
        }

        // Reloads the balance from the database, for example after money was added.
        public static void RefreshBalance()
        {
            const string sql = "SELECT Balance, ContactNo FROM dbo.Users WHERE Id = @id";
            try
            {
                using (var conn = new SqlConnection(ConnectionString))
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", UserId);
                    conn.Open();

                    using (var reader = cmd.ExecuteReader())
                    {
                        if (reader.Read())
                        {
                            Balance = reader.GetDecimal(0);
                            PhoneNumber = Convert.ToString(reader[1]); // also loaded here, not only at login
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Database error: " + ex.Message);
            }
        }

        // Writes the new balance to the database. Returns false if it could not be saved.
        public static bool SaveBalance(decimal newBalance)
        {
            const string sql = "UPDATE dbo.Users SET Balance = @bal WHERE Id = @id";
            try
            {
                using (var conn = new SqlConnection(ConnectionString))
                using (var cmd = new SqlCommand(sql, conn))
                {
                    var p = cmd.Parameters.Add("@bal", SqlDbType.Decimal);
                    p.Precision = 18;
                    p.Scale = 2;
                    p.Value = newBalance;
                    cmd.Parameters.AddWithValue("@id", UserId);

                    conn.Open();
                    cmd.ExecuteNonQuery();
                }

                Balance = newBalance;
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not save your balance: " + ex.Message);
                return false;
            }
        }

        // Adds money to the player's balance in the database and updates Session.Balance.
        public static bool AddMoney(decimal amount)
        {
            const string sql = @"UPDATE dbo.Users
                                 SET Balance = Balance + @amt
                                 OUTPUT INSERTED.Balance
                                 WHERE Id = @id";
            try
            {
                using (var conn = new SqlConnection(ConnectionString))
                using (var cmd = new SqlCommand(sql, conn))
                {
                    var p = cmd.Parameters.Add("@amt", SqlDbType.Decimal);
                    p.Precision = 18;
                    p.Scale = 2;
                    p.Value = amount;
                    cmd.Parameters.AddWithValue("@id", UserId);

                    conn.Open();
                    Balance = Convert.ToDecimal(cmd.ExecuteScalar());
                }
                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not add money: " + ex.Message);
                return false;
            }
        }

        // Takes money from the player's balance in the database and updates Session.Balance.
        // The balance is checked inside the same UPDATE, so it can never go below 0.
        // Returns false if there was not enough balance or the database failed.
        public static bool Withdraw(decimal amount)
        {
            const string sql = @"UPDATE dbo.Users
                                 SET Balance = Balance - @amt
                                 OUTPUT INSERTED.Balance
                                 WHERE Id = @id AND Balance >= @amt";
            try
            {
                using (var conn = new SqlConnection(ConnectionString))
                using (var cmd = new SqlCommand(sql, conn))
                {
                    var p = cmd.Parameters.Add("@amt", SqlDbType.Decimal);
                    p.Precision = 18;
                    p.Scale = 2;
                    p.Value = amount;
                    cmd.Parameters.AddWithValue("@id", UserId);

                    conn.Open();
                    object result = cmd.ExecuteScalar();
                    if (result == null) return false; // no row changed, so not enough balance

                    Balance = Convert.ToDecimal(result);
                    return true;
                }
            }
            catch (Exception ex)
            {
                MessageBox.Show("Could not withdraw: " + ex.Message);
                return false;
            }
        }

        // Saves one win in dbo.WinHistory. If this fails the game just goes on, a missing history row
        // must never stop or break a spin.
        public static void LogWin(decimal bet, decimal win, bool freeSpin)
        {
            const string sql = @"INSERT INTO dbo.WinHistory (UserId, Bet, WinAmount, IsFreeSpin)
                                 VALUES (@id, @bet, @win, @free)";
            try
            {
                using (var conn = new SqlConnection(ConnectionString))
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@id", UserId);

                    var b = cmd.Parameters.Add("@bet", SqlDbType.Decimal);
                    b.Precision = 18;
                    b.Scale = 2;
                    b.Value = bet;

                    var w = cmd.Parameters.Add("@win", SqlDbType.Decimal);
                    w.Precision = 18;
                    w.Scale = 2;
                    w.Value = win;

                    cmd.Parameters.AddWithValue("@free", freeSpin);

                    conn.Open();
                    cmd.ExecuteNonQuery();
                }
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Could not save win history: " + ex.Message);
            }
        }

        // The latest wins of the player, newest first. Returns null if the history could not be loaded.
        public static List<WinRecord> GetLatestWins(int count)
        {
            const string sql = @"SELECT TOP (@n) WonAt, Bet, WinAmount, IsFreeSpin
                                 FROM dbo.WinHistory
                                 WHERE UserId = @id
                                 ORDER BY Id DESC";
            try
            {
                var list = new List<WinRecord>();
                using (var conn = new SqlConnection(ConnectionString))
                using (var cmd = new SqlCommand(sql, conn))
                {
                    cmd.Parameters.AddWithValue("@n", count);
                    cmd.Parameters.AddWithValue("@id", UserId);
                    conn.Open();

                    using (var reader = cmd.ExecuteReader())
                    {
                        while (reader.Read())
                        {
                            list.Add(new WinRecord
                            {
                                WonAt = reader.GetDateTime(0),
                                Bet = reader.GetDecimal(1),
                                Win = reader.GetDecimal(2),
                                FreeSpin = reader.GetBoolean(3)
                            });
                        }
                    }
                }
                return list;
            }
            catch (Exception ex)
            {
                System.Diagnostics.Debug.WriteLine("Could not load win history: " + ex.Message);
                return null;
            }
        }

        public static void Clear()
        {
            UserId = 0;
            Username = null;
            FirstName = null;
            PhoneNumber = null;
            Balance = 0;
            IsAdmin = false;
        }
    }
}