<#
.SYNOPSIS
アプリを起動し、見本のライブラリーを取り込んで、各画面の画像を撮る。.github/workflows/screenshots.yml から呼び出す。

.DESCRIPTION
画面の操作には UI オートメーションを使う。メニューなどの項目は、表示中の文言（Strings/ja/Resources.resw）で探す。
撮れなかった画面があっても残りを撮り続け、最後にまとめて報告して終了コード 1 を返す。
撮る画面を Scenes で指定しなければ、すべて撮る。指定のしかたと、画面どうしの前後のつながりは scenes.ps1 に書く。
マウスとキーボードを操作し、画面の解像度も変えるため、作業中のパソコンでは実行しないこと。
#>
param(
  [Parameter(Mandatory)] [string]$Exe,
  [Parameter(Mandatory)] [string]$Work,
  [Parameter(Mandatory)] [string]$Output,
  [string[]]$Themes = @('light', 'dark'),
  [string[]]$Scenes
)
$ErrorActionPreference = 'Stop'
$plan = & (Join-Path $PSScriptRoot 'scenes.ps1') $Scenes
# fetch.py が、一部だけの撮影をすべての画面の確認と取り違えないように知らせる
if ($plan -or $Themes.Count -lt 2) { Write-Host "SCREENSHOT-SCOPE 画面: $(if ($plan) { $Scenes -join ', ' } else { 'すべて' })、テーマ: $($Themes -join ', ')" }
Add-Type -AssemblyName System.Windows.Forms, System.Drawing, UIAutomationClient, UIAutomationTypes
Add-Type -TypeDefinition @'
using System;
using System.Collections.Generic;
using System.IO;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

public static class Native {
  [StructLayout(LayoutKind.Sequential)] public struct Rect { public int Left, Top, Right, Bottom; }
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct DevMode {
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
    public short SpecVersion, DriverVersion, Size, DriverExtra; public int Fields, PositionX, PositionY, Orientation, FixedOutput;
    public short Color, Duplex, YResolution, TTOption, Collate;
    [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string FormName;
    public short LogPixels; public int BitsPerPel, Width, Height, Flags, Frequency, R1, R2, R3, R4, R5, R6, R7, R8;
  }
  delegate bool EnumProc(IntPtr window, IntPtr param);
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback, IntPtr param);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr window, out int processId);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr window);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassNameW(IntPtr window, char[] name, int length);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int EnumDisplaySettingsW(string device, int mode, ref DevMode settings);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsW(ref DevMode settings, int flags);
  [DllImport("dwmapi.dll")] static extern int DwmGetWindowAttribute(IntPtr window, int attribute, out Rect value, int size);
  [DllImport("user32.dll")] static extern void mouse_event(uint flags, int x, int y, uint data, UIntPtr extra);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
  [DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr window, int x, int y, int width, int height, bool repaint);
  [DllImport("user32.dll")] public static extern bool SetCaretBlinkTime(uint milliseconds);
  [DllImport("user32.dll")] public static extern bool SystemParametersInfoW(uint action, uint param, IntPtr value, uint flags);
  [DllImport("user32.dll")] public static extern bool PostMessageW(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

  // アプリのウィンドウだけを、手前にあるものから順に返す（メニューなどの部品は含めない）
  public static IntPtr[] Windows(int processId) {
    var result = new List<IntPtr>();
    EnumWindows((window, _) => {
      GetWindowThreadProcessId(window, out var owner);
      var name = new char[64];
      if (owner == processId && IsWindowVisible(window) && new string(name, 0, GetClassNameW(window, name, name.Length)) == "WinUIDesktopWin32WindowClass") { result.Add(window); }
      return true;
    }, IntPtr.Zero);
    return result.ToArray();
  }
  // 2 枚の画像（1 画素 4 バイト）で、色の違う画素の数
  public static int Difference(byte[] first, byte[] second) {
    if (first == null || first.Length != second.Length) { return int.MaxValue; }
    var count = 0;
    for (var i = 0; i < first.Length; i += 4) { if (BitConverter.ToInt32(first, i) != BitConverter.ToInt32(second, i)) { count++; } }
    return count;
  }
  // Windows のハイコントラスト（黒）をオンにする。アプリより先にオンにしておく
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct HighContrast { public int Size, Flags; [MarshalAs(UnmanagedType.LPWStr)] public string Scheme; }
  [DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "SystemParametersInfoW")] static extern bool SetHighContrastInfo(uint action, int param, ref HighContrast value, uint flags);
  public static bool EnableHighContrast() {
    var value = new HighContrast { Size = Marshal.SizeOf<HighContrast>(), Flags = 1, Scheme = "High Contrast Black" };
    return SetHighContrastInfo(0x43, value.Size, ref value, 3);
  }
  // 影を除いた、見えているウィンドウの範囲
  public static Rect Bounds(IntPtr window) { DwmGetWindowAttribute(window, 9, out var rect, Marshal.SizeOf<Rect>()); return rect; }
  public static void Click(int x, int y, bool right) { SetCursorPos(x, y); mouse_event(right ? 8u : 2u, 0, 0, 0, UIntPtr.Zero); mouse_event(right ? 16u : 4u, 0, 0, 0, UIntPtr.Zero); }
  // カーソルを少しずつ動かして乗せる。位置を変えるだけでは、アプリに動きが伝わらない
  public static void Hover(int x, int y) {
    SetCursorPos(x - 5, y);
    for (var i = 0; i < 5; i++) { System.Threading.Thread.Sleep(50); mouse_event(1u, 1, 0, 0, UIntPtr.Zero); }
  }
  // 1 で上、-1 で下へ 1 ノッチ回す
  public static void Wheel(int x, int y, int notches) { SetCursorPos(x, y); mouse_event(0x800u, 0, 0, unchecked((uint)(notches * 120)), UIntPtr.Zero); }
  public static int SetResolution(int width, int height) {
    var settings = new DevMode(); settings.Size = (short)Marshal.SizeOf<DevMode>();
    EnumDisplaySettingsW(null, -1, ref settings);
    settings.Width = width; settings.Height = height; settings.Fields = 0x180000;
    return ChangeDisplaySettingsW(ref settings, 0);
  }

  // OneDrive と同じ Windows の仕組み（Cloud Files API）で、フォルダーの中のファイルを、中身がクラウドにしかない状態にする。
  // ダウンロードに応じるアプリはないため、中身を読もうとすると必ず失敗する
  [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct SyncRegistration {
    public int Size; [MarshalAs(UnmanagedType.LPWStr)] public string ProviderName; [MarshalAs(UnmanagedType.LPWStr)] public string ProviderVersion;
    public IntPtr RootIdentity; public int RootIdentityLength; public IntPtr FileIdentity; public int FileIdentityLength; public Guid ProviderId;
  }
  [StructLayout(LayoutKind.Sequential)] struct SyncPolicies { public int Size; public short Hydration, HydrationModifier, Population, PopulationModifier; public int InSync, HardLink, PlaceholderManagement; }
  [DllImport("cldapi.dll", CharSet = CharSet.Unicode, PreserveSig = false)] static extern void CfRegisterSyncRoot(string path, ref SyncRegistration registration, ref SyncPolicies policies, int flags);
  [DllImport("cldapi.dll", PreserveSig = false)] static extern void CfConvertToPlaceholder(SafeFileHandle file, byte[] identity, int identityLength, int flags, IntPtr usn, IntPtr overlapped);
  public static void MakeCloudOnly(string folder) {
    var registration = new SyncRegistration { Size = Marshal.SizeOf<SyncRegistration>(), ProviderName = "MediaDeckScreenshots", ProviderVersion = "1.0", ProviderId = new Guid("6a1b8c0e-5f0d-4c55-9a53-0f5d3c0a7b21") };
    // ファイルの一覧はいつも PC にあるものとし（ALWAYS_FULL）、同期するアプリがつながっていなくても、中身のないファイルを作れるようにする
    var policies = new SyncPolicies { Size = Marshal.SizeOf<SyncPolicies>(), Hydration = 2, Population = 3, PlaceholderManagement = 7 };
    CfRegisterSyncRoot(folder, ref registration, ref policies, 6);
    foreach (var path in Directory.GetFiles(folder)) {
      using var file = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
      // 同期済みの印を付けて（1）、中身を消す（2）
      CfConvertToPlaceholder(file.SafeFileHandle, new byte[] { 1 }, 1, 3, IntPtr.Zero, IntPtr.Zero);
    }
  }
}
'@

$repository = Resolve-Path (Join-Path $PSScriptRoot '../..')
$prepare = Join-Path $PSScriptRoot 'prepare.py'
$data = Join-Path $Work 'data'
$failures = [System.Collections.Generic.List[string]]::new()
$automation = [System.Windows.Automation.AutomationElement]
$types = [System.Windows.Automation.ControlType]
$descendants = [System.Windows.Automation.TreeScope]::Descendants
$texts = @{}
foreach ($project in 'MediaDeck', 'MediaDeck.MediaItemTypes.UI') {
  [xml]$resources = Get-Content (Join-Path $repository "$project/Strings/ja/Resources.resw") -Raw -Encoding UTF8
  foreach ($entry in $resources.root.data) { $texts[$entry.name] = $entry.value }
}

function Invoke-Prepare {
  python $prepare @args
  if ($LASTEXITCODE -ne 0) { throw "prepare.py $($args[0]) に失敗しました。" }
}

# 条件を満たすまで繰り返し調べ、見つかった値を返す
function Wait-For([string]$What, [scriptblock]$Condition, [double]$Seconds = 15) {
  $watch = [Diagnostics.Stopwatch]::StartNew()
  do {
    $value = & $Condition
    if ($value) { return $value }
    Start-Sleep -Milliseconds 200
  } while ($watch.Elapsed.TotalSeconds -lt $Seconds)
  throw "見つかりません: $What"
}

# 起動中の画面で操作が必要な場合は、メインウィンドウを待つ前に行う操作を渡す
function Start-App([scriptblock]$OnStarting) {
  $script:app = Start-Process -FilePath $Exe -ArgumentList '--base', $data -PassThru
  $null = $script:app.Handle
  if ($OnStarting) { & $OnStarting }
  $script:main = Wait-For 'メインウィンドウ' {
    if ($script:app.HasExited) { throw "アプリが終了しました（終了コード 0x$('{0:X8}' -f $script:app.ExitCode)）。" }
    # 起動中の表示が閉じて、メインウィンドウだけになるのを待つ
    $windows = [Native]::Windows($script:app.Id)
    if ($windows.Count -eq 1 -and (Find-Element 'Menu' -Root $windows[0])) { $windows[0] }
  } 60
}

function Stop-App {
  # 撮る画面がなく、起動しなかったとき
  if ($script:start) {
    $script:start = $null
    return
  }
  $null = [Native]::PostMessageW($script:main, 0x10, 0, 0)
  if (-not $script:app.WaitForExit(30000)) {
    $script:app.Kill()
    throw 'アプリが終了しません。'
  }
}

# 名前か AutomationId が一致する、画面に見えている部品を返す。メニューは別のウィンドウになるため、アプリのすべてのウィンドウから探す
function Find-Element([string]$Name, [IntPtr]$Root = [IntPtr]::Zero, [System.Windows.Automation.ControlType]$Type, [switch]$IncludeHidden) {
  $match = [System.Windows.Automation.OrCondition]::new(
    [System.Windows.Automation.PropertyCondition]::new($automation::NameProperty, $Name),
    [System.Windows.Automation.PropertyCondition]::new($automation::AutomationIdProperty, $Name))
  if ($Type) { $match = [System.Windows.Automation.AndCondition]::new($match, [System.Windows.Automation.PropertyCondition]::new($automation::ControlTypeProperty, $Type)) }
  $roots = if ($Root -ne [IntPtr]::Zero) { , $automation::FromHandle($Root) } else {
    $automation::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children, [System.Windows.Automation.PropertyCondition]::new($automation::ProcessIdProperty, $script:app.Id))
  }
  foreach ($item in $roots) {
    foreach ($element in $item.FindAll($descendants, $match)) {
      if ($IncludeHidden -or -not $element.Current.IsOffscreen) { return $element }
    }
  }
}

function Get-Element([string]$Name, [IntPtr]$Root = [IntPtr]::Zero, [System.Windows.Automation.ControlType]$Type, [switch]$IncludeHidden) {
  Wait-For $Name { Find-Element $Name -Root $Root -Type $Type -IncludeHidden:$IncludeHidden }
}

# 部品を操作する。押す・選ぶ・開くの操作を受け付けない部品は、マウスでクリックする
function Invoke-Element([System.Windows.Automation.AutomationElement]$Element) {
  $pattern = $null
  if ($Element.TryGetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern, [ref]$pattern)) {
    $pattern.Invoke()
  } elseif ($Element.TryGetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern, [ref]$pattern)) {
    $pattern.Select()
  } elseif ($Element.TryGetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern, [ref]$pattern)) {
    $pattern.Expand()
  } else {
    Invoke-Click $Element
  }
}

# 部品そのものか、それを囲む部品のうち、指定した種類のものを返す
function Get-Owner([System.Windows.Automation.AutomationElement]$Element, [System.Windows.Automation.ControlType]$Type) {
  while ($Element.Current.ControlType -ne $Type) { $Element = [System.Windows.Automation.TreeWalker]::ControlViewWalker.GetParent($Element) }
  $Element
}

function Invoke-Click([System.Windows.Automation.AutomationElement]$Element, [switch]$Right) {
  $box = $Element.Current.BoundingRectangle
  [Native]::Click($box.X + $box.Width / 2, $box.Y + $box.Height / 2, $Right)
}

# 部品の左上の角に近い位置で、ホイールを 1 ノッチ回す
function Invoke-Wheel([System.Windows.Automation.AutomationElement]$Element, [int]$Notches) {
  $box = $Element.Current.BoundingRectangle
  [Native]::Wheel($box.X + 20, $box.Y + 20, $Notches)
}

