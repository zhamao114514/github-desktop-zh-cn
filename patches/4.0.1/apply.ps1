# GitHub Desktop 简体中文补丁 - 安装脚本（Windows PowerShell 5.1+）
# 用法: powershell -NoProfile -ExecutionPolicy Bypass -File apply.ps1 [-AppDir "C:\...\app-4.0.1"] [-Force]
# 脚本只改写 resources\app\renderer.js 和 resources\app\main.js，并在修改前校验 SHA-256 与备份原始文件。
[CmdletBinding()]
param(
  [string]$AppDir,
  [switch]$Force
)

$ErrorActionPreference = 'Stop'
$Utf8NoBom = New-Object System.Text.UTF8Encoding($false)
$ScriptDir = Split-Path -Parent $MyInvocation.MyCommand.Definition
$PatchPath = Join-Path $ScriptDir 'patch.json'

function Fail([string]$Message) {
  Write-Host ''
  Write-Host "[错误] $Message" -ForegroundColor Red
  exit 1
}

function Get-Sha256Hex([string]$Text) {
  $sha = [System.Security.Cryptography.SHA256]::Create()
  try {
    $bytes = [System.Text.Encoding]::UTF8.GetBytes($Text)
    $hash = $sha.ComputeHash($bytes)
    return ([System.BitConverter]::ToString($hash) -replace '-', '').ToLowerInvariant()
  } finally {
    $sha.Dispose()
  }
}

function Resolve-InstallDir([string]$Requested, [string]$Version) {
  if ($Requested) {
    $candidate = $Requested.TrimEnd('\')
    if (-not (Test-Path -LiteralPath (Join-Path $candidate 'resources\app\renderer.js'))) {
      Fail "指定的 -AppDir 不是有效的 GitHub Desktop app-$Version 目录：$Requested"
    }
    return (Resolve-Path -LiteralPath $candidate).Path
  }
  $candidates = New-Object System.Collections.Generic.List[string]
  if ($env:LOCALAPPDATA) { $candidates.Add((Join-Path $env:LOCALAPPDATA "GitHubDesktop\app-$Version")) }
  if ($env:ProgramFiles) { $candidates.Add((Join-Path $env:ProgramFiles "GitHub Desktop\app-$Version")) }
  if (${env:ProgramFiles(x86)}) { $candidates.Add((Join-Path ${env:ProgramFiles(x86)} "GitHub Desktop\app-$Version")) }
  foreach ($c in $candidates) {
    if (Test-Path -LiteralPath (Join-Path $c 'resources\app\renderer.js')) {
      return (Resolve-Path -LiteralPath $c).Path
    }
  }
  Fail "找不到 GitHub Desktop app-$Version。请确认已安装该版本，或用 -AppDir 指定安装目录（例如 C:\Users\你\AppData\Local\GitHubDesktop\app-$Version）。"
}

function Assert-NotRunning {
  $procs = @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -ieq 'GitHubDesktop' })
  if ($procs.Count -gt 0 -and -not $Force) {
    $ids = ($procs | ForEach-Object { $_.Id }) -join ', '
    Fail "检测到 GitHub Desktop 正在运行（进程 ID: $ids）。请完全退出 GitHub Desktop（包括系统托盘中的图标）后重新运行；如确认可强制覆盖请加 -Force。"
  }
}

function Apply-Replacements([string]$Text, $Replacements) {
  $sb = New-Object System.Text.StringBuilder
  $cursor = 0
  foreach ($r in @($Replacements)) {
    $start = [int]$r.start
    $end = [int]$r.end
    if ($start -lt $cursor -or $end -lt $start -or $end -gt $Text.Length) {
      throw "补丁数据中的替换范围无效：$start..$end"
    }
    $actual = $Text.Substring($start, $end - $start)
    if (-not [string]::Equals($actual, [string]$r.from, [System.StringComparison]::Ordinal)) {
      throw "原始文本与补丁不匹配（偏移 $start）：此文件可能不是补丁针对的构建。"
    }
    [void]$sb.Append($Text.Substring($cursor, $start - $cursor))
    [void]$sb.Append([string]$r.to)
    $cursor = $end
  }
  [void]$sb.Append($Text.Substring($cursor))
  return $sb.ToString()
}

