// GitHub Desktop 汉化工具 - 本地补丁引擎（.NET Framework 4.x / C# 5）
// 补丁数据在编译时作为嵌入资源放进 exe，运行时不依赖外部 JSON、PowerShell 或网络。
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Web.Script.Serialization;

namespace GhdL10nTool
{
    public sealed class Replacement
    {
        public int Start { get; set; }
        public int End { get; set; }
        public string From { get; set; }
        public string To { get; set; }
    }

    public sealed class FilePatch
    {
        public string Name { get; set; }
        public string RelativePath { get; set; }
        public string OriginalSha256 { get; set; }
        public string PatchedSha256 { get; set; }
        public List<Replacement> Replacements { get; set; }
    }

    public sealed class PatchInfo
    {
        public string Name { get; set; }
        public string Version { get; set; }
        public string Language { get; set; }
        public List<FilePatch> Files { get; set; }
    }

    public sealed class L10nPaths
    {
        public string AppDir { get; set; }
        public string BackupRoot { get; set; }
    }

    public enum InstallState
    {
        NotInstalled,
        Original,
        Patched,
        Mixed,
        Unknown
    }

    public enum BackupState
    {
        Missing,
        Valid,
        Invalid
    }

    public sealed class StatusReport
    {
        public InstallState State { get; set; }
        public BackupState Backup { get; set; }
        public int OriginalCount { get; set; }
        public int PatchedCount { get; set; }
        public int UnknownCount { get; set; }
        public int MissingCount { get; set; }
    }

    public sealed class OperationResult
    {
        public bool Success { get; set; }
        public bool Changed { get; set; }
        public string Message { get; set; }

        public static OperationResult Ok(bool changed, string message)
        {
            return new OperationResult { Success = true, Changed = changed, Message = message };
        }

        public static OperationResult Fail(string message)
        {
            return new OperationResult { Success = false, Changed = false, Message = message };
        }
    }

    internal sealed class WritePlan
    {
        public FilePatch Patch { get; set; }
        public string TargetPath { get; set; }
        public string BackupPath { get; set; }
        public string NewText { get; set; }
        public string ExpectedHash { get; set; }
    }

    public static class L10nEngine
    {
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);
        private static PatchInfo cachedPatch;

        public static PatchInfo LoadPatch()
        {
            if (cachedPatch != null) return cachedPatch;

            Assembly asm = Assembly.GetExecutingAssembly();
            Stream stream = asm.GetManifestResourceStream("GhdL10n.Patch.json");
            if (stream == null)
            {
                foreach (string name in asm.GetManifestResourceNames())
                {
                    if (name.EndsWith("Patch.json", StringComparison.OrdinalIgnoreCase))
                    {
                        stream = asm.GetManifestResourceStream(name);
                        break;
                    }
                }
            }
            if (stream == null) throw new InvalidOperationException("程序中未找到内嵌的汉化补丁数据。");

            string json;
            using (stream)
            using (StreamReader reader = new StreamReader(stream, Encoding.UTF8))
            {
                json = reader.ReadToEnd();
            }

            JavaScriptSerializer serializer = new JavaScriptSerializer();
            serializer.MaxJsonLength = int.MaxValue;
            Dictionary<string, object> root = serializer.Deserialize<Dictionary<string, object>>(json);

            PatchInfo info = new PatchInfo();
            info.Name = Convert.ToString(root["name"]);
            info.Version = Convert.ToString(root["appVersion"]);
            info.Language = Convert.ToString(root["language"]);
            info.Files = new List<FilePatch>();

            Dictionary<string, object> files = (Dictionary<string, object>)root["files"];
            foreach (KeyValuePair<string, object> entry in files)
            {
                Dictionary<string, object> source = (Dictionary<string, object>)entry.Value;
                FilePatch file = new FilePatch();
                file.Name = entry.Key;
                file.RelativePath = Convert.ToString(source["path"]);
                file.OriginalSha256 = Convert.ToString(source["originalSha256"]);
                file.PatchedSha256 = Convert.ToString(source["patchedSha256"]);
                file.Replacements = new List<Replacement>();
                IEnumerable reps = (IEnumerable)source["replacements"];
                foreach (object item in reps)
                {
                    Dictionary<string, object> r = (Dictionary<string, object>)item;
                    file.Replacements.Add(new Replacement
                    {
                        Start = Convert.ToInt32(r["start"]),
                        End = Convert.ToInt32(r["end"]),
                        From = Convert.ToString(r["from"]),
                        To = Convert.ToString(r["to"])
                    });
                }
                info.Files.Add(file);
            }

            cachedPatch = info;
            return info;
        }

