# 构建 github_desktop汉化工具.exe（仅开发者使用，需要 Windows 自带的 .NET Framework 4.x 编译器）
# 用法: powershell -NoProfile -ExecutionPolicy Bypass -File gui\build.ps1
[CmdletBinding()]
param(
  [string]$PatchFile = '',
  [string]$OutFile = ''
)

$ErrorActionPreference = 'Stop'
$guiDir = Split-Path -Parent $MyInvocation.MyCommand.Definition
$root = Split-Path -Parent $guiDir
if (-not $PatchFile) { $PatchFile = Join-Path $root 'patches\4.0.1\patch.json' }
if (-not $OutFile) { $OutFile = Join-Path $root 'dist\github_desktop汉化工具.exe' }

if (-not (Test-Path -LiteralPath $PatchFile)) { throw "找不到补丁数据: $PatchFile" }
$patch = [System.IO.File]::ReadAllText($PatchFile, [System.Text.Encoding]::UTF8) | ConvertFrom-Json
$version = [string]$patch.appVersion

$compilerCandidates = @(
  (Join-Path $env:WINDIR 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'),
  (Join-Path $env:WINDIR 'Microsoft.NET\Framework\v4.0.30319\csc.exe')
)
$csc = $compilerCandidates | Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
if (-not $csc) { throw '找不到 .NET Framework 4.x 的 csc.exe，无法编译。' }

$buildDir = Join-Path $guiDir 'build'
New-Item -ItemType Directory -Path $buildDir -Force | Out-Null
$outDir = Split-Path -Parent $OutFile
if (-not (Test-Path -LiteralPath $outDir)) { New-Item -ItemType Directory -Path $outDir -Force | Out-Null }
$tmpOut = Join-Path $buildDir 'ghd-l10n-tool.exe'

$sources = @(
  (Join-Path $guiDir 'Program.cs'),
  (Join-Path $guiDir 'L10nEngine.cs'),
  (Join-Path $guiDir 'UiControls.cs'),
  (Join-Path $guiDir 'ConfirmDialog.cs'),
  (Join-Path $guiDir 'MainForm.cs')
)
foreach ($s in $sources) { if (-not (Test-Path -LiteralPath $s)) { throw "缺少源文件: $s" } }

$cscArgs = @(
  '/nologo',
  '/target:winexe',
  '/platform:anycpu',
  '/optimize+',
  '/debug-',
  '/codepage:65001',
  '/r:System.dll',
  '/r:System.Core.dll',
  '/r:System.Drawing.dll',
  '/r:System.Windows.Forms.dll',
  '/r:System.Web.Extensions.dll',
  ('/win32icon:"' + (Join-Path $guiDir 'app.ico') + '"'),
  ('/win32manifest:"' + (Join-Path $guiDir 'app.manifest') + '"'),
  ('/resource:"' + $PatchFile + '",GhdL10n.Patch.json'),
  ('/out:"' + $tmpOut + '"')
) + $sources

& $csc @cscArgs
if ($LASTEXITCODE -ne 0) { throw "csc 编译失败，退出码 $LASTEXITCODE" }
if (-not (Test-Path -LiteralPath $tmpOut)) { throw '编译未生成 exe。' }

Copy-Item -LiteralPath $tmpOut -Destination $OutFile -Force
Get-Item -LiteralPath $OutFile | Select-Object FullName, Length, LastWriteTime
