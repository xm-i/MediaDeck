<#
.SYNOPSIS
インストーラー（Setup.exe）を実際に動かし、インストール・上書き・アンインストールと、ライブラリーが残ることを確かめる。

.DESCRIPTION
.github/workflows/installer.yml から呼び出す。winget が実行するのと同じ --silent を使う。
アプリのインストールと削除、%AppData%\MediaDeck への書き込みをするため、GitHub Actions の外では動かない。
#>
param(
  [Parameter(Mandatory)] [string]$Setup,
  [Parameter(Mandatory)] [string]$Version
)
$ErrorActionPreference = 'Stop'
if (-not $env:GITHUB_ACTIONS) {
  throw 'This script installs and removes MediaDeck. Run it only on GitHub Actions.'
}

$installRoot = Join-Path $env:LOCALAPPDATA 'MediaDeck'
$defaultData = Join-Path $env:APPDATA 'MediaDeck'
$uninstallKey = 'HKCU:\Software\Microsoft\Windows\CurrentVersion\Uninstall\MediaDeck'
$startMenuShortcut = Join-Path ([Environment]::GetFolderPath('StartMenu')) 'Programs\MediaDeck.lnk'
$desktopShortcut = Join-Path ([Environment]::GetFolderPath('Desktop')) 'MediaDeck.lnk'

function Assert-That([bool]$Condition, [string]$Message) {
  if (-not $Condition) { throw "NG: $Message" }
  Write-Host "OK: $Message"
}

function Invoke-Program([string]$Path, [string[]]$Arguments) {
  $process = Start-Process -FilePath $Path -ArgumentList $Arguments -PassThru
  # ハンドルを先に取っておかないと、終了後に終了コードを読めない
  $null = $process.Handle
  if (-not $process.WaitForExit(300000)) {
    $process.Kill()
    throw "Timed out: $Path $Arguments"
  }
  Assert-That ($process.ExitCode -eq 0) "$(Split-Path $Path -Leaf) $Arguments が終了コード 0 で終わる（実際: $($process.ExitCode)）"
}

function Wait-Until([scriptblock]$Condition, [int]$Seconds) {
  $deadline = (Get-Date).AddSeconds($Seconds)
  while (-not (& $Condition)) {
    if ((Get-Date) -gt $deadline) { return $false }
    Start-Sleep -Milliseconds 500
  }
  return $true
}

Write-Host '## 新規インストール'
Invoke-Program $Setup '--silent'
$entry = Get-ItemProperty $uninstallKey
Assert-That ($entry.DisplayName -eq 'MediaDeck') "表示名が MediaDeck（実際: $($entry.DisplayName)）"
Assert-That ($entry.Publisher -eq 'xmi') "発行者が xmi（実際: $($entry.Publisher)）"
Assert-That ($entry.DisplayVersion -eq $Version) "バージョンが $Version（実際: $($entry.DisplayVersion)）"
Assert-That (Test-Path $startMenuShortcut) 'スタートメニューにショートカットがある'
Assert-That (-not (Test-Path $desktopShortcut)) 'デスクトップにショートカットを作らない'
Assert-That (-not (Test-Path (Join-Path $installRoot '.portable'))) 'ポータブル版の目印がない'
Assert-That (-not (Get-Process MediaDeck -ErrorAction SilentlyContinue)) 'インストールしただけではアプリが起動しない'

Write-Host '## 相対パスの保存先'
$database = Join-Path $defaultData 'data\pix.db'
Start-Process -FilePath (Join-Path $installRoot 'MediaDeck.exe') -ArgumentList '--base', 'data'
Assert-That (Wait-Until { Test-Path $database } 120) '--base data のデータベースが %AppData%\MediaDeck\data にできる'
Assert-That (-not (Test-Path (Join-Path $installRoot 'data'))) 'インストール先の直下にデータを置かない'
Assert-That (-not (Test-Path (Join-Path $installRoot 'current\data'))) 'アプリのフォルダーにデータを置かない'

Write-Host '## アプリを起動したままの上書き（winget upgrade と同じ）'
Assert-That ([bool](Get-Process MediaDeck -ErrorAction SilentlyContinue)) 'アプリが起動している'
Invoke-Program $Setup '--silent'
Assert-That (Test-Path $database) '上書きしてもデータベースが残る'
Assert-That (Test-Path (Join-Path $installRoot 'current\MediaDeck.exe')) 'アプリが入っている'

Write-Host '## アンインストール'
Invoke-Program (Join-Path $installRoot 'Update.exe') '--uninstall', '--silent'
Assert-That (-not (Test-Path $uninstallKey)) 'アンインストール情報が消える'
Assert-That (-not (Test-Path $startMenuShortcut)) 'スタートメニューのショートカットが消える'
Assert-That (-not (Test-Path (Join-Path $installRoot 'current'))) 'アプリのフォルダーが消える'
Assert-That (Test-Path $database) 'アンインストールしてもデータベースが残る'