function Get-Picture([IntPtr]$Window) {
  $box = [Native]::Bounds($Window)
  $picture = [System.Drawing.Bitmap]::new($box.Right - $box.Left, $box.Bottom - $box.Top)
  $graphics = [System.Drawing.Graphics]::FromImage($picture)
  $graphics.CopyFromScreen($box.Left, $box.Top, 0, 0, $picture.Size)
  $graphics.Dispose()
  $picture
}

function Get-Pixel([System.Drawing.Bitmap]$Picture) {
  $data = $Picture.LockBits([System.Drawing.Rectangle]::new(0, 0, $Picture.Width, $Picture.Height), 'ReadOnly', 'Format32bppArgb')
  $bytes = [byte[]]::new($data.Stride * $data.Height)
  [Runtime.InteropServices.Marshal]::Copy($data.Scan0, $bytes, 0, $bytes.Length)
  $Picture.UnlockBits($data)
  , $bytes
}

# 読み込みや動きが落ち着くのを待って保存する。スクロールできることを示す矢印は動き続けるため、ごくわずかな違いは無視する
function Save-Picture([string]$Name, [IntPtr]$Window, [switch]$KeepCursor) {
  if (-not $KeepCursor) { $null = [Native]::SetCursorPos(0, 0) }
  $watch = [Diagnostics.Stopwatch]::StartNew()
  $previous = $null
  $same = 0
  do {
    Start-Sleep -Milliseconds 300
    if ($picture) { $picture.Dispose() }
    $picture = Get-Picture $Window
    $current = Get-Pixel $picture
    $same = if ([Native]::Difference($previous, $current) -lt 800) { $same + 1 } else { 0 }
    $previous = $current
  } while ($same -lt 2 -and $watch.Elapsed.TotalSeconds -lt 6)
  # 指定されていない画像は残さない。次の操作に進めるように、落ち着くのを待つところまでは同じにする
  if ($plan -and -not ($script:keep | Where-Object { $Name -like $_ })) {
    $picture.Dispose()
    return
  }
  $script:saved += $Name
  $picture.Save((Join-Path $Output "$script:theme-$Name.png"), [System.Drawing.Imaging.ImageFormat]::Png)
  $picture.Dispose()
  Write-Host "撮影: $script:theme-$Name$(if ($same -lt 2) { '（動きが落ち着かないまま撮影）' })"
}

# メインウィンドウの指定した位置にマウスカーソルを乗せ、ツールチップが出てから撮る
function Save-ToolTip([string]$Name, [double]$X, [double]$Y) {
  $find = {
    $automation::RootElement.FindAll([System.Windows.Automation.TreeScope]::Children, [System.Windows.Automation.PropertyCondition]::new($automation::ProcessIdProperty, $script:app.Id)) |
      ForEach-Object { $_.FindFirst([System.Windows.Automation.TreeScope]::Subtree, [System.Windows.Automation.PropertyCondition]::new($automation::ControlTypeProperty, $types::ToolTip)) } |
      Where-Object { $_ -and -not $_.Current.IsOffscreen }
  }
  $null = [Native]::SetCursorPos(0, 0)
  $null = Wait-For '前のツールチップが閉じること' { -not (& $find) }
  [Native]::Hover($X, $Y)
  $null = Wait-For 'ツールチップ' $find
  Save-Picture $Name $script:main -KeepCursor
}

# 1 画面分の操作と撮影。失敗しても次の画面に進めるように、開いたままのウィンドウとメニューを最後に閉じる
# アプリは、$start に入れた手順で、最初の画面を撮る直前に起動する。撮る画面がなければ起動しない
function Step([string]$Name, [scriptblock]$Action) {
  if ($plan -and -not $plan.Contains($Name)) { return }
  $script:keep = if ($plan) { $plan[$Name] }
  $script:saved = @()
  if ($script:start) {
    $starting, $script:start = $script:start, $null
    & $starting
  }
  if ($script:app.HasExited) {
    $failures.Add("$script:theme-${Name}: アプリが終了しているため撮れません")
    return
  }
  # 固まったアプリの部品を探すと 1 画面に 1 分ほどかかり、全体が制限時間を超えて画像が 1 枚も残らなくなる
  $script:app.Refresh()
  if (-not $script:app.Responding) {
    $failures.Add("$script:theme-${Name}: アプリが応答しないため撮れません")
    return
  }
  try {
    & $Action
    foreach ($expected in $script:keep) { if (-not ($script:saved -like $expected)) { throw "画像がありません: $expected" } }
  } catch {
    $failures.Add("$script:theme-${Name}: $_")
    Write-Host "::error::$script:theme-${Name}: $_"
    $script:keep = "$Name-failed"
    if (-not $script:app.HasExited) { Save-Picture "$Name-failed" $script:main }
  } finally {
    foreach ($window in [Native]::Windows($script:app.Id)) { if ($window -ne $script:main) { Close-Window $window } }
    $null = [Native]::SetForegroundWindow($script:main)
    [System.Windows.Forms.SendKeys]::SendWait('{ESC}{ESC}')
  }
}

function Select-Tab([string]$Name) {
  $null = [Native]::SetForegroundWindow($script:main)
  Invoke-Element (Get-Element $Name -Root $script:main -Type $types::TabItem)
}

# 操作して新しく開いたウィンドウを返す
function Open-Window([scriptblock]$Action) {
  $before = [Native]::Windows($script:app.Id)
  & $Action
  Wait-For '新しく開いたウィンドウ' { [Native]::Windows($script:app.Id) | Where-Object { $_ -notin $before } | Select-Object -First 1 }
}

# 設定のウィンドウを開き、左の一覧からページを選ぶ。開いた直後のクリックは受け付けられないことがあるため、選ばれるまで押し直す
function Open-ConfigPage([string]$Key) {
  $window = Open-Window { Invoke-Menu 'NavMenu_Config' }
  $item = Get-Element $texts[$Key] -Root $window -Type $types::ListItem
  $null = Wait-For "設定のページ $($texts[$Key])" {
    Invoke-Click $item
    Start-Sleep -Milliseconds 500
    $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Current.IsSelected
  }
  $window
}

# 詳細ペインの「メタデータ」を開く。見出しと同じ名前の文字もあるため、開閉できるものを探す
function Expand-Metadata {
  $header = Wait-For 'メタデータの見出し' {
    $automation::FromHandle($script:main).FindAll($descendants, [System.Windows.Automation.PropertyCondition]::new($automation::NameProperty, $texts['Details_Metadata.Header'])) |
      Where-Object { $_.GetSupportedPatterns() -contains [System.Windows.Automation.ExpandCollapsePattern]::Pattern } | Select-Object -First 1
  }
  $header.GetCurrentPattern([System.Windows.Automation.ExpandCollapsePattern]::Pattern).Expand()
}

# メインウィンドウのメニューを、文言のキーの順にたどる
function Invoke-Menu([string[]]$Keys) {
  Invoke-Element (Get-Element 'Menu' -Root $script:main -Type $types::Button)
  foreach ($key in $Keys) { Invoke-Element (Get-Element $texts["$key.Text"] -Type $types::MenuItem) }
}

# フォーカスのある入力欄に、人が打つくらいの間隔で入力し、出た候補の一覧を返す。候補は 1 文字ごとに選び直される
function Enter-SuggestText([string]$Text) {
  foreach ($letter in $Text.ToCharArray()) {
    [System.Windows.Forms.SendKeys]::SendWait($letter)
    Start-Sleep -Milliseconds 300
  }
  Get-Element 'SuggestionsList'
}

# 入力欄の文字を消し、候補が閉じるのを待つ。閉じる前に Esc を押すと、消す前の文字に戻ってしまう
function Clear-SuggestText([int]$Length) {
  [System.Windows.Forms.SendKeys]::SendWait("{BACKSPACE $Length}")
  $null = Wait-For '候補が閉じること' { -not (Find-Element 'SuggestionsList') }
}

# 候補の出る入力欄に、フォーカスを移す
function Set-SuggestFocus([string]$Name, [IntPtr]$Root) {
  (Get-Element $Name -Root $Root).FindFirst($descendants, [System.Windows.Automation.PropertyCondition]::new($automation::ControlTypeProperty, $types::Edit)).SetFocus()
}

function Close-Window([IntPtr]$Window) {
  $null = [Native]::PostMessageW($Window, 0x10, 0, 0)
  $null = Wait-For 'ウィンドウが閉じること' { $Window -notin [Native]::Windows($script:app.Id) }
}

New-Item -ItemType Directory -Path $Output -Force | Out-Null
$null = [Native]::SetResolution(1920, 1080)
# 動きの途中や、点滅するカーソルの有無で画像が変わらないようにする
$null = [Native]::SystemParametersInfoW(0x1043, 0, 0, 0)
$null = [Native]::SetCaretBlinkTime([uint]::MaxValue)
if ($Themes -contains 'contrast') {
  if (-not $plan -or $Themes.Count -gt 1) { throw 'ハイコントラストは、画面を指定して、単独で撮ってください。' }
  if (-not [Native]::EnableHighContrast()) { throw 'ハイコントラストをオンにできません。' }
  Start-Sleep -Seconds 5
}
Start-Sleep -Seconds 1

Invoke-Prepare media $Work (Join-Path (Split-Path $Exe) 'Assets/ffmpeg.exe')
# 日時は撮影のたびに変わるため、画面を見比べられるように固定する
Get-ChildItem $Work -Recurse -File | ForEach-Object { $_.CreationTime = $_.LastWriteTime = $_.LastAccessTime = '2026-01-15 09:30:00' }
Start-App
Invoke-Prepare wait $Work
Stop-App
Invoke-Prepare seed $Work

# 一覧の先頭に近く、スクロールせずに見えるファイル
$image = 'フラクタル（縦長）.png'

# タブ（prepare.py の TABS）ごとに、ファイルを 1 つ選んで撮るもの。3 つ目には、選んだあとに撮る前の操作を書く
$tabs = [ordered]@{
  'main-grid' = 'グリッド', $image; 'main-group' = 'グループ', '説明書.pdf'; 'main-list' = 'リスト', $image
  # 詳細の下の一覧は、選んだファイルの近くしか見えない。一覧で隣にあるファイルへ順に移る
  'main-detail-archive' = '詳細', '画像セット.zip', {
    # ホイールで、背景が透明な最後のページまでめくる
    Invoke-Wheel (Get-Element '1 / 4' -Root $main) -3
    $null = Get-Element '4 / 4' -Root $main
  }
  'main-detail-video' = '詳細', 'テスト映像.mp4'; 'main-detail-pdf' = '詳細', '説明書.pdf'; 'main-detail-image' = '詳細', $image; 'main-detail-transparent' = '詳細', 'ロゴ（背景が透明）.png'
  'main-tags' = 'タグ', $image; 'main-albums' = 'アルバム', $image; 'main-panes-hidden' = '左右を隠す', $image
}

# メインウィンドウで操作してから撮るもの
$overlays = [ordered]@{
  'main-menu' = { Invoke-Menu 'NavMenu_HelpSubMenu' }
  'main-sort-menu' = { Invoke-Element (Get-Element $texts['Sort_CompactLabel.Text'] -Root $main) }
  'main-group-menu' = { Invoke-Element (Get-Element $texts['Group_CompactLabel.Text'] -Root $main) }
  'main-filter-menu' = { Invoke-Element (Get-Element $texts['Filter_CompactButtonLabel.Text'] -Root $main -Type $types::Text) }
  'main-context-menu' = { Invoke-Click (Get-Element $image -Root $main -Type $types::ListItem) -Right }
  'main-comparison' = {
    Invoke-Element (Get-Element $image -Root $main -Type $types::ListItem)
    (Get-Element '三角形.png' -Root $main -Type $types::ListItem).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).AddToSelection()
    Invoke-Click (Get-Element '三角形.png' -Root $main -Type $types::ListItem) -Right
    Invoke-Element (Get-Element $texts['Viewer_ContextCompare'] -Type $types::MenuItem)
  }
  'main-internal-viewer' = {
    $item = Get-Element $image -Root $main -Type $types::ListItem
    Invoke-Click $item; Invoke-Click $item
    $null = Get-Element $texts['InternalViewer_CloseButton.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name'] -Root $main -Type $types::Button
  }
}

# 中央の一覧のファイルにフォーカスを移す。候補の出る入力欄に残したまま Esc を押すと、消した文字が戻り、あとの画面に写ってしまう
function Set-FileFocus {
  (Get-Element $image -Root $main -Type $types::ListItem).SetFocus()
}

# 検索の条件を消して、元の一覧に戻す。空の検索欄で Backspace を押すと、1 回目で条件が選ばれ、次で消える
function Clear-SearchCondition {
  [System.Windows.Forms.SendKeys]::SendWait('^f')
  $null = Wait-For '元の一覧' {
    [System.Windows.Forms.SendKeys]::SendWait('{BACKSPACE}')
    Start-Sleep -Milliseconds 500
    Find-Element $image -Root $main -Type $types::ListItem
  }
  Set-FileFocus
}

# 左端のアイコンを、文言のキーで探して返す。フィルターは検索バーのボタンも同じ名前だが、先に見つかるのは左端のアイコン
function Get-LeftPaneIcon([string]$Key) {
  Get-Element $texts[$Key] -Root $main -Type $types::Button
}

# タグ管理で、カテゴリーとその先頭のタグを選ぶ
$selectTag = {
  # 開いた直後のウィンドウは、マウスのクリックを受け付けないことがあるため、文字を囲む項目を直接選ぶ
  Invoke-Element (Get-Owner (Get-Element 'その他' -Root $window) $types::ListItem)
  Invoke-Element (Wait-For 'タグの一覧の項目' { (Get-Element 'TagList' -Root $window).FindFirst($descendants, [System.Windows.Automation.PropertyCondition]::new($automation::ControlTypeProperty, $types::ListItem)) })
}

# タグ管理のタグの一覧から、名前の合う項目を返す。なければ何も返さない
$findTagItem = { param([string]$Name)
  $nameMatch = [System.Windows.Automation.AndCondition]::new(
    [System.Windows.Automation.PropertyCondition]::new($automation::NameProperty, $Name),
    [System.Windows.Automation.PropertyCondition]::new($automation::ControlTypeProperty, $types::Text))
  $text = (Get-Element 'TagList' -Root $window).FindFirst($descendants, $nameMatch)
  if ($text) { Get-Owner $text $types::ListItem }
}

