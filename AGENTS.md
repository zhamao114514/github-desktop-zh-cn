# AGENTS.md — AI Agent 项目接手手册

> 读者：接手本仓库的 AI 编程 Agent（也适合人类维护者查阅）。
> 面向用户的说明见 [README.md](README.md)；本文件记录**实现细节、硬性约束、标准作业流程和已知技术债**。若文档与代码不一致，以代码为准，并在完成改动后同步更新本文件。

## 0. 项目一句话与当前快照

这是一个 **非官方** 的 GitHub Desktop 简体中文静态汉化工程：解析已安装应用的 webpack bundle，只替换命中词典的界面字符串字面量/模板，生成带 SHA-256 校验的补丁描述；同时提供 PowerShell 脚本和 C# WinForms 单文件 GUI 来安装、还原、删除备份。

当前仓库状态（改动后请同步更新本快照）：

| 项目 | 当前值 |
|---|---|
| 目标应用 | Windows 版 GitHub Desktop `4.0.1`，`resources/app` 为解包目录 |
| 目标 bundle | `renderer.js`（约 4.2 MB，React 界面）+ `main.js`（约 237 KB，原生菜单/消息框） |
| 默认语言 | `zh-CN` |
| 词典规模 | `renderer.json` 363 条、`main.json` 80 条；共 443 条，全部命中 |
| 替换数量 | `renderer.js` 572 处、`main.js` 80 处，共 652 处 |
| GUI | `gui/`，C# 5 / .NET Framework 4.x WinForms；构建输出 `dist/github_desktop汉化工具.exe`（被 `.gitignore` 忽略） |
| 脚本 | `patches/4.0.1/{apply,restore}.ps1` + `.cmd` 包装，读取同目录 `patch.json` |
| 构建/校验工具 | Node.js ≥18（实测 v24），`tools/ghd-l10n.cjs` + `tools/lib/scanner.cjs` + vendored acorn 8.19.2 |
| 辅证 | 4.0.1 安装目录附带 `renderer.js.map`、`main.js.map`，内含原始 TypeScript `sourcesContent`，可用于查上下文 |

**首先确认任务类型**：增量翻译见 §4；适配新版 GitHub Desktop 见 §5；新增目标语言见 §6；改 GUI/发布见 §7。

## 1. 硬性红线（先读）

1. **不要修改真实安装做实验。** 先在 `test/` 或系统临时目录构造沙盒副本（见 §8），用 GUI 的 `--app-dir` / `--backup-root` 或脚本的 `-AppDir` 测试。真实安装只在沙盒通过并按需要征得用户确认后才操作。
2. **不要删除真实英文备份做测试。** 真实路径：`%LOCALAPPDATA%\GitHubDesktop\l10n-backup\<lang>-<version>\`。`--cli-delete-backup` 和 GUI 的删除逻辑都会直接删除目录，**只能指向沙盒 backup root**。真实场景删除备份必须由用户明确确认，且删除后本工具没有自动还原兜底。
3. **绝不能去掉版本/SHA-256 校验，也不能退化成全局搜索替换。** 未知哈希必须拒绝写入并保持文件不变。已有测试核心就是这一点。
4. **不提交构建产物和中间分析文件。** `dist/`、`gui/build/`、`catalog/`、`test/`、`research/` 均被 `.gitignore` 忽略；发布 exe/zip 走 GitHub Releases。
5. **不泄露隐私。** 提交前检查文档、截图、日志里不能出现真实用户名路径、仓库名、账户/头像、token。已有 `docs/tool-default.png`、`docs/tool-confirm.png` 是脱敏/安全截图；重启 GUI 截高级选项图时不要直接展示真实 `C:\Users\<用户名>` 路径，建议用沙盒路径或在忽略目录中处理。
6. **词典与 `patch.json` 是 UTF-8 无 BOM JSON。** Node 的 `JSON.parse(fs.readFileSync(...,'utf8'))` 不会自动去 BOM。**PowerShell 脚本（`.ps1`）含中文则必须保留 UTF-8 BOM**，否则 Windows PowerShell 5.1 会乱码/语法错误。
7. **不要用 Windows PowerShell 5.1 的 `ConvertFrom-Json` / `ConvertTo-Json` 回写词典。** `renderer.json` 同时含 `"Not now"` 与 `"Not Now"`，PS 5.1 键名大小写不敏感会报重复键；回写还可能改编码/顺序。用 Node `JSON.parse`/`JSON.stringify`、Python 或直接文本编辑。编辑后验证 `node -e "JSON.parse(require('fs').readFileSync(...,'utf8'))"` 与 `check`。

## 2. 仓库地图与代码入口

```text
AGENTS.md                 本文件
README.md                 面向用户的简明说明（简介、安装/还原/删除备份、路径、如何让 AI 修改）
LICENSE                   MIT
.gitignore
docs/                     仅两张安全截图：tool-default.png、tool-confirm.png
gui/
  Program.cs              入口；程序集版本属性；隐藏 --cli-* 测试参数解析
  MainForm.cs             主窗体布局/事件：版本标签、三按钮、状态、高级选项、打开文件夹
  ConfirmDialog.cs        删除备份二次确认（白色取消 / 红色删除，默认焦点在取消）
  UiControls.cs           自绘 RoundedButton/CardPanel/PillLabel/WarningIcon
  L10nEngine.cs           GUI 内嵌补丁引擎：解析 JSON、哈希、状态、安装/还原/删除
  app.ico, app.manifest   图标、DPI/权限清单
  build.ps1               csc 编译脚本（默认输出 dist/github_desktop汉化工具.exe）
locales/zh-CN/
  renderer.json           渲染层词典（363 条，其中 30 条为对象控制形式）
  main.json               主进程词典（80 条，均为字符串形式）
patches/4.0.1/
  patch.json              当前版本补丁描述（103 KB 左右）：哈希 + 652 处替换
  apply.ps1, restore.ps1  PowerShell 安装/还原；共享同一套 JSON 语义
  install.cmd, uninstall.cmd
  README.txt              随脚本包分发的说明
