GitHub Desktop 简体中文补丁 4.0.1（非官方）
============================================

适用版本：Windows 版 GitHub Desktop 4.0.1（默认按用户安装，位于 %LOCALAPPDATA%\GitHubDesktop\app-4.0.1）
当前规模：443 个词条，652 处界面文案替换（renderer.js 572 处，main.js 80 处）

【安装】
1. 先完全退出 GitHub Desktop（包括系统托盘图标）。
2. 双击 install.cmd。
   如果系统提示脚本执行策略限制，也可以打开 PowerShell 或命令提示符，在本目录运行：
   powershell -NoProfile -ExecutionPolicy Bypass -File apply.ps1
3. 脚本会校验版本和 SHA-256，备份英文原文件，再写入中文界面；显示“完成”后启动 GitHub Desktop。

脚本只改写 app-4.0.1\resources\app\renderer.js 和 main.js，不修改 GitHubDesktop.exe，不联网，也不会注入运行时脚本。
英文原文件备份在 %LOCALAPPDATA%\GitHubDesktop\l10n-backup\zh-CN-4.0.1\。
安装可以重复运行：已汉化的文件会自动跳过。
如果安装位置不在默认目录，或安装目录被自定义，可指定：
   powershell -NoProfile -ExecutionPolicy Bypass -File apply.ps1 -AppDir "C:\Users\你的用户名\AppData\Local\GitHubDesktop\app-4.0.1"

【还原英文】
先退出应用，再双击 uninstall.cmd；或运行：
   powershell -NoProfile -ExecutionPolicy Bypass -File restore.ps1
脚本会从备份还原并校验 SHA-256。备份文件会保留。

【关于更新】
GitHub Desktop 自动更新后会使用新的 app-<新版本> 目录，本补丁只针对 4.0.1，不会自动迁移到新版本，旧目录也可能被更新程序清理。
升级后请使用对应新版本的补丁；本补丁包不适用于其他版本，遇到哈希不一致会拒绝修改。

【已知局限】
- 这是核心界面的汉化，并非 100% 全覆盖；未收录的设置项、错误提示、Copilot/法律条款等会保持英文。
- date-fns 等运行时库生成的相对时间（如 “5 minutes ago”）仍为英文；硬编码的 “just now” 已译为“刚刚”。
- 系统原生文件选择框等由 Windows/Electron 提供的界面跟随系统语言，不受本补丁控制。
- 仓库名、分支名、提交信息、文件名等用户数据不会被改写。
- 本补丁为非官方社区作品，与 GitHub, Inc. 无关联；不包含 GitHub Desktop 的可执行文件或商标素材。

更多原理、词条维护和版本适配说明见项目根目录的 README.md。