# タグ管理で「ネコ」を選び、別のタグに統合するダイアログを開く。統合先の候補は、ダイアログが開くと出る
$openTagMerge = {
  Invoke-Element (Get-Owner (Get-Element '動物' -Root $window -Type $types::Text) $types::ListItem)
  Invoke-Element (Wait-For 'タグ「ネコ」' { & $findTagItem 'ネコ' })
  Invoke-Element (Get-Element 'MergeTagButton' -Root $window -Type $types::Button)
  $null = Get-Element 'SuggestionsList'
}

# 統合先に「猫」を選び、統合後のイメージが出るのを待つ
$selectMergeTarget = {
  [System.Windows.Forms.SendKeys]::SendWait('猫')
  [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')
  $null = Get-Element $texts['TagMergeDialog_SourceHeader.Text'] -Root $window
}

# ファイルの右クリックメニューを開き、文言のキーで選んだサブメニューを開く。既定のプログラムが出るまで待つ
$openSubMenu = { param([string]$File, [string]$Key, [string]$DefaultProgram)
  [System.Windows.Forms.SendKeys]::SendWait('{ESC}{ESC}')
  $null = Wait-For '前のメニューが閉じること' { -not (Find-Element $texts['Viewer_ContextOpenFolder'] -Type $types::MenuItem) }
  Invoke-Click (Get-Element $File -Root $main -Type $types::ListItem) -Right
  Invoke-Element (Get-Element $texts[$Key] -Type $types::MenuItem)
  $null = Get-Element ($texts['Viewer_ContextDefaultFormat'] -f $DefaultProgram) -Type $types::MenuItem
}

# カスタムプロパティ管理で、プロパティを選ぶ
$selectProperty = { param([string]$Name) Invoke-Element (Get-Owner (Get-Element $Name -Root $window -Type $types::Text) $types::ListItem) }

# 評価とキーワードの取り込みで、ライブラリのすべてのファイルを調べ、ファイルの一覧が出るのを待つ。取り込みはしないため、ほかの画面の評価とタグは変わらない
$scanAnnotations = {
  Invoke-Element (Get-Element $texts['AnnotationImport_ScanButton.Content'] -Root $window -Type $types::Button)
  $null = Get-Element 'パノラマ.jpg' -Root $window -Type $types::Text
}

# ファイルを 1 つ選んで、右クリックメニューから「サムネイル選択」を開く
$openThumbnailPicker = { param([string]$File)
  $item = Get-Element $File -Root $main -Type $types::ListItem
  Invoke-Element $item
  Invoke-Click $item -Right
  Invoke-Element (Get-Element $texts['Viewer_ContextRecreateThumbnail'] -Type $types::MenuItem)
}

# 「サムネイル選択」で「ランダム」を押し、新しいサムネイルができるのを待つ。選ばれる場所は、撮影のたびに変わる
$pickRandomThumbnail = {
  # 開いた直後は部品が作り直されることがあり、見つけたボタンが押す前になくなると失敗するため、探し直す
  $null = Wait-For $texts['ThumbnailPicker_Random.Text'] {
    try {
      Invoke-Element (Get-Owner (Get-Element $texts['ThumbnailPicker_Random.Text'] -Root $window -Type $types::Text) $types::Button)
      $true
    } catch {
      if ($_.Exception.GetBaseException() -isnot [System.Windows.Automation.ElementNotAvailableException]) { throw }
    }
  }
  $null = Wait-For '新しいサムネイル' { -not (Find-Element $texts['ThumbnailPicker_NoCandidateThumbnail.Text'] -Root $window) } 30
}

$openFilterManager = { Invoke-Element (Get-Element $texts['Filter_CompactButtonLabel.Text'] -Root $main -Type $types::Text); Invoke-Element (Get-Element $texts['Filter_OpenSettingsMenu.Text']) }

# ウィンドウを開いて撮るもの。Prepare には、開いたあとに撮る前の操作を書く
$windows = [ordered]@{
  'tag-manager' = @{ Open = { Invoke-Menu 'NavMenu_TagManager' }; Prepare = $selectTag }
  'tag-manager-parent-suggestions' = @{ Open = { Invoke-Menu 'NavMenu_TagManager' }; Prepare = {
      & $selectTag
      # 候補の一覧はウィンドウの下にはみ出すため、全体が写るように広げる
      $null = [Native]::MoveWindow($window, 200, 60, 1000, 900, $true)
      # 親タグの候補は、入力しなくても、フォーカスを移すと開く
      Set-SuggestFocus 'ParentTagSuggestBox' $window
      $null = Get-Element 'SuggestionsList'
    } }
  'tag-manager-merge' = @{ Open = { Invoke-Menu 'NavMenu_TagManager' }; Prepare = { & $openTagMerge; & $selectMergeTarget } }
  'tag-manager-merge-suggestions' = @{ Open = { Invoke-Menu 'NavMenu_TagManager' }; Prepare = $openTagMerge }
  'custom-property-manager' = @{ Open = { Invoke-Menu 'NavMenu_CustomPropertyManager' } }
  'custom-property-manager-number' = @{ Open = { Invoke-Menu 'NavMenu_CustomPropertyManager' }; Prepare = { & $selectProperty '価格' } }
  'custom-property-manager-choice' = @{ Open = { Invoke-Menu 'NavMenu_CustomPropertyManager' }; Prepare = { & $selectProperty '用途' } }
  'custom-property-manager-unavailable' = @{ Open = { Invoke-Menu 'NavMenu_CustomPropertyManager' }; Prepare = { & $selectProperty '購入日' } }
  'folder-manager' = @{ Open = { Invoke-Menu 'NavMenu_FolderManager' } }
  'annotation-import' = @{ Open = { Invoke-Menu 'NavMenu_AnnotationImport' }; Prepare = {
      & $scanAnnotations
      Invoke-Element (Get-Owner (Get-Element 'パノラマ.jpg' -Root $window -Type $types::Text) $types::ListItem)
      $null = Get-Element '三毛猫' -Root $window -Type $types::Text
    } }
  # 複数のファイルを選ぶと、付けられるファイルの数が出る
  'annotation-import-multiple' = @{ Open = { Invoke-Menu 'NavMenu_AnnotationImport' }; Prepare = {
      & $scanAnnotations
      Invoke-Element (Get-Element $texts['AnnotationImport_SelectAllButton.Content'] -Root $window -Type $types::Button)
      $null = Get-Element '東京' -Root $window -Type $types::Text
    } }
  # 右クリックから開くと、選んだファイルをすぐに調べる。取り込めるものがないファイルを選ぶ
  'annotation-import-nothing' = @{ Open = {
      Invoke-Click (Get-Element $image -Root $main -Type $types::ListItem) -Right
      Invoke-Element (Get-Element $texts['Viewer_ContextImportAnnotations'] -Type $types::MenuItem)
    }; Prepare = {
      $null = Wait-For '調べ終わること' { Find-Element $texts['AnnotationImport_ScanButton.Content'] -Root $window -Type $types::Button }
    } }
  'duplicates' = @{ Open = { Invoke-Menu 'NavMenu_DuplicateDetector' }; Prepare = {
      Invoke-Element (Get-Element $texts['Duplicate_StartDetection.Content'] -Root $window -Type $types::Button)
      $null = Get-Element '三角形のコピー.png' -Root $window
    } }
  'thumbnail-bulk' = @{ Open = {
      Invoke-Element (Get-Element $image -Root $main -Type $types::ListItem)
      (Get-Element 'テスト映像.mp4' -Root $main -Type $types::ListItem).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).AddToSelection()
      Invoke-Click (Get-Element 'テスト映像.mp4' -Root $main -Type $types::ListItem) -Right
      Invoke-Element (Get-Element $texts['Viewer_ContextRecreateThumbnail'] -Type $types::MenuItem)
    }; Prepare = {
      (Get-Element $texts['BulkThumbnailRegeneration_UseCurrentMethod.Content'] -Root $window -Type $types::CheckBox).GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle()
      # 動画の抽出位置の欄に入力したまま閉じる。閉じるときにアプリが落ちると、次の画面から撮れなくなるため気付ける
      (Wait-For '入力できる抽出位置の欄' { Find-Element 'InputBox' -Root $window | Where-Object { $_.Current.IsEnabled } }).SetFocus()
      [System.Windows.Forms.SendKeys]::SendWait('7')
    } }
  'thumbnail-bulk-random' = @{ Open = {
      Invoke-Element (Get-Element 'テスト映像.mp4' -Root $main -Type $types::ListItem)
      foreach ($file in '画像セット.zip', '説明書.pdf') {
        (Get-Element $file -Root $main -Type $types::ListItem).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).AddToSelection()
      }
      Invoke-Click (Get-Element '説明書.pdf' -Root $main -Type $types::ListItem) -Right
      Invoke-Element (Get-Element $texts['Viewer_ContextRecreateThumbnail'] -Type $types::MenuItem)
    }; Prepare = {
      # 動画・PDF・アーカイブの設定がすべて写るように広げる
      $null = [Native]::MoveWindow($window, 200, 60, 1120, 940, $true)
      (Get-Element $texts['BulkThumbnailRegeneration_UseCurrentMethod.Content'] -Root $window -Type $types::CheckBox).GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle()
      # どの種別でも、ランダムは選択肢の最後にある
      foreach ($combo in $automation::FromHandle($window).FindAll($descendants, [System.Windows.Automation.PropertyCondition]::new($automation::ControlTypeProperty, $types::ComboBox))) {
        $combo.SetFocus()
        [System.Windows.Forms.SendKeys]::SendWait('{END}')
      }
      $null = Wait-For '番号と割合の欄が消えること' { -not (Find-Element 'InputBox' -Root $window) }
    } }
  'thumbnail-picker-video' = @{ Open = { & $openThumbnailPicker 'テスト映像.mp4' }; Prepare = {
      & $pickRandomThumbnail
      # プレイヤーが、選ばれた位置に動くのを待つ
      Start-Sleep -Seconds 2
    } }
  'thumbnail-picker-pdf' = @{ Open = { & $openThumbnailPicker '説明書.pdf' }; Prepare = $pickRandomThumbnail }
  'thumbnail-picker-archive' = @{ Open = { & $openThumbnailPicker '画像セット.zip' }; Prepare = $pickRandomThumbnail }
  'statistics' = @{ Open = { Invoke-Menu 'NavMenu_Statistics' } }
  'web-viewer' = @{ Open = { Invoke-Menu 'NavMenu_WebViewer' } }
  'maintenance' = @{ Open = { Invoke-Menu 'NavMenu_Maintenance' } }
  'maintenance-view-history' = @{ Open = { Invoke-Menu 'NavMenu_Maintenance' }; Prepare = {
      Invoke-Element (Get-Element $texts['Maintenance_Tab_ViewHistory'] -Root $window -Type $types::ListItem)
      $null = Get-Element $texts['Maintenance_ClearViewHistoryButton.Content'] -Root $window -Type $types::Button
    } }
  'maintenance-thumbnail' = @{ Open = { Invoke-Menu 'NavMenu_Maintenance' }; Prepare = {
      Invoke-Element (Get-Element $texts['Maintenance_Tab_Thumbnail'] -Root $window -Type $types::ListItem)
      $null = Get-Element $texts['Maintenance_FindUnusedThumbnailsButton.Content'] -Root $window -Type $types::Button
    } }
  'sort-manager' = @{ Open = { Invoke-Element (Get-Element $texts['Sort_CompactLabel.Text'] -Root $main); Invoke-Element (Get-Element $texts['Sort_OpenSettingsMenu'] -Type $types::MenuItem) } }
  # カスタムプロパティは、並べ替え項目の候補の最後に並ぶ
  'sort-manager-custom-property' = @{ Open = { Invoke-Element (Get-Element $texts['Sort_CompactLabel.Text'] -Root $main); Invoke-Element (Get-Element $texts['Sort_OpenSettingsMenu'] -Type $types::MenuItem) }; Prepare = {
      $root = $automation::FromHandle($window)
      $combo = Wait-For '並べ替え項目の候補' { $root.FindFirst($descendants, [System.Windows.Automation.PropertyCondition]::new($automation::ControlTypeProperty, $types::ComboBox)) }
      $combo.SetFocus()
      [System.Windows.Forms.SendKeys]::SendWait('{END}')
      # 「追加」は左の一覧の上にもあるため、後ろにあるほうを押す
      $addText = $root.FindAll($descendants, [System.Windows.Automation.PropertyCondition]::new($automation::NameProperty, $texts['SortManager_AddSortItemButton_Text.Text'])) | Where-Object { $_.Current.ControlType -eq $types::Text } | Select-Object -Last 1
      Invoke-Element (Get-Owner $addText $types::Button)
      $combo.SetFocus()
      [System.Windows.Forms.SendKeys]::SendWait(' ')
    } }
  'group-manager' = @{ Open = { Invoke-Element (Get-Element $texts['Group_CompactLabel.Text'] -Root $main); Invoke-Element (Get-Element $texts['Group_OpenSettingsMenu'] -Type $types::MenuItem) } }
  'filter-manager' = @{ Open = $openFilterManager }
  'filter-manager-tag-suggestions' = @{ Open = $openFilterManager; Prepare = {
      # 最初の条件を作ると、「タグ」の欄が選ばれた状態になる
      Invoke-Element (Get-Owner (Get-Element $texts['FilterManager_CreateFirstCondition.Text'] -Root $window) $types::Button)
      # 候補の一覧はウィンドウの下にはみ出すため、全体が写るように広げる
      $null = [Native]::MoveWindow($window, 200, 60, 1040, 900, $true)
      Set-SuggestFocus 'TagSuggestBox' $window
      $null = Enter-SuggestText '0'
    } }
  'shortcuts' = @{ Open = { Invoke-Menu 'NavMenu_HelpSubMenu', 'NavMenu_Shortcuts' } }
  'about' = @{ Open = { Invoke-Menu 'NavMenu_HelpSubMenu', 'NavMenu_About' } }
  'license' = @{ Open = { Invoke-Menu 'NavMenu_HelpSubMenu', 'NavMenu_License' } }
  'feedback' = @{ Open = { Invoke-Menu 'NavMenu_HelpSubMenu', 'NavMenu_Feedback' } }
  'log-console' = @{ Open = { Invoke-Menu 'NavMenu_HelpSubMenu', 'NavMenu_LogConsole' } }
}