tools/
  ghd-l10n.cjs            CLI：scan / check / build / verify
  lib/scanner.cjs         AST 扫描、占位符、替换生成、applyReplacements
  vendor/acorn/           acorn 8.19.2（MIT；acorn.js + LICENSE）
```

运行时路径（Windows）：

```text
应用目录:   %LOCALAPPDATA%\GitHubDesktop\app-<version>\
目标文件:   %LOCALAPPDATA%\GitHubDesktop\app-<version>\resources\app\renderer.js
            %LOCALAPPDATA%\GitHubDesktop\app-<version>\resources\app\main.js
备份目录:   %LOCALAPPDATA%\GitHubDesktop\l10n-backup\<language>-<version>\
            备份保持 resources\app\renderer.js / main.js 原相对结构，内容必须是英文原文件
```

`tools/ghd-l10n.cjs` 的默认版本在顶部 `DEFAULT_VERSION`（当前 `'4.0.1'`），默认语言 `'zh-CN'`；`gui/build.ps1` 默认 `-PatchFile patches\4.0.1\patch.json` 与默认输出路径；`gui/Program.cs` 程序集版本/说明仍是 `4.0.1.0` / `适配 GitHub Desktop 4.0.1`。做新版本时都要检查这些硬编码点。

## 3. 原理、数据结构与代码语义

### 3.1 为什么是静态 AST 改写

bundle 是压缩后的 webpack 输出，应用自身没有 i18n 资源；`locales/*.pak` 是 Chromium 自带界面，不能用于 GitHub Desktop 文案。运行时不注入脚本，也不改写用户数据；只在构建期把命中的原始字符串切片替换为译文字符串，然后重写整个 bundle。

### 3.2 扫描阶段（`tools/lib/scanner.cjs`）

- `parseBundle(code)`：acorn，`ecmaVersion:'latest'`、`sourceType:'script'`、允许 return/await 顶层等。4.0.1 的 renderer 约 88 万 AST 节点。
- `TEXT_PROPS`：React 文本属性白名单（`title`、`label`、`placeholder`、`aria-label`、`ariaLabel`、`tooltip`、`buttonText`、`okButtonText`、`cancelButtonText`、`description`、`summaryText`、`alt` 等）。**`type`/`role`/`className`/`value`/`id` 等逻辑属性故意不在白名单。**
- `scanBundle` 的候选来源：
  1. **UI 候选**：对每个 `*.createElement(type, props, ...children)` 调用，遍历 children（index ≥2）和 props 对象中命中 `TEXT_PROPS` 的值；`collectUi` 支持字符串、模板、`+` 拼接、条件、逻辑、数组、序列等表达式外壳。`c.ui = true`，`kinds` 记录 `text` 或 `prop:<name>`。
  2. **全局值候选**：遍历整棵 AST，收集值位置的字符串字面量（排除属性键、成员访问非计算属性、`"use strict"` 指令、模块 source、label、switch test 等）、非 tagged 模板、最外层 `+` 拼接。`c.ui` 可能为 false，`kinds` 含 `value`。
  3. 同一节点两路命中时按 `start:end` 合并。
- 模板键：`templatePattern` 把 `${exprN}` 替换成 `{N}`，键是 cooked 文本拼接（例如 `` `Pull ${e}` `` → `Pull {0}`）；非法转义 cooked 为 null 时跳过。
- 拼接键：`flattenPlus` 把字符串字面量/无表达式模板归为静态文本，其它表达式归为 `{N}`；只记录最外层 `+`。例如 `(c ? "Hide" : "Show") + " Toggle Chan&ges Filter"` → `{0} Toggle Chan&ges Filter`。
- 注意：不在 `createElement` 直接位置、也不在值位置字面量里的运行时拼接（例如库根据数字生成的 `5 minutes ago`）无法静态覆盖。

### 3.3 替换选择与生成（`computeReplacements` / `buildReplacement`）

- 对每个候选取词典条目，统一为对象 `{ text, scope?, only?, exclude? }`；忽略以 `$` 开头的元字段；`text` 非空且不等于原键才替换。
- 过滤规则：
  - `scope === "ui"`：只允许 `c.ui === true`。
  - `only`：`c.start` 必须在数组内。
  - `exclude`：`c.start` 不能在数组内。
  - 偏移是**原始 bundle 的 UTF-16 代码单元偏移**（Node/PowerShell/.NET 字符串索引一致；不是字节偏移），针对具体版本构建。
- 候选按 `start` 升序、同起点 `end` 降序；**外层命中后内层重叠候选被跳过**。所以外层模板/拼接已翻译时，嵌套的独立词条可能不参与替换，并可能在 `check` 中显示“未命中”；反之若外层未命中，内层字面量仍可按词典替换。这也是 `Commit` 这类混合词用 `only` 精确放行的原因。
- 生成：
  - 字面量：`JSON.stringify(translation)`（转义引号/换行，并转义 U+2028/U+2029）。
  - 模板：只重写整个模板表达式，未使用的表达式不输出、不求值；新静态片段经 `escapeTemplateText` 转义 `\`、反引号、`${`、`\r` 等。
  - `+` 拼接：重写为带括号的字符串拼接；未使用的表达式不输出；引用到的表达式按原顺序重新拼接。
- 占位符（`parsePlaceholders`）：
  - 只有 `{0}`…`{N-1}` 是占位符；译文**使用到的**占位符必须严格升序、每个最多一次、不能越界；
  - **可以省略**占位符（如英文复数后缀 `{1}`/`{2}`，或平台名），省略的表达式不输出；
  - 不支持重排（`{1} {0}`）或重复引用（`{0}…{0}`）；不匹配会产生 warning，`build` 会拒绝有 warning 的补丁。
- 生成的 replacement 含 `{start,end,from,to,type,key,ui}`；`patch.json` 只持久化 `{start,end,from,to}`，按 start 升序排列。`from` 是原始代码切片（字面量包含引号，模板/拼接包含完整表达式）；安装时逐条校验 `from` 后拼接 `to`。

### 3.4 `patch.json` schema（`patches/<version>/patch.json`）

```jsonc
{
  "schema": 1,
  "name": "GitHub Desktop 简体中文补丁",
  "language": "zh-CN",
  "appVersion": "4.0.1",
  "generatedAt": "ISO-8601（每次 build 变化，会制造 diff 噪声）",
  "stats": { "dictionaryEntries": 443, "replacements": 652 },
  "files": {
    "renderer.js": {
      "path": "resources/app/renderer.js",
      "originalSha256": "…", "patchedSha256": "…",
      "originalBytes": 4225600, "patchedBytes": 4225296,
      "replacementCount": 572,
      "replacements": [{ "start": 123, "end": 135, "from": "\"原文\"", "to": "\"译文\"" }]
    },
    "main.js": { "…": "同上，80 处" }
  }
}
```

哈希是文本按 UTF-8 编码后的 SHA-256（小写 hex）。当前 4.0.1 原始 bundle **无 UTF-8 BOM**；工具链按无 BOM 读取/写回。若未来版本带 BOM，Node 的字符串偏移与 .NET/PowerShell 自动去 BOM 行为会不一致，必须先统一读取语义。

### 3.5 两个执行引擎（必须行为一致）

- `gui/L10nEngine.cs`（C# 5 语法）：
  - `LoadPatch()`：从程序集资源 `GhdL10n.Patch.json` 读取并 `JavaScriptSerializer` 解析（注意数组是 `ArrayList`/`IEnumerable`）。
  - `ResolvePaths()`：默认找 `%LOCALAPPDATA%\GitHubDesktop\app-<version>`，其次 Program Files；支持覆盖。
  - `GetStatus()`：逐文件哈希 → `Original` / `Patched` / `Mixed` / `Unknown` / `NotInstalled`；备份状态 `Valid` / `Invalid` / `Missing`。
  - `Install()`：检查运行进程 → 目标存在 → 每个文件已 patched 则跳过、哈希不符则整体拒绝 → 校验/建立备份 → `ApplyReplacements` → 期望哈希比对 → `File.Replace` 原子替换并读回校验。只有部分文件需要写才写，成功信息区分 `changed`。
  - `Restore()`：已 original 跳过；哈希既非 original 也非 patched 拒绝；必须备份存在且哈希等于 original；写回 original 并读回校验。**无备份不会尝试反向还原。**
  - `DeleteBackup()`：`Directory.Delete(BackupRoot, true)`；若父目录 `l10n-backup` 为空一并删除。
- `patches/<version>/apply.ps1` / `restore.ps1`：与上面等价，读同目录 `patch.json`；备份根使用 `$env:LOCALAPPDATA`，`-Force` **只绕过运行中进程检测**，不绕过哈希。`restore.ps1` 找不到备份会报错并提示重装官方应用，不删除备份。
- **改动任一引擎的校验/写入/备份语义时，必须同步另一个引擎并测试两条路径**；还要确认 `patch.json` schema 未破坏。

### 3.6 CLI 行为（`tools/ghd-l10n.cjs`）

| 命令 | 作用 / 选项 |
|---|---|
| `node tools/ghd-l10n.cjs scan [renderer\|main]` | 默认输出 JSON 到 stdout：`bundle,version,uniqueKeys,occurrences,items[{key,count,types,kinds,samples}]`。`--format keys` 只输出键数组；`--samples N` 控制样本数；`--all-values` 包含非 UI 全局候选（数量巨大，慎用）。默认只列 `c.ui` 候选。 |
| `node tools/ghd-l10n.cjs check` | 输出每个 bundle 的词条数/命中/替换数、占位符 warning（`!`）、未命中键、含非 UI 命中的键及上下文。`--verbose` 展开所有冲突上下文与 only 偏移上下文。非零退出仅当有 warning。 |
| `node tools/ghd-l10n.cjs build` | 校验词典 → 生成替换 → 语法自检 → 写 `patches/<appVersion>/patch.json`。有 warning 会抛错。`--stdout-artifacts` 只把 patch JSON 打到 stdout（摘要到 stderr），不写文件。 |
| `node tools/ghd-l10n.cjs verify` | 检查**真实安装目录**文件是 original/patched/未知，并对 patched 文件做 acorn 语法检查；`--patch <路径>` 可指定其他 patch.json。 |
| 通用选项 | `--app-dir <dir>`、`--version <v>`、`--lang <lang>`、`--verbose`。`check/build/scan` 走 `findSourceDir`；`verify` 走 `findAppDir`。 |

`findSourceDir` 自动回退：若默认安装文件哈希匹配当前 `patches/<version>/patch.json` 的 patched 哈希，且 `%LOCALAPPDATA%\GitHubDesktop\l10n-backup\<lang>-<version>` 中两个文件均匹配 original 哈希，则 `scan/check/build` 自动用英文备份作为只读源（stderr 提示）。若备份不存在，会抛错并要求 `--app-dir` 指向未修改 app 目录。**`verify` 不自动回退，永远看真实安装。** 另一个语言的备份名是 `<lang>-<version>`；`findSourceDir` 先读默认 `patches/<version>/patch.json` 再用 `opts.lang || patch.language`，多语言场景要注意这一点（§6）。

### 3.7 常见 CLI 环境坑

- Node 写文件受限的执行环境：用 `build --stdout-artifacts` 输出 stdout，由 PowerShell/.NET 以 UTF-8 无 BOM 写文件；不要用 PowerShell 5.1 的 `>`/`Out-File` 默认编码写 JSON（会成 UTF-16 或带 BOM）。
- PowerShell 5.1 的脚本文本需 UTF-8 BOM。`gui/build.ps1`、`patches/*/apply.ps1`、`restore.ps1` 当前都带 BOM；用会剥离 BOM 的补丁工具编辑后要补回：
  ```powershell
  $p='gui\build.ps1'; $b=[IO.File]::ReadAllBytes($p)
  if (-not ($b.Length -ge 3 -and $b[0] -eq 0xEF -and $b[1] -eq 0xBB -and $b[2] -eq 0xBF)) {
    [IO.File]::WriteAllBytes($p, [byte[]]([byte[]](0xEF,0xBB,0xBF) + $b))
  }
  ```
- `.cmd` 只做 ASCII 包装（`chcp 65001` 后调用 powershell.exe），不要塞中文。
- `gui/build.ps1` 使用 `/codepage:65001`、`/resource:"<绝对路径>",GhdL10n.Patch.json`（逗号必须在引号外）；C# 源码是 C# 5 风格（无 `$""`、`?.`、pattern matching 等）。

## 4. 标准流程：增量汉化（中文或补充词条）

### 4.1 先确认基线健康

```powershell
node tools/ghd-l10n.cjs check
node tools/ghd-l10n.cjs verify
```

期望基线：renderer 363/363 命中、572 处（其中 492 处 UI）无 warning；main 80/80、80 处；`verify` 显示 patched 且语法通过（或 original，如果本机未打补丁）。若基线不同，先查明是否环境/版本变化。

### 4.2 找候选文案

```powershell
# 候选扫描输出放到被 .gitignore 忽略的 catalog/，不要提交
# PowerShell 5.1 请用 .NET 写无 BOM 的 UTF-8；PowerShell 7/bash 可直接重定向
New-Item -ItemType Directory -Path .\catalog -Force | Out-Null
$scanText = (& node tools/ghd-l10n.cjs scan renderer) -join "`n"
[IO.File]::WriteAllText((Join-Path $PWD 'catalog\renderer-candidates-4.0.1.json'), $scanText + "`n", (New-Object System.Text.UTF8Encoding($false)))
# 只看键或改样本数
node tools/ghd-l10n.cjs scan renderer --format keys
node tools/ghd-l10n.cjs scan renderer --samples 4
```

- `items[].key` 是可用词典键；`count` 出现次数；`kinds` 可见 `text` / `prop:xxx`；`samples` 是压缩代码上下文。
- 只出现在变量/返回值的动态文案可能不在 `scan`（因为非 `ui`），但仍在全局候选中；需要时可用 `--all-values` 或直接 `check --verbose` 针对已知词观察。
- 需要原始 TSX 上下文时：读 `%LOCALAPPDATA%\GitHubDesktop\app-4.0.1\resources\app\renderer.js.map` / `main.js.map` 的 `sourcesContent`（它包含应用源码）。把临时提取结果放 `research/`（已忽略），**不要提交上游源码全文**。安装目录当前有这两个 map 文件。
- 优先级建议：核心界面高频完整句 → 按钮/菜单/占位符 → 提示和错误句 → 低频 Copilot/法律长文；内联拆句（`" into "`、`" on "`）不要机械逐词直译，宁可暂留英文或结合整句上下文处理。

### 4.3 写词条

在 `locales/zh-CN/renderer.json` 或 `main.json` 添加/修改键值。键必须与原文完全一致：大小写、首尾空格、标点（`…` vs `...`、`’` vs `'`）、`&` 助记符、换行。值可以是字符串或对象：

