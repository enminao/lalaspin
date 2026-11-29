namespace lalaspin
{
    partial class frmRegistration
    {
        /// <summary>
        /// Required designer variable.
        /// </summary>
        private System.ComponentModel.IContainer components = null;

        /// <summary>
        /// Clean up any resources being used.
        /// </summary>
        /// <param name="disposing">true if managed resources should be disposed; otherwise, false.</param>
        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
            {
                components.Dispose();
            }
            base.Dispose(disposing);
        }

        #region Windows Form Designer generated code

        /// <summary>
        /// Required method for Designer support - do not modify
        /// the contents of this method with the code editor.
        /// </summary>
        private void InitializeComponent()
        {
            this.pnlRegistration = new System.Windows.Forms.Panel();
            this.txtbFirstName = new System.Windows.Forms.TextBox();
            this.btnConfirmRegister = new System.Windows.Forms.Button();
            this.txtbLastName = new System.Windows.Forms.TextBox();
            this.txtbNumber = new System.Windows.Forms.TextBox();
            this.txtbAge = new System.Windows.Forms.TextBox();
            this.pnlNext = new System.Windows.Forms.Panel();
            this.btnRegister = new System.Windows.Forms.Button();
            this.txtbRePassword = new System.Windows.Forms.TextBox();
            this.txtbPassword = new System.Windows.Forms.TextBox();
            this.txtbUsername = new System.Windows.Forms.TextBox();
            this.pnlRegistration.SuspendLayout();
            this.pnlNext.SuspendLayout();
            this.SuspendLayout();
            // 
            // pnlRegistration
            // 
            this.pnlRegistration.Controls.Add(this.txtbFirstName);
            this.pnlRegistration.Controls.Add(this.txtbLastName);
            this.pnlRegistration.Controls.Add(this.txtbAge);
            this.pnlRegistration.Controls.Add(this.txtbNumber);
            this.pnlRegistration.Controls.Add(this.btnConfirmRegister);
            this.pnlRegistration.BackColor = System.Drawing.Color.FromArgb(((int)(((byte)(255)))), ((int)(((byte)(192)))), ((int)(((byte)(192)))));
            this.pnlRegistration.Location = new System.Drawing.Point(388, 62);
            this.pnlRegistration.Name = "pnlRegistration";
            this.pnlRegistration.Size = new System.Drawing.Size(629, 607);
            this.pnlRegistration.TabIndex = 0;
            // 
            // txtbFirstName
            // 
            this.txtbFirstName.Location = new System.Drawing.Point(180, 124);
            this.txtbFirstName.Multiline = true;
            this.txtbFirstName.Name = "txtbFirstName";
            this.txtbFirstName.Size = new System.Drawing.Size(353, 36);
            this.txtbFirstName.TabIndex = 1;
            // 
            // btnConfirmRegister
            // 
            this.btnConfirmRegister.Location = new System.Drawing.Point(242, 456);
            this.btnConfirmRegister.Name = "btnConfirmRegister";
            this.btnConfirmRegister.Size = new System.Drawing.Size(146, 50);
            this.btnConfirmRegister.TabIndex = 3;
            this.btnConfirmRegister.Text = "Confirm";
            this.btnConfirmRegister.UseVisualStyleBackColor = true;
            this.btnConfirmRegister.Click += new System.EventHandler(this.btnConfirmRegister_Click);
            // 
            // txtbLastName
            // 
            this.txtbLastName.Location = new System.Drawing.Point(180, 195);
            this.txtbLastName.Multiline = true;
            this.txtbLastName.Name = "txtbLastName";
            this.txtbLastName.Size = new System.Drawing.Size(353, 36);
            this.txtbLastName.TabIndex = 4;
            // 
            // txtbNumber
            // 
            this.txtbNumber.Location = new System.Drawing.Point(180, 331);
            this.txtbNumber.Multiline = true;
            this.txtbNumber.Name = "txtbNumber";
            this.txtbNumber.Size = new System.Drawing.Size(353, 36);
            this.txtbNumber.TabIndex = 8;
            // 
            // txtbAge
            // 
            this.txtbAge.Location = new System.Drawing.Point(180, 265);
            this.txtbAge.Multiline = true;
            this.txtbAge.Name = "txtbAge";
            this.txtbAge.Size = new System.Drawing.Size(353, 36);
            this.txtbAge.TabIndex = 10;
            // 
            // pnlNext
            // 
            this.pnlNext.BackColor = System.Drawing.SystemColors.ActiveCaption;
            this.pnlNext.Controls.Add(this.btnRegister);
            this.pnlNext.Controls.Add(this.txtbRePassword);
            this.pnlNext.Controls.Add(this.txtbUsername);
            this.pnlNext.Controls.Add(this.txtbPassword);
            this.pnlNext.Location = new System.Drawing.Point(1080, 127);
            this.pnlNext.Name = "pnlNext";
            this.pnlNext.Size = new System.Drawing.Size(593, 515);
            this.pnlNext.TabIndex = 11;
            // 
            // btnRegister
            // 
            this.btnRegister.Location = new System.Drawing.Point(242, 363);
            this.btnRegister.Name = "btnRegister";
            this.btnRegister.Size = new System.Drawing.Size(137, 51);
            this.btnRegister.TabIndex = 12;
            this.btnRegister.Text = "Register";
            this.btnRegister.UseVisualStyleBackColor = true;
            this.btnRegister.Click += new System.EventHandler(this.btnRegister_Click);
            // 
            // txtbRePassword
            // 
            this.txtbRePassword.Location = new System.Drawing.Point(210, 246);
            this.txtbRePassword.Multiline = true;
            this.txtbRePassword.Name = "txtbRePassword";
            this.txtbRePassword.Size = new System.Drawing.Size(353, 36);
            this.txtbRePassword.TabIndex = 18;
            // 
            // txtbPassword
            // 
            this.txtbPassword.Location = new System.Drawing.Point(210, 163);
            this.txtbPassword.Multiline = true;
            this.txtbPassword.Name = "txtbPassword";
            this.txtbPassword.Size = new System.Drawing.Size(353, 36);
            this.txtbPassword.TabIndex = 15;
            this.txtbPassword.TextChanged += new System.EventHandler(this.textBox2_TextChanged);
            // 
            // txtbUsername
            // 
            this.txtbUsername.Location = new System.Drawing.Point(210, 93);
            this.txtbUsername.Multiline = true;
            this.txtbUsername.Name = "txtbUsername";
            this.txtbUsername.Size = new System.Drawing.Size(353, 36);
            this.txtbUsername.TabIndex = 13;
            // 
            // frmRegistration
            // 
            this.AutoScaleDimensions = new System.Drawing.SizeF(8F, 16F);
            this.AutoScaleMode = System.Windows.Forms.AutoScaleMode.Font;
            this.ClientSize = new System.Drawing.Size(1763, 987);
            this.Controls.Add(this.pnlNext);
            this.Controls.Add(this.pnlRegistration);
            this.Name = "frmRegistration";
            this.Text = "frmRegistration";
            this.pnlRegistration.ResumeLayout(false);
            this.pnlRegistration.PerformLayout();
            this.pnlNext.ResumeLayout(false);
            this.pnlNext.PerformLayout();
            this.ResumeLayout(false);
            this.PerformLayout();

        }

        #endregion

        private System.Windows.Forms.Panel pnlRegistration;
        private System.Windows.Forms.TextBox txtbFirstName;
        private System.Windows.Forms.Button btnConfirmRegister;
        private System.Windows.Forms.TextBox txtbLastName;
        private System.Windows.Forms.TextBox txtbNumber;
        private System.Windows.Forms.TextBox txtbAge;
        private System.Windows.Forms.Panel pnlNext;
        private System.Windows.Forms.Button btnRegister;
        private System.Windows.Forms.TextBox txtbRePassword;
        private System.Windows.Forms.TextBox txtbUsername;
        private System.Windows.Forms.TextBox txtbPassword;
    }
}