foreach ($theme in $Themes) {
  $start = {
    Invoke-Prepare state $Work $theme
    Start-App
  }

  foreach ($scene in $tabs.Keys) {
    Step $scene {
      Select-Tab $tabs[$scene][0]
      Invoke-Element (Get-Element $tabs[$scene][1] -Root $main -Type $types::ListItem)
      if ($tabs[$scene][2]) { & $tabs[$scene][2] }
      Save-Picture $scene $main
      # 3 秒以上表示して閲覧履歴に残し、カレンダーの「閲覧日時」に出るようにする
      if ($scene -eq 'main-detail-image') { Start-Sleep -Seconds 4 }
    }
  }

  # 中央の一覧でファイルを選んでから、一覧にないファイルを履歴で選ぶと、その詳細に変わる。「詳細」で開いたファイルは、履歴の先頭に出る
  Step 'main-history' {
    Select-Tab '履歴'
    Invoke-Element (Get-Element '海.png' -Root $main -Type $types::ListItem)
    # 項目の名前には、最後に開いた日時も付く
    Invoke-Element (Wait-For '履歴の項目' {
      $automation::FromHandle($main).FindAll($descendants, [System.Windows.Automation.PropertyCondition]::new($automation::ControlTypeProperty, $types::ListItem)) | Where-Object { $_.Current.Name -like '渦.png *' } | Select-Object -First 1
    })
    Save-Picture 'main-history' $main
    # 2 つ目のテーマでは「詳細」で開いた回数が 2 回になるため、同じファイルが 2 行並ぶ。選んだ行はそのまま残る
    Invoke-Element (Get-Element 'RepositoryOptionsButton' -Root $main)
    Invoke-Element (Get-Element $texts['ViewHistoryRepository_ShowDuplicates.Content'] -Type $types::CheckBox)
    [System.Windows.Forms.SendKeys]::SendWait('{ESC}')
    $null = Wait-For '表示オプションが閉じること' { -not (Find-Element $texts['ViewHistoryRepository_ShowDuplicates.Content'] -Type $types::CheckBox) }
    Save-Picture 'main-history-duplicates' $main
  }

  Step 'main-calendar-month' {
    Select-Tab 'カレンダー'
    # 日付の書式は環境によって変わるため、件数で日を探す（2 件あるのは 1 日だけ）
    Invoke-Element (Wait-For 'カレンダーの日' {
      (Get-Element 'List' -Root $main).FindAll($descendants, [System.Windows.Automation.PropertyCondition]::new($automation::ControlTypeProperty, $types::ListItem)) | Where-Object { $_.Current.Name -like '* 2 件' } | Select-Object -First 1
    })
    Save-Picture 'main-calendar-month' $main
  }

  # グループにまとめたリスト。右のグループ一覧との境目と、列の幅を変えるつまみにマウスを乗せたところも見る
  Step 'main-list-group' {
    Select-Tab 'グループ'
    $viewers = (Get-Element 'ViewerModeSegmented' -Root $main).FindAll($descendants, [System.Windows.Automation.PropertyCondition]::new($automation::ControlTypeProperty, $types::ListItem))
    Invoke-Element $viewers[1]
    $header = Get-Element $texts['Viewer_ColumnResolution.Text'] -Root $main -Type $types::Text
    # 部品の操作だけで進めてきたウィンドウは、マウスの動きを受け取らないことがあるため、先に行を 1 回クリックする
    Invoke-Click (Get-Element '説明書.pdf' -Root $main -Type $types::ListItem)
    $box = $header.Current.BoundingRectangle
    [Native]::Hover($box.X - 11, $box.Y + $box.Height / 2)
    Start-Sleep -Milliseconds 500
    Save-Picture 'main-list-group' $main -KeepCursor
    Invoke-Element $viewers[0]
  }

  # 選んだ日のファイルを一覧で開き、カレンダーに戻ると元の月が出る
  Step 'main-calendar-list' {
    Select-Tab 'カレンダー'
    Invoke-Element (Get-Element 'ShowInListButton' -Root $main)
    Save-Picture 'main-calendar-list' $main
    $viewers = (Get-Element 'ViewerModeSegmented' -Root $main).FindAll($descendants, [System.Windows.Automation.PropertyCondition]::new($automation::ControlTypeProperty, $types::ListItem))
    Invoke-Element $viewers[$viewers.Count - 1]
    $null = Get-Element '2026年1月' -Root $main
  }

  # マスの上でホイールを回すと、前後の月に移る。左上のマスは、1 月では月の外、2 月では 1 日
  Step 'main-calendar-wheel' {
    Select-Tab 'カレンダー'
    $cells = Get-Element 'List' -Root $main
    Invoke-Wheel $cells -1
    $null = Get-Element '2026年2月' -Root $main
    Invoke-Wheel $cells 1
    $null = Get-Element '2026年1月' -Root $main
  }

  Step 'main-calendar-year' {
    Select-Tab 'カレンダー'
    Invoke-Element (Get-Element $texts['Calendar_DisplayMode_Year'] -Root $main -Type $types::ListItem)
    $null = Get-Element '2026年1月 5 件' -Root $main
    Save-Picture 'main-calendar-year' $main
  }

  # 左端のアイコンで、隠してある左ペインを開き、中身を切り替えて、もう一度押して隠す。Ctrl+B では、最後に見ていた中身が開く
  Step 'main-activity-bar' {
    $waitHidden = { $null = Wait-For '左ペインが隠れること' { -not (Find-Element '見本のタグ 01' -Root $main) } }
    Select-Tab '左右を隠す'
    Invoke-Click (Get-LeftPaneIcon 'Repository_Tab_Album')
    $null = Get-Element '旅行/2026年' -Root $main
    $tag = Get-LeftPaneIcon 'Repository_Tab_Tag'
    $tag.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle()
    $null = Get-Element '見本のタグ 01' -Root $main
    $box = $tag.Current.BoundingRectangle
    Save-ToolTip 'main-activity-bar-open' ($box.X + $box.Width / 2) ($box.Y + $box.Height / 2)
    Invoke-Click $tag
    & $waitHidden
    $box = (Get-LeftPaneIcon 'Repository_Tab_History').Current.BoundingRectangle
    Save-ToolTip 'main-activity-bar-hidden' ($box.X + $box.Width / 2) ($box.Y + $box.Height / 2)
    [System.Windows.Forms.SendKeys]::SendWait('^b')
    $null = Get-Element '見本のタグ 01' -Root $main
    [System.Windows.Forms.SendKeys]::SendWait('^b')
    & $waitHidden
  }

  # 並べ替え・グループ・フィルターを左ペインの下の段に積む。矢印キーで区切り線をまたいで移り、Space でも開ける
  Step 'main-left-pane-tiers' {
    Select-Tab 'グリッド'
    try {
      # 見出しのボタンから開く、表示範囲のオプション
      Invoke-Element (Get-Element 'RepositoryOptionsButton' -Root $main)
      $null = Get-Element $texts['FolderRepository_IncludeSubDirectories.Content'] -Type $types::CheckBox
      Save-Picture 'main-left-pane-options' $main
      [System.Windows.Forms.SendKeys]::SendWait('{ESC}')
      $null = Wait-For '表示オプションが閉じること' { -not (Find-Element $texts['FolderRepository_IncludeSubDirectories.Content'] -Type $types::CheckBox) }
      (Get-LeftPaneIcon 'Repository_Tab_Folder').SetFocus()
      foreach ($key in '{DOWN}', '{DOWN}', '{DOWN}', '{DOWN}', '{DOWN}', ' ') {
        [System.Windows.Forms.SendKeys]::SendWait($key)
        Start-Sleep -Milliseconds 200
      }
      $null = Wait-For '並べ替えのアイコンに印が付くこと' { (Get-LeftPaneIcon 'Sort_Header.Text').GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -eq 'On' }
      Save-Picture 'main-left-pane-sort' $main
      Invoke-Click (Get-LeftPaneIcon 'Group_Header.Text')
      Invoke-Click (Get-LeftPaneIcon 'Filter_Header.Text')
      $null = Get-Element $texts['Filter_EmptyMessage.Text'] -Root $main
      Save-Picture 'main-left-pane-stacked' $main
      # 上の段だけを閉じる
      Invoke-Click (Get-LeftPaneIcon 'Repository_Tab_Folder')
      $null = Wait-For '上の段が閉じること' { -not (Find-Element 'RepositoryOptionsButton' -Root $main) }
      Save-Picture 'main-left-pane-conditions' $main
      # 左ペイン全体を隠しても、検索バーのボタンは残る
      [System.Windows.Forms.SendKeys]::SendWait('^b')
      $null = Wait-For '左ペインが隠れること' { -not (Find-Element $texts['Filter_EmptyMessage.Text'] -Root $main) }
      Save-Picture 'main-left-pane-conditions-hidden' $main
      [System.Windows.Forms.SendKeys]::SendWait('^b')
      $null = Get-Element $texts['Filter_EmptyMessage.Text'] -Root $main
      Invoke-Click (Get-LeftPaneIcon 'Repository_Tab_Folder')
    } finally {
      # あとの画面のために、下の段を閉じる
      foreach ($key in 'Sort_Header.Text', 'Group_Header.Text', 'Filter_Header.Text') {
        $pattern = (Get-LeftPaneIcon $key).GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
        if ($pattern.Current.ToggleState -eq 'On') { $pattern.Toggle() }
      }
    }
  }

  Step 'main-grid-again' { Select-Tab 'グリッド' }
  foreach ($scene in $overlays.Keys) {
    Step $scene {
      & $overlays[$scene]
      Save-Picture $scene $main
    }
  }

  # PDF・アーカイブの最後のページからさらに進もうとしたときに、次の操作を選ぶ表示。アーカイブの次には PDF があり、PDF の次には開けるファイルがない
  Step 'main-paged-end' {
    $item = Get-Element '画像セット.zip' -Root $main -Type $types::ListItem
    Invoke-Click $item; Invoke-Click $item
    $page = Get-Element '1 / 4' -Root $main
    Invoke-Wheel $page -3
    $null = Get-Element '4 / 4' -Root $main
    # 続けて回すと最後のページで止まるため、間を空けて回し直す
    Start-Sleep -Milliseconds 600
    Invoke-Wheel $page -1
    $null = Get-Element $texts['PagedEndOverlay_Next.Text'] -Root $main -Type $types::Button
    Save-Picture 'main-paged-end' $main
    [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')
    $null = Get-Element '1 / 3' -Root $main
    [System.Windows.Forms.SendKeys]::SendWait('{PGDN 3}')
    $null = Get-Element $texts['PagedEndOverlay_NoNext.Text'] -Root $main
    Save-Picture 'main-paged-end-no-next' $main
  }

  # アーカイブの「ページの情報」。画像の右に並べて表示中のページの情報を出し、ページをめくるとそのページのものに替わる
  Step 'main-page-info' {
    $item = Get-Element '画像セット.zip' -Root $main -Type $types::ListItem
    Invoke-Click $item; Invoke-Click $item
    $page = Get-Element '1 / 4' -Root $main
    $toggle = (Get-Element $texts['MediaPreview_PageInfo.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name'] -Root $main -Type $types::Button).GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
    try {
      $toggle.Toggle()
      $null = Get-Element '1.jpg' -Root $main
      Save-Picture 'main-page-info' $main
      Invoke-Wheel $page -2
      $fileName = Get-Element '3.png' -Root $main
      Save-Picture 'main-page-info-png' $main
      # 情報の上で回したホイールは、情報をスクロールするだけで、端まで来てもページやファイルは変わらない
      Invoke-Wheel $fileName -30
      Start-Sleep -Milliseconds 500
      Save-Picture 'main-page-info-scrolled' $main
      $null = Get-Element '3 / 4' -Root $main
      Invoke-Element (Get-Element $texts['Details_Metadata_ShowFullText.Content'] -Root $main -Type $types::Hyperlink)
      $close = Get-Element $texts['MetadataValueDialog.CloseButtonText'] -Root $main -Type $types::Button
      Save-Picture 'main-page-info-text' $main
      Invoke-Element $close
      $null = Wait-For 'ダイアログが閉じること' { -not (Find-Element $texts['MetadataValueDialog.PrimaryButtonText'] -Root $main) }
      # 全画面表示では情報を出さない。終えると、情報を出したまま 1 ページ目から表示する
      [System.Windows.Forms.SendKeys]::SendWait('{F11}')
      $null = Wait-For '全画面表示で情報が消えること' { -not (Find-Element '3.png' -Root $main) }
      Save-Picture 'main-page-info-full-screen' $main
      [System.Windows.Forms.SendKeys]::SendWait('{F11}')
      $null = Get-Element '1.jpg' -Root $main
    } finally {
      if ($toggle.Current.ToggleState -eq 'On') { $toggle.Toggle() }
    }
    $null = Wait-For '情報が閉じること' { -not (Find-Element '1.jpg' -Root $main) }
  }

  # カードのハートでお気に入りに加える。次のテーマでも同じ画面になるように、最後に元へ戻す
  Step 'main-favorites' {
    $getHeart = {
      param([string]$Key)
      Wait-For "$($texts[$Key])のハート" {
        (Get-Element '三角形.png' -Root $main -Type $types::ListItem).FindFirst($descendants, [System.Windows.Automation.AndCondition]::new(
          [System.Windows.Automation.PropertyCondition]::new($automation::NameProperty, $texts[$Key]),
          [System.Windows.Automation.PropertyCondition]::new($automation::ControlTypeProperty, $types::Button)))
      }
    }
    # 続けて 2 回押しても、ファイルは開かず、お気に入りも元に戻る
    $heart = & $getHeart 'Favorite_Add'
    Invoke-Click $heart
    Invoke-Click $heart
    Start-Sleep -Seconds 1
    Invoke-Click (& $getHeart 'Favorite_Add')
    $null = & $getHeart 'Favorite_Remove'
    # お気に入りのファイルとそうでないファイルを一緒に選ぶと、詳細のハートは色の付いた線になる
    Invoke-Element (Get-Element 'テスト映像.mp4' -Root $main -Type $types::ListItem)
    (Get-Element '三角形.png' -Root $main -Type $types::ListItem).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).AddToSelection()
    Save-Picture 'main-favorites-mixed' $main
    Invoke-Click (& $getHeart 'Favorite_Remove')
    $null = & $getHeart 'Favorite_Add'
    Set-FileFocus
  }

  # ステータスバーには、1 件だけ選ぶとその情報、複数選ぶと件数と合計サイズが出る。幅が足りないときは、ファイル名を縮めて、入らない項目を右から隠す
  Step 'main-status-bar' {
    Invoke-Element (Get-Element 'テスト映像.mp4' -Root $main -Type $types::ListItem)
    Save-Picture 'main-status-bar' $main
    (Get-Element '三角形.png' -Root $main -Type $types::ListItem).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).AddToSelection()
    Save-Picture 'main-status-bar-multiple' $main
    Invoke-Element (Get-Element '一覧やカードで長い名前がどこで省略されるかを確かめるための画像_2026年12月24日.jpg' -Root $main -Type $types::ListItem)
    Save-Picture 'main-status-bar-long-name' $main
    $null = [Native]::MoveWindow($main, 200, 60, 1000, 900, $true)
    Save-Picture 'main-status-bar-narrow' $main
    $null = [Native]::MoveWindow($main, 200, 60, 1440, 900, $true)
    Set-FileFocus
  }

  # 検索欄の候補。収まらないときだけ、続きのある方向に影と三角が出る
  Step 'main-search-suggestions' {
    [System.Windows.Forms.SendKeys]::SendWait('^f')
    # 閉じて開き直しても出ることを確かめるため、一度消してから入力し直す
    $null = Enter-SuggestText 'prop.'
    Clear-SuggestText 5
    $list = Enter-SuggestText 'prop.'
    Save-Picture 'main-search-suggestions' $main
    Invoke-Wheel $list -1
    Save-Picture 'main-search-suggestions-scrolled' $main
    # 開いたまま候補を減らすと、影と三角は消える
    $null = Enter-SuggestText 'r'
    Save-Picture 'main-search-suggestions-short' $main
    Clear-SuggestText 6
  }

  # 「＋ OR」で足した行の検索欄
  Step 'main-search-suggestions-or' {
    $name = '[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name'
    Invoke-Element (Get-Element $texts["Search_AddOrRow.$name"] -Root $main -Type $types::Button)
    $remove = Get-Element $texts["Search_RemoveOrRow.$name"] -Root $main -Type $types::Button
    # 足した行には、表示されたあとにフォーカスが移る
    Start-Sleep -Seconds 1
    $null = Enter-SuggestText 'prop.'
    Save-Picture 'main-search-suggestions-or' $main
    Clear-SuggestText 5
    Invoke-Element $remove
  }

  # 右ペインの、タグ編集 Flyout 内のタグ追加欄の候補
  Step 'main-tag-suggestions' {
    Invoke-Element (Get-Element $image -Root $main -Type $types::ListItem)
    Invoke-Element (Get-Element 'EditTagsButton' -Root $main -Type $types::Button)
    Set-SuggestFocus 'TagSuggestBox' $main
    $null = Enter-SuggestText '0'
    Save-Picture 'main-tag-suggestions' $main
    Clear-SuggestText 1
    [System.Windows.Forms.SendKeys]::SendWait('{ESC}')
    $null = Wait-For 'タグ編集 Flyout が閉じること' { -not (Find-Element 'TagSuggestBox' -Root $main) }
    Set-FileFocus
  }

  # いつも入力欄を表示する設定のカスタムプロパティ。値のない動画を選んで編集 Flyout を開くと、空の入力欄が出る。動画で使えないプロパティは、残っている値と理由だけが出る
  Step 'main-custom-properties-always' {
    Invoke-Element (Get-Element 'テスト映像.mp4' -Root $main -Type $types::ListItem)
    $editButton = Get-Element 'EditCustomPropertiesButton' -Root $main -Type $types::Button -IncludeHidden
    $editButton.SetFocus()
    Start-Sleep -Milliseconds 300
    Invoke-Element $editButton
    $null = Wait-For '作者の入力欄' {
      $automation::FromHandle($main).FindFirst($descendants, [System.Windows.Automation.AndCondition]::new(
        [System.Windows.Automation.PropertyCondition]::new($automation::NameProperty, '作者'),
        [System.Windows.Automation.PropertyCondition]::new($automation::ControlTypeProperty, $types::Edit)))
    }
    Save-Picture 'main-custom-properties-always' $main
    [System.Windows.Forms.SendKeys]::SendWait('{ESC}')
    $null = Wait-For 'カスタムプロパティ編集 Flyout が閉じること' { -not (Find-Element 'EditCustomPropertiesHeaderText' -Root $main) }
    Set-FileFocus
  }

  # 詳細の下の方にある、プロパティとメタデータ・説明のカード。1 件だけ選んだときと、複数選んで内訳が出るとき
  Step 'main-detail-cards' {
    Invoke-Element (Get-Element 'テスト映像.mp4' -Root $main -Type $types::ListItem)
    Expand-Metadata
    # 右ペインの、タグの一覧より上で回す
    $box = [Native]::Bounds($main)
    $x = $box.Right - 140
    $y = $box.Top + 300
    [Native]::Wheel($x, $y, -4)
    Save-Picture 'main-detail-cards-properties' $main
    [Native]::Wheel($x, $y, -4)
    Save-Picture 'main-detail-cards-metadata' $main
    [Native]::Wheel($x, $y, -30)
    Save-Picture 'main-detail-cards-bottom' $main
    Invoke-Element (Get-Element $image -Root $main -Type $types::ListItem)
    (Get-Element 'テスト映像.mp4' -Root $main -Type $types::ListItem).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).AddToSelection()
    Start-Sleep -Seconds 1
    [Native]::Wheel($x, $y, -6)
    Save-Picture 'main-detail-cards-multiple' $main
    Set-FileFocus
  }

  # メタデータの長い値。一覧では先頭だけを出し、「全文を表示」でダイアログに出す。巨大な値はダイアログでも途中までにするが、コピーは全文になる
  Step 'main-metadata-value' {
    Invoke-Element (Get-Element '小さい画像.png' -Root $main -Type $types::ListItem)
    Expand-Metadata
    $showFullText = [System.Windows.Automation.AndCondition]::new(
      [System.Windows.Automation.PropertyCondition]::new($automation::NameProperty, $texts['Details_Metadata_ShowFullText.Content']),
      [System.Windows.Automation.PropertyCondition]::new($automation::ControlTypeProperty, $types::Hyperlink))
    # 上から、parameters・notes・workflow
    $links = @(Wait-For '「全文を表示」のある 3 項目' {
      $found = @($automation::FromHandle($main).FindAll($descendants, $showFullText))
      if ($found.Count -eq 3) { $found }
    })
    # 右ペインの、タグの一覧より上で回す。一覧の終わりの、長い値が続くところまで下げる
    $box = [Native]::Bounds($main)
    [Native]::Wheel($box.Right - 140, $box.Top + 300, -30)
    Save-Picture 'main-metadata-value-list' $main
    # 折り返しを切り替えて、本文の幅が変わることを見る
    Invoke-Element $links[0]
    $wrap = Get-Element $texts['MetadataValueDialog_WordWrapLabel.Text'] -Root $main -Type $types::Button
    Save-Picture 'main-metadata-value-text' $main
    $wrap.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle()
    Save-Picture 'main-metadata-value-text-nowrap' $main
    Invoke-Element (Get-Element $texts['MetadataValueDialog.CloseButtonText'] -Root $main -Type $types::Button)
    $null = Wait-For 'ダイアログが閉じること' { -not (Find-Element $texts['MetadataValueDialog.PrimaryButtonText'] -Root $main) }
    # 巨大な値。表示を省略していても全文をコピーし、コピーしてもダイアログは開いたままにする
    Invoke-Element $links[2]
    $copy = Get-Element $texts['MetadataValueDialog.PrimaryButtonText'] -Root $main -Type $types::Button
    Set-Clipboard '-'
    Invoke-Element $copy
    $copied = Wait-For 'コピーした値' { Get-Clipboard -Raw | Where-Object { $_ -ne '-' } }
    if ($copied.Length -le 100000) { throw "全文がコピーされていません: $($copied.Length) 文字" }
    Save-Picture 'main-metadata-value-huge' $main
    $wrap = Get-Element $texts['MetadataValueDialog_WordWrapLabel.Text'] -Root $main -Type $types::Button
    $wrap.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle()
    Save-Picture 'main-metadata-value-huge-nowrap' $main
    Invoke-Element (Get-Element $texts['MetadataValueDialog.CloseButtonText'] -Root $main -Type $types::Button)
    $null = Wait-For 'ダイアログが閉じること' { -not (Find-Element $texts['MetadataValueDialog.PrimaryButtonText'] -Root $main) }
    Set-FileFocus
  }

  # 詳細の「カスタムプロパティ」。編集 Flyout を開いて、値のないプロパティを足して入力し、保存できない入力では理由を出す。次のテーマでも同じ画面になるように、最後に元へ戻す
  Step 'main-custom-properties' {
    Invoke-Element (Get-Element '三角形.png' -Root $main -Type $types::ListItem)
    $editButton = Get-Element 'EditCustomPropertiesButton' -Root $main -Type $types::Button -IncludeHidden
    $editButton.SetFocus()
    Start-Sleep -Milliseconds 300
    Invoke-Element $editButton
    $price = Get-Element '価格' -Root $main -Type $types::Edit -IncludeHidden
    $price.SetFocus()
    [System.Windows.Forms.SendKeys]::SendWait('^aabc{ENTER}')
    $null = Get-Element $texts['Details_CustomProperty_NotNumberError'] -Root $main
    # 入力欄の下に出る理由まで見えるように、少し下へ送る
    Invoke-Wheel $price -1
    Start-Sleep -Milliseconds 500
    Save-Picture 'main-custom-properties-error' $main
    [System.Windows.Forms.SendKeys]::SendWait('^a800{ENTER}')
    $null = Wait-For '理由が消えること' { -not (Find-Element $texts['Details_CustomProperty_NotNumberError'] -Root $main) }

    # 未追加プロパティは Flyout 内にインラインのボタンとして並ぶ
    $addItem = Get-Element '整理済み' -Root $main -Type $types::Button -IncludeHidden
    $addItem.SetFocus()
    Start-Sleep -Milliseconds 500
    Save-Picture 'main-custom-properties-add' $main
    Invoke-Element $addItem
    # 足した欄にはフォーカスが移る。続けて「はい」を選ぶ
    Start-Sleep -Milliseconds 500
    [System.Windows.Forms.SendKeys]::SendWait(' ')
    Save-Picture 'main-custom-properties-added' $main
    [System.Windows.Forms.SendKeys]::SendWait(' ')
    [System.Windows.Forms.SendKeys]::SendWait('{ESC}')
    $null = Wait-For 'カスタムプロパティ編集 Flyout が閉じること' { -not (Find-Element 'EditCustomPropertiesHeaderText' -Root $main) }

    # 値の違うファイルを一緒に選んで編集 Flyout を開くと、値ごとの件数が出る
    Invoke-Element (Get-Element $image -Root $main -Type $types::ListItem)
    (Get-Element '三角形.png' -Root $main -Type $types::ListItem).GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).AddToSelection()
    $editButton = Get-Element 'EditCustomPropertiesButton' -Root $main -Type $types::Button -IncludeHidden
    $editButton.SetFocus()
    Start-Sleep -Milliseconds 300
    Invoke-Element $editButton
    (Get-Element '価格' -Root $main -Type $types::Edit -IncludeHidden).SetFocus()
    $null = Get-Element '1,200' -Root $main -Type $types::Text
    Save-Picture 'main-custom-properties-mixed' $main
    [System.Windows.Forms.SendKeys]::SendWait('{ESC}')
    $null = Wait-For 'カスタムプロパティ編集 Flyout が閉じること' { -not (Find-Element 'EditCustomPropertiesHeaderText' -Root $main) }
    Set-FileFocus
  }

  # 検索欄の候補からカスタムプロパティを選び、比べる値を入れて検索する
  Step 'main-custom-property-search' {
    [System.Windows.Forms.SendKeys]::SendWait('^f')
    $list = Enter-SuggestText 'prop.'
    Invoke-Click ($list.FindFirst($descendants, [System.Windows.Automation.PropertyCondition]::new($automation::NameProperty, '価格')))
    $null = Get-Element $texts['PropertyComparisonDialog.PrimaryButtonText'] -Root $main -Type $types::Button
    (Get-Element 'ValueTextBox' -Root $main).SetFocus()
    [System.Windows.Forms.SendKeys]::SendWait('900')
    Save-Picture 'main-custom-property-dialog' $main
    [System.Windows.Forms.SendKeys]::SendWait('{ENTER}')
    $null = Wait-For '価格が 900 より大きいファイルだけの一覧' { (Find-Element $image -Root $main -Type $types::ListItem) -and -not (Find-Element '三角形.png' -Root $main -Type $types::ListItem) }
    Save-Picture 'main-custom-property-searched' $main
    [System.Windows.Forms.SendKeys]::SendWait('^f')
    $null = Wait-For '元の一覧' {
      [System.Windows.Forms.SendKeys]::SendWait('{BACKSPACE}')
      Start-Sleep -Milliseconds 500
      Find-Element '三角形.png' -Root $main -Type $types::ListItem
    }
    Set-FileFocus
  }

  # メタデータの条件を選ぶと開くダイアログの、キーの候補
  Step 'main-metadata-key-suggestions' {
    [System.Windows.Forms.SendKeys]::SendWait('^f')
    $null = Enter-SuggestText 'meta.'
    [System.Windows.Forms.SendKeys]::SendWait('{DOWN}{ENTER}')
    $null = Get-Element 'KeySuggestBox' -Root $main
    # キーの一覧は、開いたあとに読み込まれる
    Start-Sleep -Seconds 1
    $null = Enter-SuggestText 'e'
    Save-Picture 'main-metadata-key-suggestions' $main
    # 候補を閉じる。入力欄にフォーカスがある間は、Esc ではダイアログは閉じない
    [System.Windows.Forms.SendKeys]::SendWait('{ESC}')
    Invoke-Element (Get-Element $texts['MetadataComparisonDialog.CloseButtonText'] -Root $main -Type $types::Button)
    $null = Wait-For 'ダイアログが閉じること' { -not (Find-Element 'KeySuggestBox' -Root $main) }
    Set-FileFocus
  }

  foreach ($scene in $windows.Keys) {
    Step $scene {
      $window = Open-Window $windows[$scene].Open
      if ($windows[$scene].Prepare) { & $windows[$scene].Prepare }
      Save-Picture $scene $window
    }
  }

  # フィルター条件の管理で、カテゴリごとの入力欄を撮る。そのまま追加できるものは追加して、一覧の表示も確かめる。作った条件は最後に削除する
  Step 'filter-categories' {
    $window = Open-Window $openFilterManager
    # 同じ「追加」が右側にもあるため、先に見つかる左の一覧の上のものを押す
    Invoke-Element (Get-Owner (Get-Element $texts['FilterManager_AddConditionButton_Text.Text'] -Root $window -Type $types::Text) $types::Button)
    $null = Get-Element $texts['FilterManager_ConditionSettingsHeader.Text'] -Root $window -Type $types::Text
    $modes = @{ Tag = 'FilterCreator_Tag_Mode_Presence'; Resolution = 'FilterCreator_Resolution_Mode_Orientation'; Exists = 'FilterCreator_Exists_Mode_HealthStatus' }
    $kinds = 'Tag', 'Favorite', 'Description', 'CustomProperty', 'Extension', 'FileSize', 'Resolution', 'DateTime', 'UsageCount', 'Camera', 'Exists', 'CloudOnly'
    foreach ($number in 1..$kinds.Count) {
      $kind = $kinds[$number - 1]
      Write-Host "フィルターのカテゴリ ${number}: $kind"
      Invoke-Click (Get-Element $texts["FilterCreator_${kind}_ShortTitle"] -Root $window -Type $types::Text)
      $null = Get-Element $texts["FilterCreator_${kind}_Description"] -Root $window -Type $types::Text
      if ($modes[$kind]) { Invoke-Click (Get-Element $texts[$modes[$kind]] -Root $window -Type $types::Text) }
      Start-Sleep -Milliseconds 500
      $addText = $automation::FromHandle($window).FindAll($descendants, [System.Windows.Automation.PropertyCondition]::new($automation::NameProperty, $texts['FilterCreator_AddFilter_Text.Text'])) | Where-Object { $_.Current.ControlType -eq $types::Text -and -not $_.Current.IsOffscreen } | Select-Object -Last 1
      $addButton = Get-Owner $addText $types::Button
      if ($addButton.Current.IsEnabled) { Invoke-Element $addButton }
      Save-Picture "filter-categories-$number" $window
    }
    Invoke-Element (Get-Owner (Get-Element $texts['FilterManager_DeleteConditionButton_Text.Text'] -Root $window -Type $types::Text) $types::Button)
  }

  # カスタムプロパティの追加・名前の重複・削除。次のテーマでも同じ画面になるように、足したものは最後に削除する
  Step 'custom-property-manager-new' {
    $window = Open-Window { Invoke-Menu 'NavMenu_CustomPropertyManager' }
    Invoke-Element (Get-Element 'AddButton' -Root $window -Type $types::Button)
    $null = Get-Element $texts['CustomPropertyManager_NewPropertyName'] -Root $window -Type $types::Text
    Save-Picture 'custom-property-manager-new' $window
    # 名前の入力欄が選ばれた状態なので、そのまま打ち込める
    [System.Windows.Forms.SendKeys]::SendWait('価格')
    $null = Get-Element $texts['CustomPropertyManager_NameDuplicateError'] -Root $window
    Save-Picture 'custom-property-manager-duplicate' $window
    Invoke-Element (Get-Element 'DeletePropertyButton' -Root $window -Type $types::Button)
    $deleteButton = Get-Element $texts['DialogButton_Delete'] -Root $window -Type $types::Button
    Save-Picture 'custom-property-manager-delete' $window
    Invoke-Element $deleteButton
    $null = Wait-For '削除' { -not (Find-Element $texts['CustomPropertyManager_NewPropertyName'] -Root $window -Type $types::Text) }
  }

  # 値をドロップダウンから選ぶプロパティの条件を、キーボードだけで足して検索する
  Step 'main-property-dialog' {
    [System.Windows.Forms.SendKeys]::SendWait('^f')
    $null = Enter-SuggestText 'prop.mediatype'
    [System.Windows.Forms.SendKeys]::SendWait('{DOWN}{ENTER}')
    $null = Get-Element $texts['PropertyComparisonDialog.PrimaryButtonText'] -Root $main -Type $types::Button
    Save-Picture 'main-property-dialog' $main
    # 一覧を開いて次の値（動画）を選び、もう一度 Enter を押して確定する
    foreach ($key in ' ', '{DOWN}', '{ENTER}', '{ENTER}') {
      [System.Windows.Forms.SendKeys]::SendWait($key)
      Start-Sleep -Milliseconds 500
    }
    $null = Wait-For '動画だけの一覧' { (Find-Element 'テスト映像.mp4' -Root $main -Type $types::ListItem) -and -not (Find-Element $image -Root $main -Type $types::ListItem) }
    Save-Picture 'main-property-searched' $main
    Clear-SearchCondition
  }

  # はい・いいえのプロパティも、入力せずに一覧から選ぶ
  Step 'main-property-dialog-boolean' {
    [System.Windows.Forms.SendKeys]::SendWait('^f')
    $null = Enter-SuggestText 'prop.isfavorite'
    [System.Windows.Forms.SendKeys]::SendWait('{DOWN}{ENTER}')
    $null = Get-Element $texts['PropertyComparisonDialog.PrimaryButtonText'] -Root $main -Type $types::Button
    Start-Sleep -Milliseconds 500
    [System.Windows.Forms.SendKeys]::SendWait(' ')
    $null = Get-Element $texts['SearchToken_False'] -Type $types::ListItem
    Save-Picture 'main-property-dialog-boolean' $main
    # 「いいえ」を選んで確定する
    foreach ($key in '{DOWN}', '{ENTER}', '{ENTER}') {
      [System.Windows.Forms.SendKeys]::SendWait($key)
      Start-Sleep -Milliseconds 500
    }
    $null = Wait-For 'お気に入りではないファイルの一覧' { (Find-Element 'テスト映像.mp4' -Root $main -Type $types::ListItem) -and -not (Find-Element $image -Root $main -Type $types::ListItem) }
    Save-Picture 'main-property-searched-boolean' $main
    Clear-SearchCondition
  }

  # 動画に「Windows の既定のアプリ」と外部プログラムを 1 件ずつ足し、外部プログラムを既定にしたところまでを撮る。ほかの画面に影響しないように、最後に消す
  Step 'config-execution' {
    $window = Open-ConfigPage 'Config_Execution_Name'
    $video = $texts['Group_MediaType_Video']
    $saveText = $texts['ExecutionProgramDialog.PrimaryButtonText']
    $addButton = Get-Element ($texts['Execution_AddProgramNameFormat'] -f $video) -Root $window -Type $types::Button
    Invoke-Element $addButton
    Invoke-Element (Get-Element $texts['Execution_WindowsDefaultApp'] -Root $window -Type $types::RadioButton)
    Save-Picture 'config-execution-dialog-windows-default' $window
    Invoke-Element (Get-Element $saveText -Root $window -Type $types::Button)
    $null = Wait-For '追加のダイアログが閉じること' { -not (Find-Element $saveText -Root $window -Type $types::Button) }
    Invoke-Element $addButton
    $saveButton = Get-Element $saveText -Root $window -Type $types::Button
    foreach ($field in @{ Path = 'C:\Program Files\VideoLAN\VLC\vlc.exe'; Name = 'VLC' }.GetEnumerator()) {
      $box = Get-Element $texts["ExecutionProgramDialog_$($field.Key).Header"] -Root $window -Type $types::Edit
      $box.GetCurrentPattern([System.Windows.Automation.ValuePattern]::Pattern).SetValue($field.Value)
    }
    Save-Picture 'config-execution-dialog' $window
    Invoke-Element (Get-Element $texts['ExecutionProgramDialog_DetailsHeader.Text'] -Root $window -Type $types::Button)
    Invoke-Element (Get-Element 'VLC' -Root $window -Type $types::Button)
    Save-Picture 'config-execution-dialog-details' $window
    Invoke-Element $saveButton
    Invoke-Element (Get-Element ($texts['Execution_DefaultOpenMethodNameFormat'] -f $video) -Root $window -Type $types::ComboBox)
    Invoke-Element (Get-Element 'VLC' -Type $types::ListItem)
    Save-Picture 'config-execution' $window
    $removeText = $texts['Execution_RemoveProgram.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name']
    foreach ($number in 1..2) {
      Invoke-Element (Get-Element $removeText -Root $window -Type $types::Button)
      Start-Sleep -Milliseconds 500
    }
  }

  # UI の設定の「動画の再生」はページの下のほうにあるため、選択欄が見えるところまで送る
  Step 'config-video-playback' {
    $window = Open-ConfigPage 'Config_Ui_Name'
    # Find-Element は見えている部品だけを返すため、送り終えるまでは使えない
    $combo = Wait-For '再生が終わったときの選択欄' { $automation::FromHandle($window).FindFirst($descendants, [System.Windows.Automation.AndCondition]::new(
      [System.Windows.Automation.PropertyCondition]::new($automation::NameProperty, $texts['UiConfigPage_VideoEndActionLabel.Text']),
      [System.Windows.Automation.PropertyCondition]::new($automation::ControlTypeProperty, $types::ComboBox))) }
    $scrolls = $automation::FromHandle($window).FindAll($descendants, [System.Windows.Automation.PropertyCondition]::new($automation::IsScrollPatternAvailableProperty, $true)) |
      ForEach-Object { $_.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern) } | Where-Object { $_.Current.VerticallyScrollable }
    foreach ($percent in 1..20 | ForEach-Object { $_ * 5 }) {
      foreach ($scroll in $scrolls) { $scroll.SetScrollPercent([System.Windows.Automation.ScrollPattern]::NoScroll, $percent) }
      Start-Sleep -Milliseconds 200
      if (-not $combo.Current.IsOffscreen -and $combo.Current.BoundingRectangle.Bottom -lt [Native]::Bounds($window).Bottom - 200) { break }
    }
    Save-Picture 'config-video-playback' $window
    Invoke-Element $combo
    $null = Get-Element $texts['Config_Ui_VideoEndAction_LoopSearchResults'] -Type $types::ListItem
    Save-Picture 'config-video-playback-options' $window
  }

  # 設定は、左の一覧にあるページをすべて撮る
  Step 'config' {
    $window = Open-Window { Invoke-Menu 'NavMenu_Config' }
    $pages = (Get-Element 'SettingsNavView' -Root $window).FindAll($descendants, [System.Windows.Automation.PropertyCondition]::new($automation::ControlTypeProperty, $types::ListItem))
    foreach ($number in 1..$pages.Count) {
      Write-Host "設定のページ ${number}: $($pages[$number - 1].Current.Name)"
      Invoke-Click $pages[$number - 1]
      Save-Picture "config-$number" $window
      # 閲覧履歴の設定はページの下にあり、開いただけでは見えない（Find-Element は見えている部品だけを返すため使えない）
      $maintenanceButton = $automation::FromHandle($window).FindFirst($descendants, [System.Windows.Automation.AndCondition]::new(
        [System.Windows.Automation.PropertyCondition]::new($automation::NameProperty, $texts['UiConfigPage_OpenMaintenanceButton.Content']),
        [System.Windows.Automation.PropertyCondition]::new($automation::ControlTypeProperty, $types::Button)))
      if ($maintenanceButton) {
        foreach ($area in $automation::FromHandle($window).FindAll($descendants, [System.Windows.Automation.PropertyCondition]::new($automation::IsScrollPatternAvailableProperty, $true))) {
          $scroll = $area.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern)
          if ($scroll.Current.VerticallyScrollable) { $scroll.SetScrollPercent([System.Windows.Automation.ScrollPattern]::NoScroll, 100) }
        }
        Save-Picture 'config-view-history' $window
        # メンテナンス画面が、閲覧履歴のタブを選んだ状態で開く
        $maintenance = Open-Window { Invoke-Element $maintenanceButton }
        Invoke-Element (Get-Element $texts['Maintenance_ClearViewHistoryButton.Content'] -Root $maintenance -Type $types::Button)
        $cancelButton = Get-Element $texts['DialogButton_Cancel'] -Root $maintenance -Type $types::Button
        Save-Picture 'config-view-history-clear' $maintenance
        Invoke-Element $cancelButton
        Close-Window $maintenance
      }
    }
  }

  Step 'main-narrow' {
    $null = [Native]::MoveWindow($main, 200, 60, 900, 700, $true)
    Save-Picture 'main-narrow' $main
  }

  Step 'main-narrow-calendar' {
    # 狭いままではタブが隠れていて選べない
    $null = [Native]::MoveWindow($main, 200, 60, 1440, 900, $true)
    Select-Tab 'カレンダー'
    Invoke-Element (Get-Element $texts['Calendar_DisplayMode_Month'] -Root $main -Type $types::ListItem)
    $null = [Native]::MoveWindow($main, 200, 60, 900, 700, $true)
    Save-Picture 'main-narrow-calendar' $main
    Invoke-Element (Get-Element $texts['Calendar_DisplayMode_Year'] -Root $main -Type $types::ListItem)
    Save-Picture 'main-narrow-calendar-year' $main
    # 月のカードが収まらないときは、端までスクロールしてから次の年に移る
    $cards = Get-Element 'MonthCards' -Root $main
    Invoke-Wheel $cards -1
    Save-Picture 'main-narrow-calendar-year-scrolled' $main
    $null = Get-Element '2026年' -Root $main
    $null = Wait-For '2027年' { Invoke-Wheel $cards -1; Start-Sleep -Milliseconds 500; Find-Element '2027年' -Root $main }
    $null = Wait-For '2026年' { Invoke-Wheel $cards 1; Start-Sleep -Milliseconds 500; Find-Element '2026年' -Root $main }
    Invoke-Element (Get-Element $texts['Calendar_DisplayMode_Month'] -Root $main -Type $types::ListItem)
    # 日付の基準を、一覧の最後（閲覧日時）に変える
    $basis = Get-Element 'DateBasisComboBox' -Root $main
    Invoke-Element $basis
    Save-Picture 'main-narrow-calendar-basis' $main
    Invoke-Element (Wait-For '日付の基準' {
      $basis.FindAll($descendants, [System.Windows.Automation.PropertyCondition]::new($automation::ControlTypeProperty, $types::ListItem)) | Select-Object -Last 1
    })
    Save-Picture 'main-narrow-calendar-viewed' $main
    Invoke-Element (Get-Element $texts['Calendar_TodayButton.Content'] -Root $main -Type $types::Button)
    Save-Picture 'main-narrow-calendar-today' $main
  }

  # 表示メニューから「表示する項目」の設定を開き、場所ごとに項目を変えて、画面にすぐ反映されることを確かめる。設定は、次に起動する前に書き直される
  # 動画のサムネイルに乗せると、サムネイルと同じ角丸の中で再生される。境目に乗せると、線が太くなる
  Step 'main-hover' {
    $item = Get-Element 'テスト映像.mp4' -Root $main -Type $types::ListItem
    # 部品の操作だけで進めてきたウィンドウは、マウスの動きを受け取らないことがあるため、先に別のカードを 1 回クリックする
    Invoke-Click (Get-Element $image -Root $main -Type $types::ListItem)
    $box = $item.Current.BoundingRectangle
    [Native]::Hover($box.X + $box.Width / 2, $box.Y + $box.Height / 3)
    Start-Sleep -Seconds 2
    Save-Picture 'main-hover-video' $main -KeepCursor
    # 再生したまま、サムネイルの下の項目へ動かす。動画は止まり、ツールチップだけが出る
    [Native]::Hover($box.X + $box.Width / 2, $box.Bottom - 16)
    Start-Sleep -Seconds 2
    Save-Picture 'main-hover-info' $main -KeepCursor
    $box = (Get-Element 'RepositoryOptionsButton' -Root $main).Current.BoundingRectangle
    $splitter = $automation::FromHandle($main).FindAll($descendants, [System.Windows.Automation.PropertyCondition]::new($automation::ClassNameProperty, 'GridSplitter')) |
      Where-Object { $_.Current.BoundingRectangle.X -ge $box.Right } | Sort-Object { $_.Current.BoundingRectangle.X } | Select-Object -First 1
    if (-not $splitter) { throw '左ペインの境目が見つかりません。' }
    $box = $splitter.Current.BoundingRectangle
    [Native]::Hover($box.X + $box.Width / 2, $box.Y + $box.Height / 2)
    Start-Sleep -Milliseconds 500
    Save-Picture 'main-hover-splitter' $main -KeepCursor
  }

  Step 'main-display-items' {
    $name = '[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name'
    $null = [Native]::MoveWindow($main, 200, 60, 1440, 900, $true)
    Select-Tab 'グリッド'
    # 左ペインのフォルダにも同じ名前のボタンがあるため、いちばん後ろにあるステータスバーのものを選ぶ
    Invoke-Click (Wait-For 'ステータスバーの表示オプション' {
      $automation::FromHandle($main).FindAll($descendants, [System.Windows.Automation.AndCondition]::new(
        [System.Windows.Automation.PropertyCondition]::new($automation::NameProperty, $texts["StatusBar_DisplayOptions.$name"]),
        [System.Windows.Automation.PropertyCondition]::new($automation::ControlTypeProperty, $types::Button))) | Select-Object -Last 1
    })
    $menuItem = Get-Element $texts['StatusBar_DisplayItemsMenuItem.Text'] -Type $types::MenuItem
    Save-Picture 'main-display-options-menu' $main
    $window = Open-Window { Invoke-Element $menuItem }
    $addItem = { param([string]$Key) Invoke-Element (Get-Element ($texts['DisplayItems_AddFormat'] -f $texts[$Key]) -Root $window -Type $types::Button) }
    $removeItem = { param([string]$Key) Invoke-Element (Get-Element ($texts['DisplayItems_RemoveFormat'] -f $texts[$Key]) -Root $window -Type $types::Button) }
    # カスタムプロパティは「追加できる項目」の最後に並ぶため、いちばん下までスクロールしてから足し、先頭に戻す
    $addProperty = {
      param([string]$Name, [string]$VisibleKey)
      $scroll = (Get-Owner (Get-Element ($texts['DisplayItems_AddFormat'] -f $texts[$VisibleKey]) -Root $window -Type $types::Button) $types::List).GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern)
      Invoke-Element (Wait-For $Name {
        $scroll.SetScrollPercent([System.Windows.Automation.ScrollPattern]::NoScroll, 100)
        Find-Element ($texts['DisplayItems_AddFormat'] -f $Name) -Root $window -Type $types::Button
      })
      $scroll.SetScrollPercent([System.Windows.Automation.ScrollPattern]::NoScroll, 0)
    }
    # 項目の行にある部品。足した直後の行はまだ画面にないことがあるため、その行の「外す」ボタンが出るのを待ってから探す
    $getPart = {
      param([string]$Key, [string]$Name)
      $row = Get-Owner (Get-Element ($texts['DisplayItems_RemoveFormat'] -f $texts[$Key]) -Root $window -Type $types::Button) $types::ListItem
      $row.FindFirst($descendants, [System.Windows.Automation.PropertyCondition]::new($automation::NameProperty, $Name))
    }

    Invoke-Element (Get-Element $texts['DisplayItems_Overlay_Name'] -Root $window -Type $types::ListItem)
    & $addItem 'SearchProperty_Rate'
    & $addItem 'SearchProperty_IsFavorite'
    $corner = & $getPart 'SearchProperty_Rate' $texts["DisplayItems_CornerComboBox.$name"]
    Invoke-Element $corner
    Save-Picture 'config-display-items-overlay' $window
    Invoke-Element ($corner.FindAll($descendants, [System.Windows.Automation.PropertyCondition]::new($automation::NameProperty, $texts['DisplayItems_Corner_BottomLeft'])) | Select-Object -Last 1)

    Invoke-Element (Get-Element $texts['DisplayItems_Info_Name'] -Root $window -Type $types::ListItem)
    & $addItem 'Details_Property_FileSize'
    & $addItem 'SearchProperty_Duration'
    (& $getPart 'SearchProperty_Duration' $texts['DisplayItems_JoinPreviousButton.Content']).GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Toggle()
    & $addItem 'SearchToken_Kind_Tag'
    & $addProperty '価格' 'Details_Property_UsageCount'
    Save-Picture 'config-display-items-info' $window

    Invoke-Element (Get-Element $texts['DisplayItems_DetailPane_Name'] -Root $window -Type $types::ListItem)
    & $addItem 'SearchProperty_Duration'
    # 評価を動かしても、お気に入りのボタンは評価の横に付いていく
    Invoke-Element (& $getPart 'SearchProperty_Rate' $texts["DisplayItems_MoveUp.$name"])
    & $removeItem 'DisplayItem_FilePath'
    & $removeItem 'Details_Property_CreationTime'
    # いちばん下に固定したタグを外すと、右の詳細ペインの下の欄がなくなる
    $list = Get-Owner (Get-Element ($texts['DisplayItems_RemoveFormat'] -f $texts['DisplayItem_FileName']) -Root $window -Type $types::Button) $types::List
    # 外した直後は一覧の長さがまだ変わっていて、いちばん下まで届かないことがあるため、見えるまで送り直す
    $null = Wait-For '一覧のいちばん下のタグ' {
      $list.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern).SetScrollPercent([System.Windows.Automation.ScrollPattern]::NoScroll, 100)
      Find-Element ($texts['DisplayItems_RemoveFormat'] -f $texts['SearchToken_Kind_Tag']) -Root $window -Type $types::Button
    }
    Save-Picture 'config-display-items-detail' $window
    & $removeItem 'SearchToken_Kind_Tag'

    Invoke-Element (Get-Element $texts['DisplayItems_ToolTip_Name'] -Root $window -Type $types::ListItem)
    & $addItem 'SearchProperty_Rate'
    & $addItem 'Details_Property_FileSize'
    & $addItem 'SearchToken_Kind_Tag'
    Invoke-Element (& $getPart 'SearchProperty_Rate' $texts["DisplayItems_MoveUp.$name"])
    & $addProperty '価格' 'Details_Property_UsageCount'
    & $addProperty '用途' 'Details_Property_UsageCount'
    Save-Picture 'config-display-items-tooltip' $window

    # ステータスバーには、上の項目から順に左から並ぶ
    Invoke-Element (Get-Element $texts['DisplayItems_StatusBar_Name'] -Root $window -Type $types::ListItem)
    & $addItem 'SearchProperty_Rate'
    Invoke-Element (& $getPart 'SearchProperty_Rate' $texts["DisplayItems_MoveUp.$name"])
    & $addProperty '価格' 'Details_Property_UsageCount'
    Save-Picture 'config-display-items-statusbar' $window
    Close-Window $window

    Invoke-Element (Get-Element 'テスト映像.mp4' -Root $main -Type $types::ListItem)
    Save-Picture 'main-display-items' $main
  }

  # ツールチップの項目は、どの表示でも同じ。上で選んだものが、グリッド・リスト・詳細に出ることを確かめる
  Step 'main-tooltip' {
    Select-Tab 'グリッド'
    # 部品の操作だけで進めてきたウィンドウは、マウスの動きを受け取らないことがあるため、先に 1 回クリックする
    $item = Get-Element $image -Root $main -Type $types::ListItem
    Invoke-Click $item
    $box = $item.Current.BoundingRectangle
    Save-ToolTip 'main-tooltip-grid' ($box.X + $box.Width / 2) ($box.Bottom - 16)

    # 文字のない行の上端でも出る。お気に入りのボタンの上では、ボタンの説明に変わる
    Select-Tab 'リスト'
    $row = Get-Element $image -Root $main -Type $types::ListItem
    $box = $row.Current.BoundingRectangle
    Save-ToolTip 'main-tooltip-list' ($box.X + $box.Width / 2) ($box.Y + 4)
    $box = $row.FindFirst($descendants, [System.Windows.Automation.PropertyCondition]::new($automation::NameProperty, $texts['Favorite_Remove'])).Current.BoundingRectangle
    Save-ToolTip 'main-tooltip-list-favorite' ($box.X + $box.Width / 2) ($box.Y + $box.Height / 2)

    Select-Tab '詳細'
    $item = Get-Element $image -Root $main -Type $types::ListItem
    Invoke-Element $item
    $box = $item.Current.BoundingRectangle
    Save-ToolTip 'main-tooltip-detail' ($box.X + $box.Width / 2) ($box.Y + $box.Height / 2)
  }

  # 詳細の下の一覧でホイールを回すと、選んだファイルはそのままで、一覧だけが横に動く。← → では、選んだファイルの隣に移り、一覧もそこへ戻る
  Step 'main-detail-strip-wheel' {
    $waitSelected = { param([string]$File)
      $null = Wait-For "「$File」が選ばれること" {
        $item = Find-Element $File -Root $main -Type $types::ListItem
        $item -and $item.GetCurrentPattern([System.Windows.Automation.SelectionItemPattern]::Pattern).Current.IsSelected
      }
    }
    Select-Tab '詳細'
    Invoke-Click (Get-Element $image -Root $main -Type $types::ListItem)
    & $waitSelected $image
    # 選んだファイルを中央へ動かし終えるのを待つ
    Start-Sleep -Milliseconds 600
    $strip = Get-Element 'List' -Root $main
    $scroll = $strip.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern)
    $before = $scroll.Current.HorizontalScrollPercent
    Invoke-Wheel $strip -3
    $null = Wait-For '一覧が右へ動くこと' { $scroll.Current.HorizontalScrollPercent -gt $before }
    Save-Picture 'main-detail-strip-wheel' $main
    [System.Windows.Forms.SendKeys]::SendWait('{RIGHT}')
    & $waitSelected 'ロゴ（背景が透明）.png'
    [System.Windows.Forms.SendKeys]::SendWait('{LEFT}')
    & $waitSelected $image
  }

  # 詳細で、アーカイブの「ページの情報」を出す。狭いウィンドウでも画像が見え、ほかの種類のファイルでは情報もボタンも出さず、アーカイブに戻るとまた出す
  Step 'main-detail-page-info' {
    $name = $texts['MediaPreview_PageInfo.[using:Microsoft.UI.Xaml.Automation]AutomationProperties.Name']
    Select-Tab '詳細'
    Invoke-Click (Get-Element $image -Root $main -Type $types::ListItem)
    # 一覧の先頭のアーカイブまで戻る
    $null = Wait-For 'アーカイブ' {
      [System.Windows.Forms.SendKeys]::SendWait('{LEFT}')
      Start-Sleep -Milliseconds 700
      Find-Element $name -Root $main -Type $types::Button
    }
    $toggle = (Get-Element $name -Root $main -Type $types::Button).GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern)
    try {
      $toggle.Toggle()
      $null = Get-Element '1.jpg' -Root $main
      Save-Picture 'main-detail-page-info' $main
      $null = [Native]::MoveWindow($main, 200, 60, 900, 700, $true)
      Save-Picture 'main-detail-page-info-narrow' $main
      $null = [Native]::MoveWindow($main, 200, 60, 1440, 900, $true)
      [System.Windows.Forms.SendKeys]::SendWait('{RIGHT}')
      $null = Wait-For 'PDF では情報もボタンも出ないこと' { -not (Find-Element '1.jpg' -Root $main) -and -not (Find-Element $name -Root $main -Type $types::Button) }
      $null = Get-Element '1 / 3' -Root $main
      Save-Picture 'main-detail-page-info-pdf' $main
      [System.Windows.Forms.SendKeys]::SendWait('{LEFT}')
      $null = Get-Element '1.jpg' -Root $main
    } finally {
      $null = [Native]::MoveWindow($main, 200, 60, 1440, 900, $true)
      if ($toggle.Current.ToggleState -eq 'On') { $toggle.Toggle() }
    }
  }

  Stop-App

  # 外部プログラムを登録したときの右クリックメニュー。ほかの画面の設定に影響しないように、登録のある設定で起動し直して撮る
  $start = {
    Invoke-Prepare programs $Work $theme
    Start-App
  }
  Step 'main-context-menu-programs' {
    Select-Tab 'グリッド'
    & $openSubMenu 'テスト映像.mp4' 'Viewer_ContextOpen' 'mpv'
    Save-Picture 'main-context-menu-open' $main
    & $openSubMenu 'テスト映像.mp4' 'Viewer_ContextPlayFromThumbnail' 'mpv'
    Save-Picture 'main-context-menu-thumbnail-time' $main
    # 1 件だけ登録した種類の「開く」は、サブメニューにならない
    & $openSubMenu '説明書.pdf' 'Viewer_ContextShowFromThumbnailPage' 'SumatraPDF'
    Save-Picture 'main-context-menu-thumbnail-page' $main
  }
  Stop-App

  # 登録したフィルターの一覧。検索バーのボタンから開いた一覧と、左ペインの一覧のどちらでも、キーボードだけで選べる
  $start = {
    Invoke-Prepare filters $Work $theme
    Start-App
  }
  Step 'main-filters' {
    Select-Tab 'グリッド'
    $getFilter = { param([string]$Name, [IntPtr]$Root = [IntPtr]::Zero) Get-Element $Name -Root $Root -Type $types::Button }
    $waitToggle = { param([System.Windows.Automation.AutomationElement]$Filter, [string]$State)
      $null = Wait-For "フィルターの切り替え（$State）" { $Filter.GetCurrentPattern([System.Windows.Automation.TogglePattern]::Pattern).Current.ToggleState -eq $State }
    }
    Invoke-Element (Get-Element $texts['Filter_CompactButtonLabel.Text'] -Root $main -Type $types::Text)
    $first = & $getFilter '高評価の画像'
    $first.SetFocus()
    [System.Windows.Forms.SendKeys]::SendWait(' ')
    & $waitToggle $first 'On'
    [System.Windows.Forms.SendKeys]::SendWait('{DOWN}{ENTER}')
    $second = & $getFilter '一覧やボタンで長い名前がどこで省略されるかを確かめるためのフィルター'
    & $waitToggle $second 'On'
    # 一覧を開いている間は、選んでもツールバーが下の行に移らず、一覧がボタンの下に付いたままになる
    Save-Picture 'main-filters-menu' $main
    [System.Windows.Forms.SendKeys]::SendWait('{UP} ')
    & $waitToggle $first 'Off'
    Save-Picture 'main-filters-menu-long-name' $main
    [System.Windows.Forms.SendKeys]::SendWait(' ')
    & $waitToggle $first 'On'
    # 続けて下の矢印キーを押すと、見えていない行までスクロールする
    [System.Windows.Forms.SendKeys]::SendWait('{DOWN 11}')
    $null = & $getFilter '見本のフィルター 09'
    Save-Picture 'main-filters-menu-end' $main
    [System.Windows.Forms.SendKeys]::SendWait('{ESC}')
    $null = Wait-For '一覧が閉じること' { -not (Find-Element '高評価の画像' -Type $types::Button) }

    # 左ペインで開くと、選んだものがそのまま選ばれている
    Invoke-Click (Get-LeftPaneIcon 'Filter_Header.Text')
    $first = & $getFilter '高評価の画像' $main
    & $waitToggle $first 'On'
    Save-Picture 'main-filters-multiple' $main
    # 1 件だけにすると、検索バーのボタンには件数の代わりに名前が出る
    Invoke-Click $first
    & $waitToggle $first 'Off'
    Save-Picture 'main-filters-long-name' $main
    Invoke-Click (& $getFilter '一覧やボタンで長い名前がどこで省略されるかを確かめるためのフィルター' $main)
    Invoke-Click $first
    & $waitToggle $first 'On'
    $box = (Get-Element "$($texts['Filter_CompactButtonLabel.Text']) 高評価の画像" -Root $main -Type $types::Button).Current.BoundingRectangle
    Save-ToolTip 'main-filters-tooltip' ($box.X + $box.Width / 2) ($box.Y + $box.Height / 2)
  }
  Stop-App
}