        public static L10nPaths ResolvePaths(PatchInfo patch, string appDirOverride, string backupRootOverride)
        {
            string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            string appDir;
            if (!string.IsNullOrEmpty(appDirOverride))
            {
                appDir = Path.GetFullPath(appDirOverride);
            }
            else
            {
                appDir = FindDefaultAppDir(patch.Version, localAppData);
            }

            string backupRoot;
            if (!string.IsNullOrEmpty(backupRootOverride))
            {
                backupRoot = Path.GetFullPath(backupRootOverride);
            }
            else
            {
                backupRoot = Path.Combine(localAppData, "GitHubDesktop", "l10n-backup", patch.Language + "-" + patch.Version);
            }
            return new L10nPaths { AppDir = appDir, BackupRoot = backupRoot };
        }

        private static string FindDefaultAppDir(string version, string localAppData)
        {
            List<string> candidates = new List<string>();
            candidates.Add(Path.Combine(localAppData, "GitHubDesktop", "app-" + version));
            string programFiles = Environment.GetEnvironmentVariable("ProgramFiles");
            if (!string.IsNullOrEmpty(programFiles))
            {
                candidates.Add(Path.Combine(Path.Combine(programFiles, "GitHub Desktop"), "app-" + version));
            }
            string programFilesX86 = Environment.GetEnvironmentVariable("ProgramFiles(x86)");
            if (!string.IsNullOrEmpty(programFilesX86))
            {
                candidates.Add(Path.Combine(Path.Combine(programFilesX86, "GitHub Desktop"), "app-" + version));
            }
            foreach (string candidate in candidates)
            {
                if (File.Exists(Path.Combine(candidate, "resources", "app", "renderer.js")) &&
                    File.Exists(Path.Combine(candidate, "resources", "app", "main.js")))
                {
                    return candidate;
                }
            }
            return candidates[0];
        }

        public static string GetTargetPath(L10nPaths paths, FilePatch file)
        {
            return Path.Combine(paths.AppDir, file.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        }

        public static string GetBackupPath(L10nPaths paths, FilePatch file)
        {
            return Path.Combine(paths.BackupRoot, file.RelativePath.Replace('/', Path.DirectorySeparatorChar));
        }

        public static string Sha256Hex(string text)
        {
            using (SHA256 sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Utf8NoBom.GetBytes(text));
                return BitConverter.ToString(hash).Replace("-", "").ToLowerInvariant();
            }
        }

        private static string ReadText(string path)
        {
            return File.ReadAllText(path, Utf8NoBom);
        }

        public static bool IsGitHubDesktopRunning()
        {
            try
            {
                return Process.GetProcessesByName("GitHubDesktop").Length > 0;
            }
            catch
            {
                return false;
            }
        }