```json
{
  "Pull {0} with rebase": "以变基方式拉取 {0}",
  "Path": { "text": "路径", "scope": "ui" },
  "Commit": { "text": "提交", "only": [3349238, 3376246] },
  "Some Runtime Text": { "text": "某运行时文案", "exclude": [1234567] }
}
```

何时用哪种形式：

| 情形 | 处理 |
|---|---|
| 纯界面整句/按钮/独特短语，仅作显示 | 直接用字符串（全局值位置替换） |
| 同形词还用于逻辑常量（环境变量、凭据属性、按键名、动作 ID、CSS 类名拼接、协议值、枚举比较等） | 优先 `{"text":"…","scope":"ui"}`，只改 UI 渲染位置；确认切换后该条仍被 UI 命中 |
| 词同时有真实 UI 用途和非 UI 用途，`scope:"ui"` 会漏掉真实 UI（例如 `Commit` 在 helper 返回按钮文字） | 用 `only:[start,…]` 精确放行；偏移来自 `check --verbose` 的 `@start`，只针对当前版本构建 |
| 某处命中是误伤 | 用 `exclude:[start,…]` 排除该偏移 |
| 需要看每条冲突上下文/only 是否失效 | `node tools/ghd-l10n.cjs check --verbose` |

已有安全作用域例子：`Account`/`Password`（keytar 凭据属性）、`Path`（环境变量）、`Delete`（键盘按键名+枚举）、`Done`（CSS 类名拼接）、`repository`（菜单动作 ID）、`Error`（错误名/上报）、`Changes`/`History` 等 TS 枚举显示名、`None`（Copilot 模型选项值）。**新增任何单短词前一定先跑 `check --verbose`。**