# ほかの画面に写らないように、「履歴」のファイルは最後に足す。下までスクロールすると続きが読み込まれ、最も古い「海.png」まで見える
$start = {
  Invoke-Prepare history $Work
  Invoke-Prepare state $Work $theme
  Start-App
}
Step 'main-history-more' {
  Select-Tab '履歴'
  $listItem = [System.Windows.Automation.PropertyCondition]::new($automation::ControlTypeProperty, $types::ListItem)
  $row = Wait-For '履歴の先頭' { $automation::FromHandle($main).FindAll($descendants, $listItem) | Where-Object { $_.Current.Name -like '履歴0600.jpg *' } | Select-Object -First 1 }
  $list = [System.Windows.Automation.TreeWalker]::ControlViewWalker.GetParent($row)
  $scroll = $list.GetCurrentPattern([System.Windows.Automation.ScrollPattern]::Pattern)
  $null = Wait-For '履歴の末尾' {
    $scroll.SetScrollPercent([System.Windows.Automation.ScrollPattern]::NoScroll, 100)
    Start-Sleep -Milliseconds 500
    $list.FindAll($descendants, $listItem) | Where-Object { $_.Current.Name -like '海.png *' -and -not $_.Current.IsOffscreen } | Select-Object -First 1
  }
  Save-Picture 'main-history-more' $main
}
# 統合すると、元のタグが消え、統合先のタグが選ばれて、エイリアスに元の名前が加わっている。タグが減るため最後に撮る
Step 'tag-manager-merged' {
  $window = Open-Window { Invoke-Menu 'NavMenu_TagManager' }
  & $openTagMerge
  & $selectMergeTarget
  Invoke-Element (Get-Element $texts['TagMergeDialog.PrimaryButtonText'] -Root $window -Type $types::Button)
  $null = Wait-For 'ダイアログが閉じること' { -not (Find-Element $texts['TagMergeDialog.PrimaryButtonText'] -Root $window -Type $types::Button) }
  $null = Wait-For 'タグ「猫」の件数が 4 件になること' {
    $item = & $findTagItem '猫'
    if ($item) { $item.FindFirst($descendants, [System.Windows.Automation.PropertyCondition]::new($automation::NameProperty, '4')) }
  }
  Save-Picture 'tag-manager-merged' $window
}
# 値の入ったプロパティを削除するときは、値の入ったファイルの件数を示して確認する。すべて削除すると、最初の 1 つを作る案内に変わる
Step 'custom-property-manager-empty' {
  $window = Open-Window { Invoke-Menu 'NavMenu_CustomPropertyManager' }
  foreach ($number in 1..5) {
    Invoke-Element (Get-Element 'DeletePropertyButton' -Root $window -Type $types::Button)
    $deleteButton = Get-Element $texts['DialogButton_Delete'] -Root $window -Type $types::Button
    if ($number -eq 1) { Save-Picture 'custom-property-manager-delete-used' $window }
    Invoke-Element $deleteButton
    $null = Wait-For '確認のダイアログが閉じること' { -not (Find-Element $texts['DialogButton_Delete'] -Root $window -Type $types::Button) }
  }
  $null = Get-Element $texts['CustomPropertyManager_EmptyTitle.Text'] -Root $window
  Save-Picture 'custom-property-manager-empty' $window
}
Stop-App

