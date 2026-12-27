// 主界面：版本标识、三个一键操作按钮、状态栏、可折叠高级选项。
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace GhdL10nTool
{
    public sealed class MainForm : Form
    {
        public const string DeleteBackupWarning = "请在删除备份前还原至英文界面否则删除后无法还原";

        private const int FormWidth = 720;
        private const int BaseClientHeight = 430;
        private const int AdvancedTop = 372;
        private const int AdvancedHeight = 150;
        private const int FooterOffset = 14;

        private static readonly Color Canvas = Color.FromArgb(246, 248, 250);
        private static readonly Color Ink = Color.FromArgb(31, 35, 40);
        private static readonly Color Muted = Color.FromArgb(87, 96, 106);
        private static readonly Color Subtle = Color.FromArgb(110, 119, 129);
        private static readonly Color Accent = Color.FromArgb(9, 105, 218);
        private static readonly Color Success = Color.FromArgb(26, 127, 55);
        private static readonly Color Danger = Color.FromArgb(207, 34, 46);
        private static readonly Color Caution = Color.FromArgb(188, 76, 0);

        private readonly PatchInfo patch;
        private readonly L10nPaths paths;
        private readonly bool confirmPreview;
        private bool expanded;

        private RoundedButton installButton;
        private RoundedButton restoreButton;
        private RoundedButton deleteBackupButton;
        private RoundedButton toggleButton;
        private RoundedButton openAppFolderButton;
        private RoundedButton openBackupFolderButton;
        private Label statusLabel;
        private Label footerHint;
        private CardPanel advancedPanel;
        private Label appPathLabel;
        private Label backupPathLabel;
        private ToolTip toolTip;

        public MainForm(PatchInfo patch, L10nPaths paths, bool startExpanded, bool confirmPreview)
        {
            this.patch = patch;
            this.paths = paths;
            this.expanded = startExpanded;
            this.confirmPreview = confirmPreview;

            Text = "GitHub Desktop 汉化工具";
            Font = new Font("Microsoft YaHei UI", 9.5f);
            BackColor = Canvas;
            ForeColor = Ink;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.None;
            ClientSize = new Size(FormWidth, BaseClientHeight);
            DoubleBuffered = true;
            try
            {
                Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
                // 使用系统默认图标即可。
            }

            BuildHeader();
            BuildActionButtons();
            BuildStatus();
            BuildAdvancedPanel();
            BuildFooter();
            ApplyLayout();

            RefreshStatus();

            Shown += delegate
            {
                if (this.confirmPreview)
                {
                    Timer previewTimer = new Timer();
                    previewTimer.Interval = 450;
                    previewTimer.Tick += delegate
                    {
                        previewTimer.Stop();
                        previewTimer.Dispose();
                        OnDeleteBackupClick(this, EventArgs.Empty);
                    };
                    previewTimer.Start();
                }
            };
        }

        private void BuildHeader()
        {
            PillLabel versionPill = new PillLabel();
            versionPill.Text = "当前汉化版本：GitHub Desktop " + patch.Version;
            Size textSize = TextRenderer.MeasureText(versionPill.Text, versionPill.Font, new Size(int.MaxValue, 100), TextFormatFlags.NoPadding);
            versionPill.Location = new Point(36, 22);
            versionPill.Size = new Size(textSize.Width + 30, 28);
            Controls.Add(versionPill);

            Label title = new Label();
            title.Text = "GitHub Desktop 汉化工具";
            title.Font = new Font("Microsoft YaHei UI", 21.5f, FontStyle.Bold);
            title.ForeColor = Ink;
            title.BackColor = Canvas;
            title.AutoSize = true;
            title.Location = new Point(35, 56);
            title.UseMnemonic = false;
            Controls.Add(title);

            Label subtitle = new Label();
            subtitle.Text = "本地离线补丁管理器 · 安装、还原与备份";
            subtitle.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Regular);
            subtitle.ForeColor = Muted;
            subtitle.BackColor = Canvas;
            subtitle.AutoSize = true;
            subtitle.Location = new Point(37, 100);
            subtitle.UseMnemonic = false;
            Controls.Add(subtitle);

            PictureBox logo = new PictureBox();
            logo.Size = new Size(48, 48);
            logo.Location = new Point(FormWidth - 36 - 48, 30);
            logo.BackColor = Canvas;
            logo.SizeMode = PictureBoxSizeMode.Zoom;
            try
            {
                using (Icon appIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
                {
                    if (appIcon != null) logo.Image = appIcon.ToBitmap();
                }
            }
            catch
            {
                // 图标只是装饰，失败时留空。
            }
            Controls.Add(logo);
        }

        private RoundedButton CreateButton(string text, int top, int tabIndex)
        {
            RoundedButton button = new RoundedButton();
            button.Text = text;
            button.Font = new Font("Microsoft YaHei UI", 11.5f, FontStyle.Bold);
            button.BackColor = Canvas;
            button.Location = new Point(36, top);
            button.Size = new Size(FormWidth - 72, 58);
            button.CornerRadius = 12;
            button.BorderWidth = 1;
            button.TabIndex = tabIndex;
            Controls.Add(button);
            return button;
        }

        private void BuildActionButtons()
        {
            installButton = CreateButton("1. 一键安装汉化", 132, 0);
            installButton.NormalBackColor = Color.FromArgb(31, 111, 235);
            installButton.HoverBackColor = Color.FromArgb(26, 95, 208);
            installButton.PressedBackColor = Color.FromArgb(22, 75, 168);
            installButton.BorderColor = Color.FromArgb(31, 111, 235);
            installButton.ForeColor = Color.White;
            installButton.Click += OnInstallClick;

            restoreButton = CreateButton("2. 一键还原", 198, 1);
            restoreButton.NormalBackColor = Color.White;
            restoreButton.HoverBackColor = Color.FromArgb(243, 246, 250);
            restoreButton.PressedBackColor = Color.FromArgb(230, 237, 245);
            restoreButton.BorderColor = Color.FromArgb(208, 215, 222);
            restoreButton.ForeColor = Ink;
            restoreButton.Click += OnRestoreClick;

            deleteBackupButton = CreateButton("3. 一键删除备份（删除后无法再还原成英文）", 264, 2);
            deleteBackupButton.NormalBackColor = Color.White;
            deleteBackupButton.HoverBackColor = Color.FromArgb(255, 245, 245);
            deleteBackupButton.PressedBackColor = Color.FromArgb(255, 232, 232);
            deleteBackupButton.BorderColor = Color.FromArgb(232, 134, 130);
            deleteBackupButton.ForeColor = Danger;
            deleteBackupButton.Click += OnDeleteBackupClick;
        }

        private void BuildStatus()
        {
            statusLabel = new Label();
            statusLabel.Location = new Point(37, 334);
            statusLabel.Size = new Size(FormWidth - 74, 26);
            statusLabel.Font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
            statusLabel.ForeColor = Muted;
            statusLabel.BackColor = Canvas;
            statusLabel.AutoEllipsis = true;
            statusLabel.TextAlign = ContentAlignment.MiddleLeft;
            statusLabel.UseMnemonic = false;
            Controls.Add(statusLabel);
        }

        private Label CreateSectionLabel(string text, int x, int y)
        {
            Label label = new Label();
            label.Text = text;
            label.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
            label.ForeColor = Muted;
            label.BackColor = Color.White;
            label.AutoSize = true;
            label.Location = new Point(x, y);
            label.UseMnemonic = false;
            return label;
        }

        private Label CreatePathLabel(string text, int x, int y, int width)
        {
            Label label = new Label();
            label.Text = text;
            label.Font = new Font("Consolas", 8.4f, FontStyle.Regular);
            label.ForeColor = Color.FromArgb(36, 41, 47);
            label.BackColor = Color.FromArgb(246, 248, 250);
            label.AutoSize = false;
            label.AutoEllipsis = true;
            label.Location = new Point(x, y);
            label.Size = new Size(width, 30);
            label.Padding = new Padding(10, 0, 8, 0);
            label.TextAlign = ContentAlignment.MiddleLeft;
            label.UseMnemonic = false;
            return label;
        }

        private RoundedButton CreateSmallButton(string text, int x, int y)
        {
            RoundedButton button = new RoundedButton();
            button.Text = text;
            button.Font = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);
            button.BackColor = Color.White;
            button.ForeColor = Ink;
            button.NormalBackColor = Color.White;
            button.HoverBackColor = Color.FromArgb(243, 246, 250);
            button.PressedBackColor = Color.FromArgb(230, 237, 245);
            button.BorderColor = Color.FromArgb(208, 215, 222);
            button.BorderWidth = 1;
            button.CornerRadius = 8;
            button.Location = new Point(x, y);
            button.Size = new Size(100, 32);
            return button;
        }

        private void BuildAdvancedPanel()
        {
            toolTip = new ToolTip();
            toolTip.AutoPopDelay = 15000;
            toolTip.InitialDelay = 350;
            toolTip.ReshowDelay = 100;
            toolTip.ShowAlways = true;

            advancedPanel = new CardPanel();
            advancedPanel.Location = new Point(36, AdvancedTop);
            advancedPanel.Size = new Size(FormWidth - 72, AdvancedHeight);
            advancedPanel.BackColor = Color.White;
            advancedPanel.CornerRadius = 12;

            int panelWidth = advancedPanel.Width;
            int buttonX = panelWidth - 16 - 100;
            int pathWidth = buttonX - 12 - 16;

            advancedPanel.Controls.Add(CreateSectionLabel("汉化补丁安装位置", 16, 14));
            appPathLabel = CreatePathLabel(paths.AppDir, 16, 36, pathWidth);
            advancedPanel.Controls.Add(appPathLabel);

            openAppFolderButton = CreateSmallButton("打开文件夹", buttonX, 35);
            openAppFolderButton.TabIndex = 3;
            openAppFolderButton.Click += OnOpenAppFolderClick;
            advancedPanel.Controls.Add(openAppFolderButton);
            toolTip.SetToolTip(openAppFolderButton, "在资源管理器中打开汉化补丁的安装目录");

            advancedPanel.Controls.Add(CreateSectionLabel("英文备份位置", 16, 82));
            backupPathLabel = CreatePathLabel(paths.BackupRoot, 16, 104, pathWidth);
            advancedPanel.Controls.Add(backupPathLabel);

            openBackupFolderButton = CreateSmallButton("打开文件夹", buttonX, 103);
            openBackupFolderButton.TabIndex = 4;
            openBackupFolderButton.Click += OnOpenBackupFolderClick;
            advancedPanel.Controls.Add(openBackupFolderButton);
            toolTip.SetToolTip(openBackupFolderButton, "在资源管理器中打开英文原文件备份目录");

            toolTip.SetToolTip(appPathLabel, paths.AppDir);
            toolTip.SetToolTip(backupPathLabel, paths.BackupRoot);

            advancedPanel.Visible = false;
            Controls.Add(advancedPanel);
        }

        private void BuildFooter()
        {
            footerHint = new Label();
            footerHint.Text = "提示：操作前请先完全退出 GitHub Desktop";
            footerHint.Font = new Font("Microsoft YaHei UI", 8.7f, FontStyle.Regular);
            footerHint.ForeColor = Subtle;
            footerHint.BackColor = Canvas;
            footerHint.AutoSize = false;
            footerHint.Size = new Size(430, 32);
            footerHint.TextAlign = ContentAlignment.MiddleLeft;
            footerHint.UseMnemonic = false;
            Controls.Add(footerHint);

            toggleButton = new RoundedButton();
            toggleButton.Text = "▸ 高级选项";
            toggleButton.BackColor = Canvas;
            toggleButton.Font = new Font("Microsoft YaHei UI", 9.2f, FontStyle.Bold);
            toggleButton.ForeColor = Accent;
            toggleButton.NormalBackColor = Canvas;
            toggleButton.HoverBackColor = Color.FromArgb(231, 238, 246);
            toggleButton.PressedBackColor = Color.FromArgb(215, 229, 245);
            toggleButton.BorderWidth = 0;
            toggleButton.CornerRadius = 8;
            toggleButton.Size = new Size(112, 32);
            toggleButton.TabIndex = 5;
            toggleButton.Click += OnToggleAdvancedClick;
            toolTip.SetToolTip(toggleButton, "展开或折叠安装位置与备份位置");
            Controls.Add(toggleButton);
        }

        private void ApplyLayout()
        {
            int footerTop = expanded ? AdvancedTop + AdvancedHeight + FooterOffset : 388;
            int desiredHeight = expanded ? footerTop + 32 + 10 : BaseClientHeight;

            advancedPanel.Visible = expanded;
            toggleButton.Text = expanded ? "▾ 高级选项" : "▸ 高级选项";
            footerHint.Location = new Point(37, footerTop);
            toggleButton.Location = new Point(FormWidth - 36 - toggleButton.Width, footerTop);

            if (ClientSize.Height != desiredHeight)
            {
                ClientSize = new Size(FormWidth, desiredHeight);
            }
        }

        private void OnToggleAdvancedClick(object sender, EventArgs e)
        {
            expanded = !expanded;
            if (expanded)
            {
                appPathLabel.Text = paths.AppDir;
                backupPathLabel.Text = paths.BackupRoot;
                toolTip.SetToolTip(appPathLabel, paths.AppDir);
                toolTip.SetToolTip(backupPathLabel, paths.BackupRoot);
            }
            ApplyLayout();
        }

        private void RefreshStatus()
        {
            StatusReport status = L10nEngine.GetStatus(patch, paths);
            switch (status.State)
            {
                case InstallState.NotInstalled:
                    statusLabel.Text = "● 未检测到 GitHub Desktop " + patch.Version;
                    statusLabel.ForeColor = Danger;
                    break;
                case InstallState.Original:
                    statusLabel.Text = "● 当前界面：英文原版";
                    statusLabel.ForeColor = Accent;
                    break;
                case InstallState.Patched:
                    if (status.Backup == BackupState.Valid)
                    {
                        statusLabel.Text = "● 当前界面：已汉化 · 英文备份可用";
                        statusLabel.ForeColor = Success;
                    }
                    else if (status.Backup == BackupState.Missing)
                    {
                        statusLabel.Text = "● 当前界面：已汉化 · 备份已删除，无法自动还原";
                        statusLabel.ForeColor = Caution;
                    }
                    else
                    {
                        statusLabel.Text = "● 当前界面：已汉化 · 英文备份异常";
                        statusLabel.ForeColor = Caution;
                    }
                    break;
                case InstallState.Mixed:
                    statusLabel.Text = "● 文件状态不完整：部分为英文原版、部分已汉化";
                    statusLabel.ForeColor = Caution;
                    break;
                default:
                    statusLabel.Text = "● 检测到未知或被修改的文件，工具不会自动覆盖";
                    statusLabel.ForeColor = Danger;
                    break;
            }
        }

        private void OnInstallClick(object sender, EventArgs e)
        {
            OperationResult result;
            Cursor = Cursors.WaitCursor;
            try
            {
                result = L10nEngine.Install(patch, paths);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
            RefreshStatus();
            if (result.Success)
            {
                MessageBox.Show(this, result.Message, result.Changed ? "安装汉化完成" : "安装汉化",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show(this, result.Message, "无法安装汉化", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnRestoreClick(object sender, EventArgs e)
        {
            OperationResult result;
            Cursor = Cursors.WaitCursor;
            try
            {
                result = L10nEngine.Restore(patch, paths);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
            RefreshStatus();
            if (result.Success)
            {
                MessageBox.Show(this, result.Message, result.Changed ? "还原完成" : "还原",
                    MessageBoxButtons.OK, MessageBoxIcon.Information);
            }
            else
            {
                MessageBox.Show(this, result.Message, "无法还原英文", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnDeleteBackupClick(object sender, EventArgs e)
        {
            if (!Directory.Exists(paths.BackupRoot))
            {
                RefreshStatus();
                MessageBox.Show(this, "当前没有可删除的英文备份。", "删除备份", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            using (ConfirmDialog dialog = new ConfirmDialog(DeleteBackupWarning))
            {
                if (dialog.ShowDialog(this) != DialogResult.OK) return;
            }

            OperationResult result;
            Cursor = Cursors.WaitCursor;
            try
            {
                result = L10nEngine.DeleteBackup(patch, paths);
            }
            finally
            {
                Cursor = Cursors.Default;
            }
            RefreshStatus();
            if (result.Success)
            {
                MessageBox.Show(this, result.Message, "备份已删除", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else
            {
                MessageBox.Show(this, result.Message, "删除备份失败", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OpenFolder(string path, string missingMessage)
        {
            if (!Directory.Exists(path))
            {
                MessageBox.Show(this, missingMessage, "打开文件夹", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }
            try
            {
                ProcessStartInfo startInfo = new ProcessStartInfo();
                startInfo.FileName = "explorer.exe";
                startInfo.Arguments = "\"" + path + "\"";
                startInfo.UseShellExecute = true;
                Process.Start(startInfo);
            }
            catch (Exception ex)
            {
                MessageBox.Show(this, "无法打开文件夹：\n" + ex.Message, "打开文件夹", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void OnOpenAppFolderClick(object sender, EventArgs e)
        {
            OpenFolder(paths.AppDir, "未找到汉化补丁的安装目录：\n" + paths.AppDir +
                "\n\n请确认已安装 GitHub Desktop " + patch.Version + "，或应用已被卸载。");
        }

        private void OnOpenBackupFolderClick(object sender, EventArgs e)
        {
            OpenFolder(paths.BackupRoot, "未找到英文备份目录：\n" + paths.BackupRoot +
                "\n\n备份可能已被删除，或尚未安装过汉化。");
        }
    }
}
