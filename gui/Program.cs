// GitHub Desktop 汉化工具入口。正常双击进入 WinForms 界面；无界面模式仅供自动化测试/排障。
using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

[assembly: AssemblyTitle("GitHub Desktop 汉化工具")]
[assembly: AssemblyDescription("GitHub Desktop 简体中文补丁的本地安装、还原与备份管理工具")]
[assembly: AssemblyProduct("github_desktop汉化工具")]
[assembly: AssemblyVersion("4.0.1.0")]
[assembly: AssemblyFileVersion("4.0.1.0")]
[assembly: AssemblyInformationalVersion("适配 GitHub Desktop 4.0.1")]
[assembly: ComVisible(false)]

namespace GhdL10nTool
{
    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            string appDir = null;
            string backupRoot = null;
            string cliCommand = null;
            string outFile = null;
            bool startExpanded = false;
            bool confirmPreview = false;

            for (int i = 0; i < args.Length; i++)
            {
                string arg = args[i];
                if (arg == "--app-dir" && i + 1 < args.Length)
                {
                    appDir = args[++i];
                }
                else if (arg == "--backup-root" && i + 1 < args.Length)
                {
                    backupRoot = args[++i];
                }
                else if (arg == "--out" && i + 1 < args.Length)
                {
                    outFile = args[++i];
                }
                else if (arg == "--ui-expanded")
                {
                    startExpanded = true;
                }
                else if (arg == "--ui-confirm-preview")
                {
                    confirmPreview = true;
                }
                else if (arg == "--cli-status")
                {
                    cliCommand = "status";
                }
                else if (arg == "--cli-install")
                {
                    cliCommand = "install";
                }
                else if (arg == "--cli-restore")
                {
                    cliCommand = "restore";
                }
                else if (arg == "--cli-delete-backup")
                {
                    cliCommand = "delete-backup";
                }
            }

            if (cliCommand != null)
            {
                return RunCli(cliCommand, outFile, appDir, backupRoot);
            }

            try
            {
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                PatchInfo patch = L10nEngine.LoadPatch();
                L10nPaths paths = L10nEngine.ResolvePaths(patch, appDir, backupRoot);
                Application.Run(new MainForm(patch, paths, startExpanded, confirmPreview));
                return 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show("启动汉化工具失败：\n" + ex.Message, "GitHub Desktop 汉化工具",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }

        private static int RunCli(string command, string outFile, string appDir, string backupRoot)
        {
            string text;
            int exitCode;
            try
            {
                PatchInfo patch = L10nEngine.LoadPatch();
                L10nPaths paths = L10nEngine.ResolvePaths(patch, appDir, backupRoot);

                if (command == "status")
                {
                    StatusReport status = L10nEngine.GetStatus(patch, paths);
                    StringBuilder sb = new StringBuilder();
                    sb.AppendLine("OK");
                    sb.AppendLine("version=" + patch.Version);
                    sb.AppendLine("state=" + status.State);
                    sb.AppendLine("backup=" + status.Backup);
                    sb.AppendLine("original=" + status.OriginalCount);
                    sb.AppendLine("patched=" + status.PatchedCount);
                    sb.AppendLine("unknown=" + status.UnknownCount);
                    sb.AppendLine("missing=" + status.MissingCount);
                    sb.AppendLine("appDir=" + paths.AppDir);
                    sb.AppendLine("backupRoot=" + paths.BackupRoot);
                    text = sb.ToString();
                    exitCode = 0;
                }
                else
                {
                    OperationResult result;
                    if (command == "install") result = L10nEngine.Install(patch, paths);
                    else if (command == "restore") result = L10nEngine.Restore(patch, paths);
                    else if (command == "delete-backup") result = L10nEngine.DeleteBackup(patch, paths);
                    else throw new ArgumentException("未知的无界面命令：" + command);

                    text = (result.Success ? "OK" : "FAIL") + "\nchanged=" + (result.Changed ? "true" : "false") + "\n" + result.Message + "\n";
                    exitCode = result.Success ? 0 : 1;
                }
            }
            catch (Exception ex)
            {
                text = "FAIL\n" + ex.ToString() + "\n";
                exitCode = 1;
            }

            try
            {
                if (!string.IsNullOrEmpty(outFile))
                {
                    string directory = Path.GetDirectoryName(Path.GetFullPath(outFile));
                    if (!string.IsNullOrEmpty(directory)) Directory.CreateDirectory(directory);
                    File.WriteAllText(outFile, text, new UTF8Encoding(false));
                }
                Console.Out.Write(text);
            }
            catch
            {
                // winexe 没有附加控制台时忽略输出失败；--out 文件仍会写入。
            }
            return exitCode;
        }
    }
}
