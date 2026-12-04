using System;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace lalaspin
{
    // all the sign up rules, kept apart from the look of the form
    public partial class frmRegistration
    {
        private const int MinAge = 21;
        private const int MaxAge = 120;
        private const string CountryCode = "+63";
        private const int ContactDigits = 10; // digits after +63, for example 9171234567
        private const int MinUsername = 4, MaxUsername = 20;
        private const int MinPassword = 8, MaxPassword = 20;

        // used to push the typing area to the right, to make room for "+63"
        private const int EM_SETMARGINS = 0xD3;
        private const int EC_LEFTMARGIN = 0x1;

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);

        // ---------- setup ----------

        private void SetUpValidation()
        {
            // age: numbers only
            txtbAge.MaxLength = 3;
            txtbAge.KeyPress += (sender, e) => Allow(e, IsDigit(e.KeyChar));

            // contact: numbers only, first one must be 9 or 8
            txtbNumber.MaxLength = 16; // room to paste "+63 917 123 4567", it gets cleaned right after
            txtbNumber.KeyPress += txtbNumber_KeyPress;
            txtbNumber.TextChanged += txtbNumber_TextChanged;
            AddCountryCode(txtbNumber);

            // username: letters, numbers, "_" and "."
            txtbUsername.MaxLength = MaxUsername;
            txtbUsername.KeyPress += (sender, e) => Allow(e, IsUsernameChar(e.KeyChar));

            // password: anything except spaces
            txtbPassword.KeyPress += (sender, e) => Allow(e, !char.IsWhiteSpace(e.KeyChar));
            txtbRePassword.KeyPress += (sender, e) => Allow(e, !char.IsWhiteSpace(e.KeyChar));
        }

        // blocks a typed key that is not allowed. Backspace, Ctrl+C, Ctrl+V and so on still work.
        private static void Allow(KeyPressEventArgs e, bool allowed)
        {
            if (!char.IsControl(e.KeyChar) && !allowed)
                e.Handled = true;
        }

        private static bool IsDigit(char c)
        {
            return c >= '0' && c <= '9';
        }

        private static bool IsUsernameChar(char c)
        {
            return (c >= 'a' && c <= 'z') || (c >= 'A' && c <= 'Z') || IsDigit(c) || c == '_' || c == '.';
        }

        // ---------- contact number ----------

        private void txtbNumber_KeyPress(object sender, KeyPressEventArgs e)
        {
            if (char.IsControl(e.KeyChar)) return;

            // what the box would look like if this key was accepted
            string after = txtbNumber.Text
                .Remove(txtbNumber.SelectionStart, txtbNumber.SelectionLength)
                .Insert(txtbNumber.SelectionStart, e.KeyChar.ToString());

            e.Handled = !IsDigit(e.KeyChar) ||
                        after.Length > ContactDigits ||
                        (after[0] != '9' && after[0] != '8');
        }

        // cleans up pasted text, because pasting skips KeyPress
        private void txtbNumber_TextChanged(object sender, EventArgs e)
        {
            string clean = CleanNumber(txtbNumber.Text);
            if (clean == txtbNumber.Text) return;

            txtbNumber.Text = clean;
            txtbNumber.SelectionStart = clean.Length;
        }

        private static string CleanNumber(string text)
        {
            string digits = new string(text.Where(IsDigit).ToArray());

            // a pasted "+63917..." or "0917..." becomes "917...". Only longer-than-normal text
            // is trimmed, so erasing a digit while editing never removes the other digits.
            if (digits.Length > ContactDigits && digits.StartsWith("63"))
                digits = digits.Substring(2);
            else if (digits.Length > ContactDigits && digits.StartsWith("0"))
                digits = digits.Substring(1);

            return digits.Length > ContactDigits ? digits.Substring(0, ContactDigits) : digits;
        }

        // what gets saved in the database, for example +639171234567
        private string FullContactNumber()
        {
            return CountryCode + txtbNumber.Text;
        }

        // draws "+63" and a line inside the field, before the typing area
        private void AddCountryCode(TextBox box)
        {
            Control field = box.Parent; // the InkField around the box
            int codeWidth = TextRenderer.MeasureText(CountryCode, box.Font).Width;
            int gap = Px(8);
            int lineWidth = Math.Max(2, Px(2));

            var code = new Label
            {
                Text = CountryCode,
                Font = box.Font,
                ForeColor = CartoonUI.Ink,
                BackColor = box.BackColor,
                AutoSize = false,
                TextAlign = ContentAlignment.MiddleLeft,
                Cursor = Cursors.IBeam
            };
            var line = new Panel { BackColor = CartoonUI.Ink, Cursor = Cursors.IBeam };

            field.Controls.Add(code);
            field.Controls.Add(line);

            Action place = () =>
            {
                code.Bounds = new Rectangle(box.Left, box.Top, codeWidth, box.Height);
                line.Bounds = new Rectangle(box.Left + codeWidth + gap, Px(10), lineWidth, field.Height - Px(20));
                code.BringToFront();
                line.BringToFront();
            };
            Action indent = () =>
            {
                int margin = codeWidth + lineWidth + gap * 2;
                SendMessage(box.Handle, EM_SETMARGINS, (IntPtr)EC_LEFTMARGIN, (IntPtr)margin);
            };

            // clicking "+63" or the line puts the cursor in the box
            code.Click += (sender, e) => box.Focus();
            line.Click += (sender, e) => box.Focus();

            box.LocationChanged += (sender, e) => place();
            box.SizeChanged += (sender, e) => place();
            field.SizeChanged += (sender, e) => place();

            // Windows forgets the margin when the font or the handle changes, so set it again
            box.HandleCreated += (sender, e) => indent();
            box.FontChanged += (sender, e) => indent();

            place();
            indent();
        }

        // ---------- checks when a button is clicked ----------

        private bool PersonalDetailsAreValid()
        {
            if (string.IsNullOrWhiteSpace(txtbFirstName.Text) ||
                string.IsNullOrWhiteSpace(txtbLastName.Text) ||
                string.IsNullOrWhiteSpace(txtbAge.Text) ||
                string.IsNullOrWhiteSpace(txtbNumber.Text))
                return Reject(AllBoxes().First(b => string.IsNullOrWhiteSpace(b.Text)),
                              "Please fill in all fields.");

            if (!int.TryParse(txtbAge.Text, out int age) || age > MaxAge)
                return Reject(txtbAge, "Please enter a real age.");

            if (age < MinAge)
                return Reject(txtbAge, "You must be " + MinAge + " or older to sign up.");

            if (!Regex.IsMatch(txtbNumber.Text, @"^[89][0-9]{" + (ContactDigits - 1) + @"}\z"))
                return Reject(txtbNumber, "Contact number must be " + ContactDigits +
                                          " digits and start with 9 or 8.");

            return true;
        }

        private bool AccountIsValid()
        {
            // IsNullOrEmpty, so a box with only spaces gets the "no spaces" message instead
            TextBox[] boxes = { txtbUsername, txtbPassword, txtbRePassword };
            TextBox empty = boxes.FirstOrDefault(b => string.IsNullOrEmpty(b.Text));
            if (empty != null)
                return Reject(empty, "Please fill in all fields.");

            string user = txtbUsername.Text;
            if (user.Length < MinUsername || user.Length > MaxUsername || !user.All(IsUsernameChar))
                return Reject(txtbUsername, "Username must be " + MinUsername + " to " + MaxUsername +
                                            " characters: letters, numbers, \"_\" or \".\" only.");

            string password = txtbPassword.Text;
            if (password.Any(char.IsWhiteSpace))
                return Reject(txtbPassword, "Password cannot have spaces.");

            if (password.Length < MinPassword || password.Length > MaxPassword)
                return Reject(txtbPassword, "Password must be " + MinPassword + " to " +
                                            MaxPassword + " characters.");

            if (password != txtbRePassword.Text)
            {
                txtbRePassword.Clear();
                return Reject(txtbRePassword, "Passwords do not match.");
            }

            return true;
        }

        // shows the message, then puts the cursor on the box that needs fixing
        private bool Reject(TextBox box, string message)
        {
            CartoonPopup.Display(this, message);
            box.Focus();
            return false;
        }
    }
}
