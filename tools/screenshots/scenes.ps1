<#
.SYNOPSIS
撮る画面の名前から、take.ps1 で実行する手順を決める。名前が間違っていれば、使える名前の一覧を出して失敗する。

.DESCRIPTION
名前は、take.ps1 に書いてある手順（Step と $tabs などの表）と、その中で撮る画像から集める。撮影手順を足せば、その名前をそのまま指定できる。
手順の名前を指定するとその手順の画像をすべて、画像の名前を指定するとその画像だけを残す。「main-calendar-*」のように、まとめて指定することもできる。
アプリがなくても動くため、ビルドの前に名前を確かめるのにも使う。

.OUTPUTS
実行する手順の名前をキー、残す画像の名前を値にした表。ほかの画面の準備のために実行するだけの手順は、値が空になる。何も指定しなければ何も返さない（すべて撮る）。
#>
using namespace System.Management.Automation.Language
param([string[]]$Scenes)
$ErrorActionPreference = 'Stop'

# 前の画面の続きから撮る手順 → 先に済ませておく手順
$after = @{
  # 詳細の下の一覧は、選んだファイルの近くしか見えない
  'main-detail-image' = 'main-detail-pdf'
  'main-detail-transparent' = 'main-detail-image'
  'main-detail-strip-wheel' = 'main-detail-image'
  'main-detail-page-info' = 'main-detail-image'
  # 「詳細」で開いたファイルは、履歴の先頭と、カレンダーの「閲覧日時」に出る
  'main-history' = 'main-detail-image'
  'main-narrow-calendar' = 'main-detail-image'
  'main-calendar-list' = 'main-calendar-month'
  'main-tooltip' = 'main-display-items', 'main-detail-image'
  'main-grid-again' = 'main-grid'
}
# 自分でタブを選ぶ手順と、起動し直してから撮る手順。ここにない手順は、グリッドのタブでファイルを選んだ画面（main-grid-again）から始める
$standalone = @(
  'main-grid', 'main-group', 'main-list', 'main-list-group', 'main-detail-*', 'main-tags', 'main-albums', 'main-panes-hidden', 'main-calendar-*', 'main-activity-bar', 'main-left-pane-*', 'main-display-items'
  'main-context-menu-programs', 'main-filters', 'main-history-more', 'custom-property-manager-empty', 'main-thumbnail-folder-*', 'main-cloud-only'
)

$Scenes = @($Scenes -split '[,\s]+' | Where-Object { $_ })
if (-not $Scenes) { return }

# 手順の名前 → その手順で撮る画像の名前。関数の中の共通の処理は、画面ごとの手順ではないため除く
$steps = [ordered]@{}
$script = [Parser]::ParseFile((Join-Path $PSScriptRoot 'take.ps1'), [ref]$null, [ref]$null)
$parts = $script.EndBlock.Statements | Where-Object { $_ -isnot [FunctionDefinitionAst] }
# 表（[ordered]@{ … }）の 1 行は、行の名前と同じ名前の画像を 1 枚撮る
foreach ($table in $parts.FindAll({ $args[0] -is [ConvertExpressionAst] -and $args[0].Type.TypeName.Name -eq 'ordered' }, $true)) {
  foreach ($row in $table.Child.KeyValuePairs) { $steps[$row.Item1.Value] = @($row.Item1.Value) }
}
$starting = @()
$end = 0
foreach ($command in $parts.FindAll({ $args[0] -is [CommandAst] -and $args[0].GetCommandName() -in 'Step', 'Save-Picture', 'Save-ToolTip' }, $true)) {
  $name = $command.CommandElements[1]
  # 名前が変数だけのものは、上の表の手順
  if ($name -is [VariableExpressionAst]) { continue }
  # 名前の一部になっている変数は、ページの番号
  $name = $name.Value -replace '\$\w+', '[0-9]*'
  if ($command.GetCommandName() -eq 'Step') {
    $step = $name
    $steps[$step] = $starting
    $starting = @()
    $end = $command.Extent.EndOffset
  } elseif ($command.Extent.StartOffset -lt $end) {
    $steps[$step] += $name
  } else {
    # Step の外で撮るのは起動中の画面。起動したあとの最初の手順に含める
    $starting += $name
  }
}

$plan = @{}
$unknown = @()
foreach ($scene in $Scenes) {
  $found = $false
  foreach ($step in $steps.Keys) {
    $pictures = @(
      foreach ($picture in $steps[$step]) {
        if ($step -like $scene -or $picture -like $scene) { $picture } elseif ($scene -like $picture) { $scene }
      }
    )
    if ($pictures) { $found = $true }
    if ($pictures -or $step -like $scene) {
      if (-not $plan.Contains($step)) { $plan[$step] = @() }
      $plan[$step] += $pictures
    }
  }
  if (-not $found) { $unknown += $scene }
}
if ($unknown) {
  Write-Host '指定できる名前（かっこの中は、手順と名前の違う画像）:'
  foreach ($step in $steps.Keys) {
    $others = $steps[$step] | Where-Object { $_ -ne $step }
    if ($steps[$step]) { Write-Host "- $step$(if ($others) { "（$($others -join ', ')）" })" }
  }
  throw "撮る画面の名前が間違っています: $($unknown -join ', ')"
}

# 先に済ませておく手順を、さらにその前の手順まで足す。そのときの画像は残さない
$queue = [System.Collections.Generic.Queue[string]]::new([string[]]$plan.Keys)
while ($queue.Count) {
  $step = $queue.Dequeue()
  $needs = if ($after.Contains($step)) { $after[$step] } elseif (-not ($standalone | Where-Object { $step -like $_ })) { 'main-grid-again' }
  foreach ($need in $needs) {
    if (-not $steps.Contains($need)) { throw "scenes.ps1 にある手順が take.ps1 にありません: $need" }
    if (-not $plan.Contains($need)) {
      $plan[$need] = @()
      $queue.Enqueue($need)
    }
  }
}
$plan