`main.json` 没有 React UI 标记，所有命中在报告中都归为“非 UI”，这属于正常现象；但仍必须人工审阅上下文，防止改到原生逻辑字符串。主进程键含 Windows `&` 助记符/省略号，值可保留助记符如 `"文件(&F)"`。

### 4.4 模板与占位符

- 英文键里 `{0}` `{1}` 是模式占位符。译文只能使用原索引占位符，必须按 `{0}`,`{1}`… 升序、每个最多一次；**可在译文中省略**不需要的占位符（复数后缀、平台名等）。
- 例：`"{0} changed file{1}"` → `"{0} 个更改的文件"`；`"View the files of your repository in {0}"` 若保留 `{0}` 则把 `Explorer` 也译为“资源管理器”，或省略 `{0}` 改写为固定“文件资源管理器”。
- 中文语序需要重排占位符、或需要多复数列时，现有引擎不支持；改写句子保持顺序，或把引擎扩展列为任务（见 §9），不要绕过校验手工改 `patch.json`。
- 若外层模板/拼接命中，嵌套词会被跳过；不要因为外层已翻译又重复添加内层条目，除非外层模式未命中时想作为降级。
- 字面量译文里的引号/反斜杠会被 `JSON.stringify` 正确处理；模板译文的 `` ` ``、`${`、`\` 会被 `escapeTemplateText` 转义；直接写中文全角标点即可，不需要 HTML 实体。

### 4.5 闭环验证与交付

```powershell
node tools/ghd-l10n.cjs check            # 必须无 ! warning；确认未命中与新冲突
node tools/ghd-l10n.cjs check --verbose  # 审查新增/变化的冲突上下文
node tools/ghd-l10n.cjs build            # 重建 patches/4.0.1/patch.json；检查 stats 变化
# 如果改了 patch.json，必须重建 GUI（GUI 内嵌的是编译时快照）
powershell -NoProfile -ExecutionPolicy Bypass -File gui\build.ps1
```

- `check` 的“未命中词条”可能是键写错、版本变了，也可能被已命中的外层模板/拼接覆盖。确认后用 Node/Python 清理无用键（保持 UTF-8 无 BOM）。
- `build` 会重新解析修补后的 bundle；如果有 warning 会失败。`generatedAt` 每次变化属于预期，不要为了消除 diff 手工改坏时间戳。
- 若本机已打补丁，`scan/check/build` 自动读英文备份；要 `verify` 真实安装请先按 §8 在沙盒验证，真实安装操作需谨慎并确保备份可用。
- 统计数字同步点：`patches/<version>/README.txt`、本文件 §0（以及新增语言时的独立覆盖说明）。`README.md` 只保留面向普通用户的简明安装/还原说明，不再维护翻译统计或验证记录。
- 新增翻译量大时可按主题分批提交，但每批必须保证所有现有测试仍过、哈希/备份语义未变。 

## 5. 标准流程：适配新的 Windows GitHub Desktop 版本

当前只支持 Windows、`resources/app` 解包目录布局。若新版改为 `app.asar`、macOS/Linux 或不同路径，属于架构性改动，先做调研并在报告里说明，不要静默失败。

1. **保留原始文件**。安装新版 `app-<new>` 后，从原安装目录复制一份未被任何补丁修改的 `renderer.js`、`main.js` 到沙盒/备份；若目标版本当前已打补丁，不要从它当源；可用官方安装包缓存 `%LOCALAPPDATA%\GitHubDesktop\packages\GitHubDesktop-<new>.nupkg` 或重装得到原始文件。检查文件前 3 字节，确认无 BOM（当前 4.0.1 为 `2F 2A 21`，即 `/*!`）。
2. **升级工具默认版本**：修改 `tools/ghd-l10n.cjs` 的 `DEFAULT_VERSION`（或所有命令显式 `--version <new>`）。`gui/build.ps1` 默认 `-PatchFile patches\4.0.1\patch.json`、`gui/Program.cs` 的 `AssemblyVersion`/`AssemblyFileVersion`/`AssemblyInformationalVersion` 也需同步新版本（或传参覆盖）。
3. **探测 bundle**：
   ```powershell
   node tools/ghd-l10n.cjs check --version <new>
   node tools/ghd-l10n.cjs check --version <new> --verbose
   ```
   此时 `patches/<new>/patch.json` 还不存在，`findSourceDir` 会直接读安装目录；如果新版已装且是原始英文，正常。已在别处打补丁则用 `--app-dir <原始副本>`。关注：
   - acorn 是否仍能解析（新语法/包装变化会抛 parse error）；
   - `!` 占位符 warning（字符串/表达式变了）；
   - 未命中词条（某句已删除/改写，需要更新键）；
   - 非 UI 冲突变化（压缩代码常量可能改用途）；
   - `Commit` 等 `only`/`exclude` 偏移失效警告（行号/字符位置几乎必变）。
4. **修词典与偏移**：用 `scan renderer --version <new>` 找新增/变化候选；对失效 `only` 用 `check --version <new> --verbose` 的 `@start` 上下文重新定位并只放行真实 UI 位置。不要直接把旧版本 `patch.json` 改版本号；必须重新扫描生成。
5. **生成新版本补丁**：
   ```powershell
   node tools/ghd-l10n.cjs build --version <new>
   ```
   会写 `patches/<new>/patch.json`。若 Node 写受限用 `--stdout-artifacts` + 脚本写 UTF-8。
6. **复制通用脚本**：把 `patches/4.0.1/{apply.ps1,restore.ps1,install.cmd,uninstall.cmd}` 复制到 `patches/<new>/`，更新 `README.txt` 版本/统计。脚本从同目录 `patch.json` 读 `appVersion`/`language`/哈希，不硬编码版本。检查 `.ps1` 仍是 UTF-8 BOM。
7. **重建并验证 GUI**：
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File gui\build.ps1 -PatchFile patches\<new>\patch.json -OutFile dist\github_desktop汉化工具.exe
   ```
   左上角版本标签和状态数据来自内嵌 `patch.json`；不重建就会仍是旧版。建议同时改 `Program.cs` 程序集属性版本。
8. **沙盒测试后再上真实安装**，参照 §8：
   - 原始副本 → GUI/CLI `--cli-status` 应为 `Original`/`Missing`；
   - install → patched 哈希匹配、backup valid、语法可通过；
   - 再次 install → `changed=false`；
   - restore → 原始文件逐字节/SHA-256 一致，备份保留；
   - unknown 内容/缺文件/缺备份/运行中进程均被拒绝且文件不变；
   - 真实新版本上启动应用，检查日志、窗口和关键界面；
   - 测试 GUI 三按钮、确认弹窗取消/确认（沙盒路径）、高级选项打开文件夹。
9. **发布**：更新 README 中的适用版本、安装/还原入口和相关路径（若脚本位置或使用方式变化）；更新 `patches/<new>/README.txt` 及本文件 §0 的版本、统计与覆盖说明；`dist/` 产物不打进源码提交，作为 GitHub Releases 附件上传（exe 与可选的 `patches/<new>/` 压缩包）。

## 6. 标准流程：新增目标语言（例如 `ja-JP`、`fr-FR`）

### 6.1 最小可行流程

1. 复制 `locales/zh-CN/` 为 `locales/<lang>/`，翻译 `renderer.json`、`main.json` 的值；键保持英文原文不变。更新各文件 `$comment` 说明。语言代码用 BCP 47 风格（如 `ja-JP`）。
2. 校验/生成时显式带 `--lang <lang>`：
   ```powershell
   node tools/ghd-l10n.cjs check --lang <lang> --verbose
   node tools/ghd-l10n.cjs build --lang <lang>
   ```
   替换逻辑、键、原偏移与目标语言无关；同一版英文 bundle 的 `only`/`exclude` 偏移对任何语言通用。备份目录自动变为 `%LOCALAPPDATA%\GitHubDesktop\l10n-backup\<lang>-<version>\`（脚本和 GUI 都读 `patch.language`）。
3. **注意当前 CLI 的输出路径冲突**：`cmdBuild` 默认把任何语言都写到 `patches/<appVersion>/patch.json`。在已有 `zh-CN` 补丁的仓库直接跑 `build --lang <lang>` 会覆盖中文补丁描述！在扩展 CLI 之前的安全做法：
   - 先把生成的 JSON 用 `build --stdout-artifacts` 写到独立目录，如 `patches/<lang>/<version>/patch.json`（UTF-8 无 BOM）；或先备份/恢复原 `patches/<version>/patch.json`，不推荐长期这样。 
   - 把 `apply.ps1`、`restore.ps1`、`install.cmd`、`uninstall.cmd` 复制到该独立目录；脚本读同目录 `patch.json` 的 `language`/`appVersion`，备份路径自动区分语言。 
   - 建议正本清源：扩展 `tools/ghd-l10n.cjs` 的 `cmdBuild`/`findSourceDir` 支持 `--out` 或统一多语言目录约定（例如 `patches/<lang>/<version>/patch.json`），并同步本文件/脚本说明；若改变了用户的安装或还原入口，再更新简版 README。任何路径改动都要兼容现有 `patches/4.0.1/patch.json` 或做迁移。
4. 构建对应语言的 GUI：
   ```powershell
   powershell -NoProfile -ExecutionPolicy Bypass -File gui\build.ps1 -PatchFile patches\<lang>\<version>\patch.json -OutFile dist\github_desktop汉化工具-<lang>.exe
   ```
   exe 内的数据（language/version）来自嵌入的 patch.json。**目前 WinForms 管理界面的文字硬编码为简体中文**（`MainForm.cs`、`ConfirmDialog.cs`、`Program.cs`、`L10nEngine.cs` 的消息，以及 `dist` 默认文件名）；若希望管理工具本身也显示目标语言，需要改这些字符串或引入资源/翻译机制，并单独测试字宽/排版（主窗体为固定像素布局，长外语文案可能溢出）。
5. 其他语言的排版/语法限制：现有占位符只支持固定顺序单形式，省略符只适合不需要英文复数后缀的语言。日语/韩语等语序差异大、法语/俄语等需要按数变格的语言，可能需要：
   - 接受部分译文改写句式以保持 `{0}` 顺序；
   - 扩展模板引擎支持安全重排/复数和表达式一次求值；
   - 对无法静态改写的动态字符串保留英文，并在本文件或该语言的独立发布说明中注明覆盖范围。
   `main.json` 的 `&` 助记符应按目标语言菜单习惯保留一个 ASCII 助记字母（如 `"ファイル(&F)"`）。不要翻译 GitHub、GitHub Desktop 等品牌标识。
6. 验证与统计：每个语言独立跑 `check/build`、沙盒安装/还原、GUI 启动；多语言覆盖表维护在本文件或独立发布说明中，不要把某一语言的统计写成其他语言的事实。

### 6.2 `findSourceDir` 与多语言交互注意

- `findSourceDir` 的自动英文备份回退先读 `patches/<version>/patch.json`（当前单语言布局），并用 `opts.lang || patch.language` 拼备份目录名。如果本机装的是 zh-CN 补丁、却要构建 ja-JP 补丁：`--lang ja-JP` 会去找 `ja-JP-<version>` 备份，通常不存在并抛错；此时应显式 `--app-dir <英文原始副本>`，或先还原/使用另一份未打补丁安装副本。扩展多语言目录后要重新设计这段查找逻辑（按语言/版本找到对应的原始备份或原版 app）。
- GUI 的 `--backup-root`/`--app-dir` 覆盖参数也是构建其他语言/版本时做完全隔离测试的最佳入口。

## 7. GUI 开发、构建与测试接口

### 7.1 构建

```powershell
powershell -NoProfile -ExecutionPolicy Bypass -File gui\build.ps1
# 或指定补丁/输出
powershell -NoProfile -ExecutionPolicy Bypass -File gui\build.ps1 -PatchFile patches\<lang>\<version>\patch.json -OutFile dist\custom-name.exe
```

- `gui/build.ps1` 查找 `%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe`（回退 32 位），`/target:winexe /platform:anycpu /optimize+ /debug- /codepage:65001 /win32icon:app.ico /win32manifest:app.manifest /resource:<PatchFile>,GhdL10n.Patch.json`；中间产物在 `gui/build/ghd-l10n-tool.exe`（已忽略），需要时可清理。
- 编译依赖 .NET Framework 4.x 自带引用：`System.dll`、`System.Core.dll`、`System.Drawing.dll`、`System.Windows.Forms.dll`、`System.Web.Extensions.dll`。无 NuGet/网络依赖。
- 只改 C# 源码/图标/manifest 的字体排版时，务必检查启动后窗口可见尺寸、DPI 和截图；改 `app.manifest` 要保持合法 XML。
- 重新生成图标没有保留脚本：`gui/app.ico` 是二进制资产；如需换图标，用 Pillow/System.Drawing 生成多尺寸 ico 并验证 csc `/win32icon`。
- GUI 不读取运行时 `patch.json`；改了 `patches/*/patch.json` 的版本/哈希/替换，必须重新编译 exe 才会生效（脚本不需要）。

### 7.2 隐藏测试接口（`gui/Program.cs`）

正常双击无参数进 GUI。以下是供 AI/自动化测试的参数，不属于普通用户文档：

```powershell
# 无界面 CLI：状态/安装/还原/删除备份；结果写文件（winexe 的 stdout 不一定附着控制台）
$exe = 'dist\github_desktop汉化工具.exe'
$out = 'test\out.txt'
Start-Process -FilePath $exe -ArgumentList @('--cli-status','--app-dir',$sandboxApp,'--backup-root',$sandboxBackup,'--out',$out) -Wait -PassThru -WindowStyle Hidden
Get-Content $out -Raw -Encoding UTF8
# 也可用 --cli-install / --cli-restore / --cli-delete-backup
```

- `--app-dir <path>` / `--backup-root <path>`：覆盖安装目录与备份根；真实默认是 `%LOCALAPPDATA%\GitHubDesktop\app-<version>` 与 `...\l10n-backup\<lang>-<version>`。**所有破坏性测试都必须同时传这两个沙盒路径。**
- `--cli-status` 输出键值行：`OK`、`version=...`、`state=Original|Patched|Mixed|Unknown|NotInstalled`、`backup=Missing|Valid|Invalid`、`original/patched/unknown/missing` 计数、`appDir=`、`backupRoot=`。操作类命令输出 `OK|FAIL`、`changed=true|false`、中文消息；退出码 0/1。
- `--cli-delete-backup` **不走二次确认，直接删目录**；只能对沙盒使用。GUI 正常按钮会走 `ConfirmDialog`，消息精确为“请在删除备份前还原至英文界面否则删除后无法还原”，取消为白色按钮、删除为红色按钮，默认 `AcceptButton`/`CancelButton` 都是取消。
- `--ui-expanded`：启动即展开高级选项；`--ui-confirm-preview`：启动约 450ms 后弹出删除确认窗用于截图，不点击红色按钮不会删除。仅用于界面验证。
- GUI 状态/错误消息由 `L10nEngine` 返回，主窗口只负责显示 `MessageBox`；不要绕过引擎在 UI 层另写文件操作。

### 7.3 界面维护要点

- 主窗体固定宽 720、ClientHeight 430/展开 578；所有布局坐标在 `MainForm.cs` 的 `BuildHeader/BuildActionButtons/.../ApplyLayout`；改文案长度/字体后必须截图检查溢出（尤其第三按钮长文案）。
- `RoundedButton` 是自绘 Button：`OnPaint` 里先填充 `Parent.BackColor` 再画圆角路径，否则 WinForms 双缓冲会在圆角外露出黑色三角；`OnPaintBackground` 不会自动解决。
- 版本徽标 `PillLabel.Text` 由 `patch.Version` 动态生成；路径显示 `paths.AppDir` / `paths.BackupRoot`；`OpenFolder` 对不存在的目录显示友好提示。
- 状态行颜色：已汉化且备份有效为绿色；备份缺失/异常为橙色；未知/未安装为红色；英文原版为蓝色。
- 自绘控件在 UI Automation 中可能表现为 `ControlType.Pane` 而非 `Button`；自动化点击可用 Win32 `BM_CLICK`（`0xF5`）发给按钮 HWND（按窗口文本查找），模态 MessageBox 用 `PostMessage` 触发/关闭。不要用 CUA 工具以外的来源对用户窗口乱操作；只操作自己启动的测试进程。

## 8. 沙盒验证配方（推荐模板）

在仓库根的 `test/`（已忽略）或 `%TEMP%` 下创建：

```powershell
$root   = (Get-Location).Path
$exe    = Join-Path $root 'dist\github_desktop汉化工具.exe'
$sand   = Join-Path $root 'test\gui-sandbox'
$app    = Join-Path $sand 'app-4.0.1'
$res    = Join-Path $app 'resources\app'
New-Item -ItemType Directory -Path $res -Force | Out-Null
# 源=未修改的英文副本：本机已有备份时取备份里的两个文件，或从官方包/另一份原始安装复制
$orig   = Join-Path $env:LOCALAPPDATA 'GitHubDesktop\l10n-backup\zh-CN-4.0.1\resources\app'
Copy-Item (Join-Path $orig 'renderer.js') (Join-Path $res 'renderer.js')
Copy-Item (Join-Path $orig 'main.js')     (Join-Path $res 'main.js')
$backup = Join-Path $sand 'l10n-backup\zh-CN-4.0.1'
$out    = Join-Path $sand 'cli-out.txt'
```

用 GUI CLI 或脚本 `-AppDir $app` 测试；脚本的备份根仍由 `$env:LOCALAPPDATA` 决定，若要隔离脚本，在调用子进程前临时把当前进程环境变量 `$env:LOCALAPPDATA` 指向沙盒（子 PowerShell 会继承），测试后在同一进程内恢复；不要改用户真实环境变量。用 GUI CLI 的 `--backup-root $backup` 最直接。 

每次改动后至少验证：

1. 初始 `Original/Missing`；安装 → 两个文件哈希等于 `patch.json` 的 `patchedSha256`、backup Valid（备份内容哈希等于 original）、`changed=true`。
2. 再次安装 → `changed=false`，不重写；还原 → original 哈希与原始副本一致、备份保留；再次安装正常。
3. 安装后删除备份 → 状态 `Patched/Missing`（或 Original/Valid 若先还原）；还原返回失败且文件仍 patched；不要用真实备份做这条。
4. 篡改一个字节的副本 → install/restore 均拒绝且不改文件；缺目标文件、备份哈希错误同理。
5. 进程检测：有 `GitHubDesktop` 运行时 GUI CLI 操作拒绝（`--cli-delete-backup` 不受此检测，别针对真实备份）。
6. PowerShell 脚本路径：副本 `apply.ps1`/`restore.ps1` 结果与 GUI 引擎一致；脚本的还原后逐字节/哈希比对。
7. GUI 冒烟：启动等待窗口（首次 JIT/加载可能 >2s，轮询 `MainWindowHandle` 而不是固定 sleep）；截图用 `PrintWindow` 或等效方式；点击安装/还原/删除确认取消与确认（沙盒路径）、高级选项展开收起、打开文件夹（目录存在/缺失两种情况）。测试结束关闭自己启动的进程和打开的 Explorer 窗口；清理 `test/`/`gui/build/` 等临时物。
8. 真实安装仅在沙盒全绿后进行，并确认应用已完全退出（进程名 `GitHubDesktop`）；真实备份在验证中不得被删。最终如实报告哪些在沙盒/真实完成、哪些未验证。

## 9. 已知局限与技术债（接手时优先知道）

| 局限/债务 | 影响 | 可行改进 |
|---|---|---|
| 固定英文 bundle 位置 + Windows 专用脚本/WinForms | 不支持其他 OS/ packaging 变化 | 按版本适配，必要时抽取 asar/新增平台后端 |
| 占位符仅支持升序单次、不可重排/重复 | 部分语言语法无法自然表达 | 增强模板/AST 改写：安全重排需先求值一次到临时变量；复数/选择规则需语言相关逻辑；不要通过重复表达式绕过 |
| 只识别静态字面量/模板/拼接和 `TEXT_PROPS` | 运行时库文案（date-fns 的 `5 minutes ago`）、深层拼接未覆盖 | 增加运行时 locale 替换或扩展 AST 识别/组件级策略；更新本文件/发布说明中的覆盖范围 |
| `patches/<version>/patch.json` 单语言路径 | 同版本多语言会互相覆盖 | 扩展 `cmdBuild`/`findSourceDir`/脚本打包到 `patches/<lang>/<version>/` 或增加 `--out`；保持向后兼容 |
| `findSourceDir` 自动回退只按当前单语言 patch/备份 | 已装 zh-CN 时构建他语种可能找不到备份 | 显式 `--app-dir` 原始副本；或多语言布局下按语言解析备份 |
| 脚本 `apply.ps1/restore.ps1` 无 `--backup-root` 覆盖 | 脚本测试可能写到真实备份根 | 增加 `-BackupRoot` 参数或在测试中隔离 `LOCALAPPDATA` 环境；GUI 已有 `--backup-root` |
| 删除备份后无自动还原 | 用户误删只能重装官方应用 | 已用红色确认与状态提示；可选将来实现基于 `patch.json` 的反向还原兜底，但用户明确要求“删除后无法还原”，改行为前先确认需求与文档 |
| 脚本无删除备份命令 | 仅 GUI 提供删除 | 如需脚本化可加 `remove-backup.ps1`，同样要强确认/警告 |
| GUI 界面文字硬编码中文、版本属性硬编码 4.0.1 | 其他语言/版本需改代码、重建 exe | 资源化 UI 字符串；`AssemblyVersion` 与标题版本从构建参数/资源生成 |
| 无自动化测试套件/CI | 回归靠手动/脚本 | 可把 §8 流程写成 PowerShell/Pester 或 Node 测试；至少对 scanner/占位符/哈希/引擎做纯函数测试 |
| PowerShell 脚本 BOM、Node JSON 无 BOM、bundle 无 BOM 假设 | 编辑/新版本可能踩编码坑 | 构建前加 BOM/解析守卫并在本文件记录；必要时统一读写函数 |
| `generatedAt` 每次 build 变化 | commit diff 噪声、提交产物不可复现 | 可支持 `SOURCE_DATE_EPOCH`/固定时间或在生成后规范化 |
| 无代码签名、SmartScreen 提示 | 分发体验受影响 | 有证书时签名；文档已提示来源核验 |
| 覆盖仍不完整（363/1373 候选左右，低频文案未译） | 部分界面仍英文 | 按 §4 增量补词条，每次更新统计与验证 |

## 10. Definition of Done（AI 完成任务前自查）

- [ ] 明确任务类型并只改必要范围；没有修改真实安装/真实备份做实验。
- [ ] 若改词典：`check` 无 warning、冲突上下文已审阅、统计一致；无用的键清理或用 Node/Python 保持 UTF-8 无 BOM。
- [ ] 若改补丁：`build` 成功，`patch.json` 更新且哈希/替换数合理，修补后的 bundle 语法通过。
- [ ] 若 patch 数据/版本变化：GUI 已重新编译，版本标签/嵌入数据与 `patch.json` 一致；脚本副本、`patches/<version>/README.txt`、本文件 §0 的统计与 README 的版本/使用说明已同步。
- [ ] 沙盒测试通过（安装/幂等/还原/删备份后拒绝/未知文件拒绝等适用项）；GUI 交互改动有截图或自动化验证。
- [ ] 没有把 `dist/`、`gui/build/`、`catalog/`、`test/`、`research/` 等生成物提交；没有新增个人路径/用户名/仓库名/头像/token；截图安全。
- [ ] 文档（README、本文件若架构/命令/统计变了、`patches/<version>/README.txt`）同步更新。
- [ ] 最终回复说明：改了什么、验证了什么/结果、哪些没做/风险、后续建议；不要只给“已完成”而省略测试证据和限制。

## 11. 常用命令速查

```powershell
# 健康检查（默认 4.0.1 / zh-CN）
node tools/ghd-l10n.cjs check
node tools/ghd-l10n.cjs check --verbose
node tools/ghd-l10n.cjs verify

# 生成候选（输出到被忽略目录）
New-Item -ItemType Directory -Path .\catalog -Force | Out-Null
$scanText = (& node tools/ghd-l10n.cjs scan renderer) -join "`n"
[IO.File]::WriteAllText((Join-Path $PWD 'catalog\candidates.json'), $scanText + "`n", (New-Object System.Text.UTF8Encoding($false)))
node tools/ghd-l10n.cjs scan renderer --format keys

# 构建补丁
node tools/ghd-l10n.cjs build
node tools/ghd-l10n.cjs build --version 4.0.2 --lang ja-JP
node tools/ghd-l10n.cjs build --stdout-artifacts

# 构建 GUI
powershell -NoProfile -ExecutionPolicy Bypass -File gui\build.ps1
powershell -NoProfile -ExecutionPolicy Bypass -File gui\build.ps1 -PatchFile patches\4.0.2\patch.json -OutFile dist\github_desktop汉化工具.exe

# 脚本版（真实/副本；副本测试建议隔离 LOCALAPPDATA 或优先 GUI --backup-root）
powershell -NoProfile -ExecutionPolicy Bypass -File patches\4.0.1\apply.ps1 -AppDir test\app-4.0.1
powershell -NoProfile -ExecutionPolicy Bypass -File patches\4.0.1\restore.ps1 -AppDir test\app-4.0.1
```

面向用户的简明安装与还原说明见 [README.md](README.md)；本文件继续作为 AI/维护者的详细依据。