# データの保存先が変わったときの起動。前の保存先にサムネイルが残っていると、起動中の画面で、どちらを使うかを選ぶまで進まない
# アプリの設定に残るパスと比べられるように、区切り文字を揃える
$current = [IO.Path]::GetFullPath($data)
$previous = [IO.Path]::GetFullPath((Join-Path $Work '前の保存先'))
$choices = @{ light = 'PrimaryButtonText', $current; dark = 'SecondaryButtonText', $previous }
foreach ($theme in $Themes) {
  try {
    $button, $chosen = $choices[$theme]
    $start = {
      # 前に撮った画面によって、開くタブが変わらないようにする
      Invoke-Prepare state $Work $theme
      Invoke-Prepare moved $Work $theme
      Start-App {
        $element = Wait-For 'サムネイルの場所を選ぶボタン' { Find-Element $texts["ThumbnailFolderDialog.$button"] -Type $types::Button } 60
        Save-Picture 'thumbnail-folder-dialog' ([Native]::Windows($script:app.Id)[0])
        Invoke-Element $element
      }
    }
    # 前の保存先を選んだときは、日本語のフォルダーに置いたサムネイルが表示されることも確かめる
    Step 'main-thumbnail-folder-chosen' { Save-Picture 'main-thumbnail-folder-chosen' $main }
    if (-not $start) {
      Stop-App
      $folder = (Get-Content (Join-Path $data 'MediaDeck.config') -Raw -Encoding UTF8 | ConvertFrom-Json).PathConfig.ThumbnailFolderPath
      if ($folder -ne (Join-Path $chosen 'thumbs')) { throw "選んだ場所になっていません: $folder" }
    }

    # 前の保存先にサムネイルが残っていなければ、確認せずに今の保存先に合わせて、通知だけを出す
    $start = {
      Invoke-Prepare state $Work $theme
      Invoke-Prepare moved $Work $theme
      Remove-Item $previous -Recurse
      Start-App
    }
    Step 'main-thumbnail-folder-followed' {
      $null = Wait-For '場所を変えたことの通知' { $automation::FromHandle($main).FindAll($descendants, [System.Windows.Automation.Condition]::TrueCondition) | Where-Object { $_.Current.Name -like "*$(Join-Path $current 'thumbs')*" } | Select-Object -First 1 }
      Save-Picture 'main-thumbnail-folder-followed' $main
    }
    Stop-App
  } catch {
    $failures.Add("$theme-thumbnail-folder: $_")
    Write-Host "::error::$theme-thumbnail-folder: $_"
    if (-not $script:app.HasExited) { $script:app.Kill() }
  }
}

