---
title: README
slug: readme
date: '2026-12-27'
category: 随笔
excerpt: ''
---

# GitHub Desktop 简体中文汉化工具
*本项目由AI辅助完成*

适用于 **Windows 版 GitHub Desktop 4.0.1** 的非官方汉化工具，支持一键安装中文界面、还原英文原版，以及管理英文备份。

![汉化工具主界面](docs/tool-default.png)

## 安装方法

**环境要求**：Windows 10/11，已安装 GitHub Desktop 4.0.1。

1. 完全退出 GitHub Desktop（包括系统托盘中的图标）。
2. 从 GitHub Releases 下载 `github_desktop汉化工具.exe`，双击运行。
3. 在工具中点击 **“1. 一键安装汉化”**，按提示点击“确定”。
4. 重新启动 GitHub Desktop，即可看到中文界面。

工具会自动校验版本与文件哈希、备份英文原文件，再写入中文界面；重复点击不会重复安装。如果不想用图形工具，也可以双击 `patches\4.0.1\install.cmd` 安装。

## 还原方法

1. 完全退出 GitHub Desktop。
2. 双击打开 `github_desktop汉化工具.exe`，点击 **“2. 一键还原”**，按提示点击“确定”。
3. 重新启动 GitHub Desktop，界面恢复为英文。

还原只会把两个界面文件恢复成英文原版，**不会卸载 GitHub Desktop，也不会影响仓库、登录状态或设置**。还原完成后英文备份仍会保留。

### 删除备份

确认已经恢复英文，或者以后不再需要还原英文时，可以在工具中点击 **“3. 一键删除备份（删除后无法再还原成英文）”**。

点击后会弹出二次确认窗口，提示：

> 请在删除备份前还原至英文界面否则删除后无法还原

窗口中有白色按钮 **“取消删除”** 和红色按钮 **“删除备份”**。只有点击红色按钮才会真正删除英文备份。**备份删除后本工具无法再还原成英文界面**，需要英文版时只能重新安装官方 GitHub Desktop。

![删除备份二次确认窗口](docs/tool-confirm.png)

## 备份文件说明

安装汉化前，工具会把被修改的两个英文原文件完整备份到备份目录：

- `renderer.js`：GitHub Desktop 的界面渲染文件。
- `main.js`：GitHub Desktop 的主进程文件（原生菜单、消息框等）。

备份仅用于“一键还原”，不包含你的仓库内容、登录信息或设置。只有备份完整且哈希校验通过时，还原才会执行；如果备份被删除或损坏，工具会拒绝还原并提示重新安装官方 GitHub Desktop。

还原英文后备份不会被自动删除，方便以后再次安装或还原；如确认不再需要，可使用“3. 一键删除备份”。官方卸载 GitHub Desktop 一般不会清理这个备份目录，不再需要时可以手动删除。

## 汉化补丁安装位置和备份文件位置

以默认按用户安装为例：

| 项目 | 路径 |
|---|---|
| GitHub Desktop 4.0.1 安装目录 | `%LOCALAPPDATA%\GitHubDesktop\app-4.0.1\` |
| 汉化补丁修改的文件 | `%LOCALAPPDATA%\GitHubDesktop\app-4.0.1\resources\app\renderer.js`<br>`%LOCALAPPDATA%\GitHubDesktop\app-4.0.1\resources\app\main.js` |
| 英文备份位置 | `%LOCALAPPDATA%\GitHubDesktop\l10n-backup\zh-CN-4.0.1\` |
| 备份中的原文件 | `%LOCALAPPDATA%\GitHubDesktop\l10n-backup\zh-CN-4.0.1\resources\app\renderer.js`<br>`%LOCALAPPDATA%\GitHubDesktop\l10n-backup\zh-CN-4.0.1\resources\app\main.js` |

汉化补丁没有独立的安装目录，它直接改写 GitHub Desktop 安装目录中的上述两个文件。工具右下角的 **“高级选项”** 展开后也会显示这两个位置，并可直接点击“打开文件夹”。

## 手动构建汉化工具（开发与维护）

如果需要从源码手动生成 `github_desktop汉化工具.exe`，请在 Windows 上使用 Windows PowerShell 运行仓库提供的构建脚本。

**环境要求**：Windows 10/11，系统已安装 .NET Framework 4.x（提供 `csc.exe` 编译器）；不需要安装 Node.js、Visual Studio 或 NuGet 包。请使用完整项目目录，确保根目录下同时有 `gui\build.ps1` 和 `patches\4.0.1\patch.json`。

1. 打开项目文件夹，在资源管理器地址栏输入 `powershell` 后按回车，或打开 PowerShell 并切换到项目根目录：

   ```powershell
   cd <项目根目录>
   ```

2. 在项目根目录运行以下命令：

   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File gui\build.ps1
   ```

3. 等待命令执行完成。成功后会输出生成文件的完整路径、大小和修改时间，产物位于：

   ```text
   dist\github_desktop汉化工具.exe
   ```

   如果 `dist` 目录不存在，脚本会自动创建；如果已有同名 exe，会直接覆盖。编译中间文件位于 `gui\build\`，可以忽略或手动清理。

这条命令只重新编译汉化工具本身，不会修改已安装的 GitHub Desktop，也不会改动你的备份。默认会把 `patches\4.0.1\patch.json` 内嵌进 exe；如果更新了词典并重新生成了 `patch.json`，需要再次运行本命令，新版本号和汉化数据才会生效。需要指定其他补丁或输出文件名时，可在命令末尾追加 `-PatchFile <补丁JSON路径> -OutFile <输出exe路径>`。

## 让自己的 AI 修改这个项目

仓库根目录的 [AGENTS.md](AGENTS.md) 是专门给 AI Agent 看的接手手册，包含实现原理、必须遵守的安全约束、增量汉化流程、新版本适配、其他语言支持、测试接口和已知局限。

把整个项目目录交给你的 AI（需要能读写文件和执行命令），然后让它先阅读该文件即可。可以直接复制下面的提示词：

```text
请先完整阅读仓库根目录的 AGENTS.md 和 README.md，严格按其中的约束修改本项目。
我的目标：<在这里写清楚你想修改或新增的内容>
完成后请运行相关检查与沙盒测试，说明改了哪些文件、测试结果如何、还有哪些风险或未完成项。
```

常见修改目标可以这样描述：

- **继续增量汉化**：`在现有简体中文基础上继续翻译 GitHub Desktop 4.0.1 剩余的界面文案，更新词典与补丁，重新编译 GUI，并按 AGENTS.md 做沙盒回归测试。`
- **适配新版本**：`为 Windows 版 GitHub Desktop <版本号> 制作适配补丁，保留现有 4.0.1 支持，重建新版本补丁、脚本和 GUI。`
- **制作其他语言补丁**：`在现有项目基础上新增 <语言代码> 的目标语言补丁，翻译词典并处理 AGENTS.md 中说明的多语言路径和格式限制。`
- **修改工具功能或界面**：说明具体交互、文案或视觉要求，并要求 AI 同步维护脚本版/GUI 引擎、补丁数据与文档。

AI 修改词典后需要重新生成 `patch.json`，修改补丁数据后还需要按上文“手动构建汉化工具”一节重新构建 GUI；这些步骤、编码注意事项和沙盒验证方法都已写在 `AGENTS.md` 中。

---

本项目以 MIT 许可开源，详见 [LICENSE](LICENSE)。项目为非官方社区作品，与 GitHub, Inc. 无关联。
