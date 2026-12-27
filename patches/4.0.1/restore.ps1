# GitHub Desktop 简体中文补丁 - 还原脚本（Windows PowerShell 5.1+）
# 用法: powershell -NoProfile -ExecutionPolicy Bypass -File restore.ps1 [-AppDir "C:\...\app-4.0.1"] [-Force]
# 从 %LOCALAPPDATA%\GitHubDesktop\l10n-backup\<语言>-<版本>\ 还原原始英文文件，并校验 SHA-256。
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
  Fail "找不到 GitHub Desktop app-$Version（可能已升级到新版本并被更新程序清理）。本补丁只针对 app-$Version。"
}

function Assert-NotRunning {
  $procs = @(Get-Process -ErrorAction SilentlyContinue | Where-Object { $_.ProcessName -ieq 'GitHubDesktop' })
  if ($procs.Count -gt 0 -and -not $Force) {
    $ids = ($procs | ForEach-Object { $_.Id }) -join ', '
    Fail "检测到 GitHub Desktop 正在运行（进程 ID: $ids）。请完全退出 GitHub Desktop 后重新运行；如确认可强制覆盖请加 -Force。"
  }
}

try {
  if (-not (Test-Path -LiteralPath $PatchPath)) { Fail "找不到补丁描述文件 patch.json（应与本脚本位于同一目录）。" }
  $patch = [System.IO.File]::ReadAllText($PatchPath, [System.Text.Encoding]::UTF8) | ConvertFrom-Json
  $version = [string]$patch.appVersion
  $lang = [string]$patch.language
  $resolvedAppDir = Resolve-InstallDir $AppDir $version
  Assert-NotRunning

  $backupRoot = Join-Path $env:LOCALAPPDATA "GitHubDesktop\l10n-backup\$lang-$version"
  $restorePlans = New-Object System.Collections.Generic.List[object]
  $alreadyOriginal = 0

  Write-Host "GitHub Desktop 简体中文补丁 $version - 还原英文原版"
  Write-Host "安装目录: $resolvedAppDir"
  Write-Host "备份目录: $backupRoot"
  Write-Host ''

  foreach ($prop in @($patch.files.PSObject.Properties)) {
    $name = $prop.Name
    $spec = $prop.Value
    $target = Join-Path $resolvedAppDir (([string]$spec.path) -replace '/', '\')
    if (-not (Test-Path -LiteralPath $target)) { Fail "缺少目标文件：$target" }

    $currentHash = Get-Sha256Hex ([System.IO.File]::ReadAllText($target, $Utf8NoBom))
    if ($currentHash -eq [string]$spec.originalSha256) {
      Write-Host "  $name 已经是英文原版，跳过。"
      $alreadyOriginal++
      continue
    }
    if ($currentHash -ne [string]$spec.patchedSha256) {
      Fail "$name 当前内容的 SHA-256 既不匹配原始文件，也不匹配本补丁生成的文件（可能已被其他程序修改或升级）。为避免覆盖未知内容，未执行还原。`n  原始哈希: $($spec.originalSha256)`n  补丁后哈希: $($spec.patchedSha256)`n  当前哈希: $currentHash"
    }

    $backup = Join-Path $backupRoot (([string]$spec.path) -replace '/', '\')
    if (-not (Test-Path -LiteralPath $backup)) {
      Fail "找不到 $name 的英文备份文件：$backup`n无法自动还原。请尝试在 GitHub Desktop 中重新安装/修复 $version，或从官方安装包重新解压该文件。"
    }
    $backupText = [System.IO.File]::ReadAllText($backup, $Utf8NoBom)
    if ((Get-Sha256Hex $backupText) -ne [string]$spec.originalSha256) {
      Fail "备份文件 $backup 的 SHA-256 校验失败，无法安全还原。"
    }
    $restorePlans.Add([pscustomobject]@{ Name = $name; Target = $target; BackupText = $backupText })
  }

  if ($restorePlans.Count -eq 0) {
    Write-Host ''
    Write-Host '[完成] 所有文件已经是英文原版，无需还原。' -ForegroundColor Green
    exit 0
  }

  foreach ($plan in $restorePlans) {
    $temp = $plan.Target + '.l10n.tmp'
    [System.IO.File]::WriteAllText($temp, $plan.BackupText, $Utf8NoBom)
    Move-Item -LiteralPath $temp -Destination $plan.Target -Force
    $readBack = [System.IO.File]::ReadAllText($plan.Target, $Utf8NoBom)
    $expected = [string]$patch.files.PSObject.Properties[$plan.Name].Value.originalSha256
    if ((Get-Sha256Hex $readBack) -ne $expected) { Fail "还原后校验失败：$($plan.Target)。请重新安装 GitHub Desktop。" }
    Write-Host "  [已还原] $($plan.Name)"
  }

  Write-Host ''
  Write-Host '[完成] 已还原为英文原版。请重新启动 GitHub Desktop。备份文件仍保留在备份目录中。' -ForegroundColor Green
  exit 0
} catch {
  Fail $_.Exception.Message
}
