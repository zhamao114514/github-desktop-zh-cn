// 删除英文备份的二次确认窗口：白色“取消删除”按钮 + 红色“删除备份”按钮。
using System;
using System.Drawing;
using System.Windows.Forms;

namespace GhdL10nTool
{
    public sealed class ConfirmDialog : Form
    {
        private readonly RoundedButton cancelButton;
        private readonly RoundedButton deleteButton;

        public ConfirmDialog(string message)
        {
            Text = "确认删除备份";
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.White;
            ClientSize = new Size(540, 232);
            Font = new Font("Microsoft YaHei UI", 10f);
            AutoScaleMode = AutoScaleMode.None;

            WarningIcon icon = new WarningIcon();
            icon.Location = new Point(30, 28);
            icon.Size = new Size(48, 48);
            Controls.Add(icon);

            Label messageLabel = new Label();
            messageLabel.Text = message;
            messageLabel.Font = new Font("Microsoft YaHei UI", 11.2f, FontStyle.Bold);
            messageLabel.ForeColor = Color.FromArgb(31, 35, 40);
            messageLabel.BackColor = Color.White;
            messageLabel.AutoSize = false;
            messageLabel.Location = new Point(94, 30);
            messageLabel.Size = new Size(416, 64);
            messageLabel.TextAlign = ContentAlignment.MiddleLeft;
            messageLabel.UseMnemonic = false;
            Controls.Add(messageLabel);

            cancelButton = new RoundedButton();
            cancelButton.Text = "取消删除";
            cancelButton.BackColor = Color.White;
            cancelButton.Font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
            cancelButton.ForeColor = Color.FromArgb(31, 35, 40);
            cancelButton.NormalBackColor = Color.White;
            cancelButton.HoverBackColor = Color.FromArgb(243, 244, 246);
            cancelButton.PressedBackColor = Color.FromArgb(225, 230, 235);
            cancelButton.BorderColor = Color.FromArgb(208, 215, 222);
            cancelButton.BorderWidth = 1;
            cancelButton.CornerRadius = 10;
            cancelButton.Location = new Point(234, 156);
            cancelButton.Size = new Size(132, 44);
            cancelButton.DialogResult = DialogResult.Cancel;
            cancelButton.TabIndex = 0;
            Controls.Add(cancelButton);

            deleteButton = new RoundedButton();
            deleteButton.Text = "删除备份";
            deleteButton.BackColor = Color.White;
            deleteButton.Font = new Font("Microsoft YaHei UI", 10.5f, FontStyle.Bold);
            deleteButton.ForeColor = Color.White;
            deleteButton.NormalBackColor = Color.FromArgb(218, 54, 51);
            deleteButton.HoverBackColor = Color.FromArgb(182, 35, 36);
            deleteButton.PressedBackColor = Color.FromArgb(142, 28, 30);
            deleteButton.BorderColor = Color.FromArgb(218, 54, 51);
            deleteButton.BorderWidth = 1;
            deleteButton.CornerRadius = 10;
            deleteButton.Location = new Point(378, 156);
            deleteButton.Size = new Size(132, 44);
            deleteButton.DialogResult = DialogResult.OK;
            deleteButton.TabIndex = 1;
            Controls.Add(deleteButton);

            AcceptButton = cancelButton;
            CancelButton = cancelButton;
            Shown += delegate { cancelButton.Focus(); };
        }
    }
}