        public static StatusReport GetStatus(PatchInfo patch, L10nPaths paths)
        {
            StatusReport report = new StatusReport();
            foreach (FilePatch file in patch.Files)
            {
                string target = GetTargetPath(paths, file);
                if (!File.Exists(target))
                {
                    report.MissingCount++;
                    continue;
                }
                try
                {
                    string hash = Sha256Hex(ReadText(target));
                    if (hash == file.OriginalSha256) report.OriginalCount++;
                    else if (hash == file.PatchedSha256) report.PatchedCount++;
                    else report.UnknownCount++;
                }
                catch
                {
                    report.UnknownCount++;
                }
            }

            int total = patch.Files.Count;
            if (report.MissingCount == total)
            {
                report.State = InstallState.NotInstalled;
            }
            else if (report.MissingCount > 0 || report.UnknownCount > 0)
            {
                report.State = InstallState.Unknown;
            }
            else if (report.PatchedCount == total)
            {
                report.State = InstallState.Patched;
            }
            else if (report.OriginalCount == total)
            {
                report.State = InstallState.Original;
            }
            else
            {
                report.State = InstallState.Mixed;
            }

            bool anyBackup = Directory.Exists(paths.BackupRoot);
            bool allValid = true;
            foreach (FilePatch file in patch.Files)
            {
                string backup = GetBackupPath(paths, file);
                if (!File.Exists(backup))
                {
                    allValid = false;
                    continue;
                }
                anyBackup = true;
                try
                {
                    if (Sha256Hex(ReadText(backup)) != file.OriginalSha256) allValid = false;
                }
                catch
                {
                    allValid = false;
                }
            }
            if (allValid && Directory.Exists(paths.BackupRoot)) report.Backup = BackupState.Valid;
            else if (anyBackup) report.Backup = BackupState.Invalid;
            else report.Backup = BackupState.Missing;

            return report;
        }

        private static string ApplyReplacements(string text, FilePatch file)
        {
            StringBuilder builder = new StringBuilder(text.Length + 4096);
            int cursor = 0;
            foreach (Replacement r in file.Replacements)
            {
                if (r.Start < cursor || r.End < r.Start || r.End > text.Length || r.From.Length != r.End - r.Start)
                {
                    throw new InvalidDataException("补丁数据中的替换范围无效：" + r.Start + ".." + r.End);
                }
                if (string.CompareOrdinal(text, r.Start, r.From, 0, r.From.Length) != 0)
                {
                    throw new InvalidDataException("原始文本与补丁不匹配（偏移 " + r.Start + "），此文件可能不是补丁针对的构建。");
                }
                builder.Append(text, cursor, r.Start - cursor);
                builder.Append(r.To);
                cursor = r.End;
            }
            builder.Append(text, cursor, text.Length - cursor);
            return builder.ToString();
        }

        private static void WriteVerified(string targetPath, string newText, string expectedHash)
        {
            string temp = targetPath + ".l10n.tmp";
            try
            {
                File.WriteAllText(temp, newText, Utf8NoBom);
                if (File.Exists(targetPath))
                {
                    File.Replace(temp, targetPath, null);
                }
                else
                {
                    File.Move(temp, targetPath);
                }
                string readBack = ReadText(targetPath);
                if (Sha256Hex(readBack) != expectedHash)
                {
                    throw new IOException("写入后校验失败：" + targetPath + "。请尝试重新安装 GitHub Desktop。");
                }
            }
            finally
            {
                try
                {
                    if (File.Exists(temp)) File.Delete(temp);
                }
                catch
                {
                    // 临时文件清理失败不影响已经完成的校验。
                }
            }
        }

        private static bool AllTargetsExist(PatchInfo patch, L10nPaths paths, out string missing)
        {
            foreach (FilePatch file in patch.Files)
            {
                string target = GetTargetPath(paths, file);
                if (!File.Exists(target))
                {
                    missing = target;
                    return false;
                }
            }
            missing = null;
            return true;
        }