# クラウドのみのファイル。1 つは中身のあるうちに取り込み、残りは中身をなくしてから取り込む
$cloud = Join-Path $Work 'クラウド'
function Initialize-CloudFile {
  foreach ($count in 1, 3) {
    Invoke-Prepare cloud $Work $theme $count
    if ($count -eq 3) {
      Get-ChildItem $cloud | ForEach-Object { $_.CreationTime = $_.LastWriteTime = $_.LastAccessTime = '2026-01-15 09:30:00' }
      [Native]::MakeCloudOnly($cloud)
      Get-ChildItem $cloud | ForEach-Object { Write-Host "クラウドのみのファイル: $($_.Name)（属性 0x$('{0:X}' -f [int]$_.Attributes)）" }
    }
    Start-App
    Invoke-Prepare cloud-wait $Work $count
    Stop-App
  }
}
foreach ($theme in $Themes) {
  try {
    $start = {
      if (-not (Test-Path $cloud)) { Initialize-CloudFile }
      Invoke-Prepare cloud $Work $theme
      Start-App
    }
    Step 'main-cloud-only' {
      $unread = 'まだ読み込んでいない写真.png'
      $download = $texts['Details_CloudOnly_Download.Content']
      Select-Tab 'クラウド'
      Invoke-Element (Get-Element '読み込み済みの写真.jpg' -Root $main -Type $types::ListItem)
      $null = Get-Element $download -Root $main -Type $types::Button
      Save-Picture 'main-cloud-only-read' $main
      Invoke-Element (Get-Element $unread -Root $main -Type $types::ListItem)
      $null = Get-Element $texts['Details_CloudOnly_Unread'] -Root $main
      Save-Picture 'main-cloud-only' $main
      Select-Tab 'クラウドのリスト'
      Invoke-Element (Get-Element $unread -Root $main -Type $types::ListItem)
      Save-Picture 'main-cloud-only-list' $main
      # ダウンロードに応じるアプリがないため、失敗したときの表示になる
      Invoke-Element (Get-Element $download -Root $main -Type $types::Button)
      $failed = $texts['Details_CloudOnly_DownloadFailedFormat'] -replace '\{0\}', '*'
      $null = Wait-For 'ダウンロードできなかったことの表示' { $automation::FromHandle($main).FindAll($descendants, [System.Windows.Automation.PropertyCondition]::new($automation::ControlTypeProperty, $types::Text)) | Where-Object { $_.Current.Name -like $failed } | Select-Object -First 1 }
      Save-Picture 'main-cloud-only-failed' $main
      Select-Tab 'クラウドの詳細'
      Invoke-Element (Get-Element '読み込み済みの写真.jpg' -Root $main -Type $types::ListItem)
      Save-Picture 'main-cloud-only-detail' $main
    }
    Stop-App
  } catch {
    $failures.Add("$theme-cloud-only: $_")
    Write-Host "::error::$theme-cloud-only: $_"
    if (-not $script:app.HasExited) { $script:app.Kill() }
  }
}

Get-ChildItem $data -Recurse -Filter '*.log' | ForEach-Object { Select-String -Path $_.FullName -Pattern 'EROR|FATL' } | Select-Object -First 30 | ForEach-Object { Write-Host "アプリのログ: $($_.Line)" }
if ($failures.Count) {
  Write-Host "撮れなかった画面: $($failures.Count) 件"
  $failures | ForEach-Object { Write-Host "- $_" }
  exit 1
}
