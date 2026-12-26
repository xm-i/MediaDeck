<#
.SYNOPSIS
発行したアプリを Velopack で梱包し、ポータブル版の zip・インストーラー（Setup.exe）・更新パッケージを作る。

.DESCRIPTION
.github/workflows/release.yml（リリース）と .github/workflows/installer.yml（インストーラーの確認）から呼び出す。
配布するものと確認するものの設定がずれないように、vpk pack の設定はここだけに書く。

- packId は、インストール先（%LocalAppData%\MediaDeck）とアンインストール情報の名前になる。変えると既存の利用者に更新が届かなくなる。
- packAuthors は「インストールされているアプリ」に表示される発行者。winget の登録情報（tools/build-winget-manifests.py）と揃える。
#>
param(
  [Parameter(Mandatory)] [string]$Version,
  [Parameter(Mandatory)] [string]$Runtime,
  [Parameter(Mandatory)] [string]$PackDir,
  [Parameter(Mandatory)] [string]$Output,
  [string]$ReleaseNotes
)
$ErrorActionPreference = 'Stop'

$root = Split-Path (Split-Path $PSScriptRoot)
$options = @(
  '--skip-updates', '--yes',
  '--packId', 'MediaDeck',
  '--packTitle', 'MediaDeck',
  '--packAuthors', 'xmi',
  '--packVersion', $Version,
  '--packDir', $PackDir,
  '--mainExe', 'MediaDeck.exe',
  '--icon', (Join-Path $root 'MediaDeck/Assets/icon.ico'),
  '--shortcuts', 'StartMenuRoot',
  '--channel', $Runtime,
  '--runtime', $Runtime,
  '--outputDir', $Output
)
if ($ReleaseNotes) {
  $options += '--releaseNotes', $ReleaseNotes
}

vpk pack @options
if ($LASTEXITCODE -ne 0) {
  throw "vpk pack failed with exit code $LASTEXITCODE"
}