        public static OperationResult Install(PatchInfo patch, L10nPaths paths)
        {
            try
            {
                if (IsGitHubDesktopRunning())
                {
                    return OperationResult.Fail("检测到 GitHub Desktop 正在运行。\n\n请完全退出 GitHub Desktop（包括系统托盘中的图标）后再点击“一键安装汉化”。");
                }

                string missing;
                if (!AllTargetsExist(patch, paths, out missing))
                {
                    return OperationResult.Fail("未找到 GitHub Desktop " + patch.Version + " 的安装文件：\n" + missing +
                        "\n\n请确认已安装该版本，且安装位置在默认目录。");
                }

                List<WritePlan> plans = new List<WritePlan>();
                foreach (FilePatch file in patch.Files)
                {
                    string target = GetTargetPath(paths, file);
                    string current = ReadText(target);
                    string hash = Sha256Hex(current);

                    if (hash == file.PatchedSha256) continue; // 已经是汉化版本，跳过

                    if (hash != file.OriginalSha256)
                    {
                        return OperationResult.Fail(file.Name + " 的 SHA-256 与目标版本 " + patch.Version +
                            " 不一致（可能安装了其他构建、文件已被修改或已被其他补丁改动）。\n\n为避免损坏应用，未写入任何文件。\n\n目标路径：" + target);
                    }

                    string backup = GetBackupPath(paths, file);
                    if (File.Exists(backup))
                    {
                        if (Sha256Hex(ReadText(backup)) != file.OriginalSha256)
                        {
                            return OperationResult.Fail("已有的英文备份校验失败：" + backup +
                                "\n\n无法确认备份完整，未修改应用文件。请先处理该备份文件。");
                        }
                    }

                    string newText;
                    try
                    {
                        newText = ApplyReplacements(current, file);
                    }
                    catch (Exception ex)
                    {
                        return OperationResult.Fail("生成汉化文件失败：" + ex.Message);
                    }
                    if (Sha256Hex(newText) != file.PatchedSha256)
                    {
                        return OperationResult.Fail(file.Name + " 生成结果的 SHA-256 与补丁清单不一致，可能补丁数据与本构建不匹配。未修改应用文件。");
                    }

                    plans.Add(new WritePlan
                    {
                        Patch = file,
                        TargetPath = target,
                        BackupPath = backup,
                        NewText = newText,
                        ExpectedHash = file.PatchedSha256
                    });
                }

                if (plans.Count == 0)
                {
                    return OperationResult.Ok(false, "当前已经是汉化版本，无需重复安装。\n\n如需恢复英文界面，请点击“2. 一键还原”。");
                }

                // 先确保英文备份完整存在，再写入任何目标文件。
                foreach (WritePlan plan in plans)
                {
                    if (!File.Exists(plan.BackupPath))
                    {
                        Directory.CreateDirectory(Path.GetDirectoryName(plan.BackupPath));
                        File.Copy(plan.TargetPath, plan.BackupPath, false);
                        if (Sha256Hex(ReadText(plan.BackupPath)) != plan.Patch.OriginalSha256)
                        {
                            return OperationResult.Fail("备份 " + plan.Patch.Name + " 校验失败，未修改应用文件。");
                        }
                    }
                }

                foreach (WritePlan plan in plans)
                {
                    WriteVerified(plan.TargetPath, plan.NewText, plan.ExpectedHash);
                }

                return OperationResult.Ok(true, "汉化安装完成！\n\n已写入 " + plans.Count +
                    " 个界面文件，请重新启动 GitHub Desktop。\n英文原文件已备份，可随时点击“2. 一键还原”。");
            }
            catch (UnauthorizedAccessException ex)
            {
                return OperationResult.Fail("没有权限写入安装目录。\n\n请尝试以管理员身份运行本工具，或检查文件是否被占用。\n\n详细信息：" + ex.Message);
            }
            catch (Exception ex)
            {
                return OperationResult.Fail("安装汉化时出现错误：\n" + ex.Message);
            }
        }