try {
  if (-not (Test-Path -LiteralPath $PatchPath)) { Fail "找不到补丁描述文件 patch.json（应与本脚本位于同一目录）。" }
  $patch = [System.IO.File]::ReadAllText($PatchPath, [System.Text.Encoding]::UTF8) | ConvertFrom-Json
  $version = [string]$patch.appVersion
  $lang = [string]$patch.language
  $resolvedAppDir = Resolve-InstallDir $AppDir $version
  Assert-NotRunning

  $backupRoot = Join-Path $env:LOCALAPPDATA "GitHubDesktop\l10n-backup\$lang-$version"
  $plans = New-Object System.Collections.Generic.List[object]
  $fileProps = @($patch.files.PSObject.Properties)

  Write-Host "GitHub Desktop 简体中文补丁 $version"
  Write-Host "安装目录: $resolvedAppDir"
  Write-Host "备份目录: $backupRoot"
  Write-Host ''

  foreach ($prop in $fileProps) {
    $name = $prop.Name
    $spec = $prop.Value
    $target = Join-Path $resolvedAppDir (([string]$spec.path) -replace '/', '\')
    if (-not (Test-Path -LiteralPath $target)) { Fail "缺少目标文件：$target" }

    $current = [System.IO.File]::ReadAllText($target, $Utf8NoBom)
    $currentHash = Get-Sha256Hex $current

    if ($currentHash -eq [string]$spec.patchedSha256) {
      Write-Host "  $name 已经是汉化状态，跳过。"
      continue
    }
    if ($currentHash -ne [string]$spec.originalSha256) {
      Fail "$name 的 SHA-256 与目标版本 $version 不一致（可能安装了其他构建、已修改或已被其他汉化补丁改动）。为避免损坏应用，未写入任何文件。`n  期望原始哈希: $($spec.originalSha256)`n  实际文件哈希: $currentHash"
    }

    # 备份英文原文件（只在首次备份时写入，之后每次校验备份完整性）。
    $backup = Join-Path $backupRoot (([string]$spec.path) -replace '/', '\')
    $backupDir = Split-Path -Parent $backup
    if (-not (Test-Path -LiteralPath $backupDir)) { New-Item -ItemType Directory -Path $backupDir -Force | Out-Null }
    if (Test-Path -LiteralPath $backup) {
      $backupHash = Get-Sha256Hex ([System.IO.File]::ReadAllText($backup, $Utf8NoBom))
      if ($backupHash -ne [string]$spec.originalSha256) {
        Fail "已有备份 $backup 的哈希不正确，无法确认可安全还原。请先处理该备份文件。"
      }
    } else {
      Copy-Item -LiteralPath $target -Destination $backup -Force
      $backupHash = Get-Sha256Hex ([System.IO.File]::ReadAllText($backup, $Utf8NoBom))
      if ($backupHash -ne [string]$spec.originalSha256) { Fail "备份 $name 校验失败，未修改应用文件。" }
    }

    $newText = Apply-Replacements $current @($spec.replacements)
    $newHash = Get-Sha256Hex $newText
    if ($newHash -ne [string]$spec.patchedSha256) {
      Fail "$name 生成结果的 SHA-256 与清单不一致，可能补丁数据与本构建不匹配。未修改应用文件。"
    }
    $plans.Add([pscustomobject]@{
      Name = $name
      Target = $target
      NewText = $newText
      NewHash = $newHash
      Count = @($spec.replacements).Count
    })
  }

  if ($plans.Count -eq 0) {
    Write-Host ''
    Write-Host '[完成] 所有文件均已汉化，无需重复操作。如需还原英文，请运行 restore.ps1。' -ForegroundColor Green
    exit 0
  }

  foreach ($plan in $plans) {
    $temp = $plan.Target + '.l10n.tmp'
    [System.IO.File]::WriteAllText($temp, $plan.NewText, $Utf8NoBom)
    Move-Item -LiteralPath $temp -Destination $plan.Target -Force
    $readBack = [System.IO.File]::ReadAllText($plan.Target, $Utf8NoBom)
    if ((Get-Sha256Hex $readBack) -ne $plan.NewHash) { Fail "写入后校验失败：$($plan.Target)。请运行 restore.ps1 还原，或重新安装 GitHub Desktop。" }
    Write-Host "  [已写入] $($plan.Name)（$($plan.Count) 处界面文案）"
  }

  Write-Host ''
  Write-Host '[完成] GitHub Desktop 汉化补丁已安装。请重新启动 GitHub Desktop。' -ForegroundColor Green
  Write-Host '如需还原英文原版，请运行 restore.ps1（或双击 uninstall.cmd）。'
  exit 0
} catch {
  Fail $_.Exception.Message
}