        public static OperationResult Restore(PatchInfo patch, L10nPaths paths)
        {
            try
            {
                if (IsGitHubDesktopRunning())
                {
                    return OperationResult.Fail("检测到 GitHub Desktop 正在运行。\n\n请完全退出 GitHub Desktop（包括系统托盘中的图标）后再点击“一键还原”。");
                }

                string missing;
                if (!AllTargetsExist(patch, paths, out missing))
                {
                    return OperationResult.Fail("未找到 GitHub Desktop " + patch.Version + " 的安装文件：\n" + missing);
                }

                List<WritePlan> plans = new List<WritePlan>();
                foreach (FilePatch file in patch.Files)
                {
                    string target = GetTargetPath(paths, file);
                    string current = ReadText(target);
                    string hash = Sha256Hex(current);

                    if (hash == file.OriginalSha256) continue; // 已是英文原版

                    if (hash != file.PatchedSha256)
                    {
                        return OperationResult.Fail(file.Name + " 当前内容的 SHA-256 既不匹配原始文件，也不匹配本补丁生成的文件（可能已被其他程序修改或版本已变化）。\n\n为避免覆盖未知内容，未执行还原。\n\n目标路径：" + target);
                    }

                    string backup = GetBackupPath(paths, file);
                    if (!File.Exists(backup))
                    {
                        return OperationResult.Fail("找不到 " + file.Name + " 的英文备份文件：\n" + backup +
                            "\n\n备份可能已被删除，无法自动还原。请重新安装官方 GitHub Desktop 以恢复英文界面。");
                    }
                    string backupText = ReadText(backup);
                    if (Sha256Hex(backupText) != file.OriginalSha256)
                    {
                        return OperationResult.Fail("英文备份文件校验失败：\n" + backup +
                            "\n\n无法安全还原。请重新安装官方 GitHub Desktop。");
                    }

                    plans.Add(new WritePlan
                    {
                        Patch = file,
                        TargetPath = target,
                        BackupPath = backup,
                        NewText = backupText,
                        ExpectedHash = file.OriginalSha256
                    });
                }

                if (plans.Count == 0)
                {
                    return OperationResult.Ok(false, "当前已经是英文原版，无需还原。");
                }

                foreach (WritePlan plan in plans)
                {
                    WriteVerified(plan.TargetPath, plan.NewText, plan.ExpectedHash);
                }

                return OperationResult.Ok(true, "已还原为英文原版界面。\n\n请重新启动 GitHub Desktop。英文备份文件仍保留，如不再需要可点击“3. 一键删除备份”。");
            }
            catch (UnauthorizedAccessException ex)
            {
                return OperationResult.Fail("没有权限写入安装目录。\n\n请尝试以管理员身份运行本工具，或检查文件是否被占用。\n\n详细信息：" + ex.Message);
            }
            catch (Exception ex)
            {
                return OperationResult.Fail("还原英文时出现错误：\n" + ex.Message);
            }
        }

        public static OperationResult DeleteBackup(PatchInfo patch, L10nPaths paths)
        {
            try
            {
                if (!Directory.Exists(paths.BackupRoot))
                {
                    return OperationResult.Ok(false, "当前没有可删除的英文备份。");
                }
                Directory.Delete(paths.BackupRoot, true);

                // 若上一级 l10n-backup 已经为空，一并清理（不删除非空目录）。
                try
                {
                    string parent = Path.GetDirectoryName(paths.BackupRoot);
                    if (!string.IsNullOrEmpty(parent) && Directory.Exists(parent) && Directory.GetFileSystemEntries(parent).Length == 0)
                    {
                        Directory.Delete(parent);
                    }
                }
                catch
                {
                    // 清理空的父目录失败不影响备份已删除的结果。
                }

                return OperationResult.Ok(true, "英文备份已删除。\n\n现在无法再通过本工具还原成英文界面；如需英文版，请重新安装官方 GitHub Desktop。");
            }
            catch (Exception ex)
            {
                return OperationResult.Fail("删除备份失败：\n" + ex.Message + "\n\n请确认没有程序正在占用备份目录。");
            }
        }
    }
}
