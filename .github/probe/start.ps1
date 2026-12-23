param([string]$Name, [string]$Exe, [int]$Tabs = 0)
$ErrorActionPreference = 'Continue'
Add-Type -AssemblyName System.Windows.Forms, System.Drawing
Add-Type @"
using System; using System.Runtime.InteropServices;
[StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] public struct DEVMODE {
[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName; public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra; public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput; public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
[MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName; public short dmLogPixels; public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
public int a, b, c, d, e, f, g, h; }
public struct RECT { public int L, T, R, B; }
public static class W {
[DllImport("user32.dll")] public static extern bool MoveWindow(IntPtr h, int x, int y, int w, int t, bool r);
[DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
[DllImport("user32.dll", CharSet = CharSet.Unicode, EntryPoint = "FindWindowW")] public static extern IntPtr FindWindow(IntPtr c, string t);
[DllImport("user32.dll", EntryPoint = "PostMessageW")] public static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int EnumDisplaySettingsW(string name, int mode, ref DEVMODE dm);
[DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsW(ref DEVMODE dm, int flags);
public static int Set(int w, int h) { var dm = new DEVMODE(); dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE)); EnumDisplaySettingsW(null, -1, ref dm); dm.dmPelsWidth = w; dm.dmPelsHeight = h; dm.dmFields = 0x180000; return ChangeDisplaySettingsW(ref dm, 0); }
}
"@
function Say($t) { Write-Host "RESULT $Name $t" }
function Rect { $h = [W]::FindWindow([IntPtr]::Zero, 'MediaDeck'); $r = New-Object RECT; $null = [W]::GetWindowRect($h, [ref]$r); "$($r.R - $r.L)x$($r.B - $r.T)" }
function Shot($tag) {
  $m = [System.Windows.Forms.SystemInformation]::PrimaryMonitorSize
  $bmp = New-Object System.Drawing.Bitmap $m.Width, $m.Height
  [System.Drawing.Graphics]::FromImage($bmp).CopyFromScreen(0, 0, 0, 0, $bmp.Size)
  $f = Join-Path $env:RUNNER_TEMP "$tag.jpg"
  $codec = [System.Drawing.Imaging.ImageCodecInfo]::GetImageEncoders() | Where-Object MimeType -eq 'image/jpeg'
  $q = New-Object System.Drawing.Imaging.EncoderParameters 1; $q.Param[0] = New-Object System.Drawing.Imaging.EncoderParameter ([System.Drawing.Imaging.Encoder]::Quality), ([long]50)
  $bmp.Save($f, $codec, $q)
  $s = [Convert]::ToBase64String([IO.File]::ReadAllBytes($f))
  for ($i = 0; $i -lt $s.Length; $i += 4000) { Write-Host "SHOT $Name-$tag $($s.Substring($i, [Math]::Min(4000, $s.Length - $i)))" }
}
$script:modules = $false
# 起動して 12 秒待つ。動いていれば、必要に応じて幅を変えてから普通に閉じる
function Run($tag, $base, $newWidth, $shot) {
  $p = Start-Process -FilePath $Exe -ArgumentList '--base', $base -PassThru; $null = $p.Handle
  $sw = [Diagnostics.Stopwatch]::StartNew(); $x = $p.WaitForExit(12000)
  if ($x) { Say "$tag crashed=True ms=$($sw.ElapsedMilliseconds) code=0x$('{0:X8}' -f $p.ExitCode)"; return }
  if (-not $script:modules) {
    $script:modules = $true; $p.Refresh()
    $p.Modules | Where-Object ModuleName -in 'Microsoft.UI.Xaml.dll', 'Microsoft.ui.xaml.controls.dll' | ForEach-Object { Say "module $($_.FileName) $($_.FileVersionInfo.FileVersion)" }
  }
  $fm = [W]::FindWindow([IntPtr]::Zero, 'Folder Manager'); if ($fm -ne [IntPtr]::Zero) { $null = [W]::PostMessage($fm, 0x10, [IntPtr]::Zero, [IntPtr]::Zero); Start-Sleep 2 }
  $size = Rect; if ($shot) { Shot $tag }
  $h = [W]::FindWindow([IntPtr]::Zero, 'MediaDeck'); $after = ''
  if ($tag -eq 'normal' -and $Tabs) { $null = [W]::SetForegroundWindow($h); Start-Sleep 1; for ($i = 0; $i -lt $Tabs; $i++) { [System.Windows.Forms.SendKeys]::SendWait('^t'); Start-Sleep 2 }; Shot 'tabs' }
  if ($newWidth) { $null = [W]::MoveWindow($h, 60, 3, $newWidth, 700, $true); Start-Sleep 3; $after = " resizedTo=$(Rect)" }
  $alive = -not $p.HasExited
  $null = [W]::PostMessage($h, 0x10, [IntPtr]::Zero, [IntPtr]::Zero); $c = $p.WaitForExit(20000)
  Say "$tag crashed=$(-not $alive) window=$size$after closed=$c code=$(if ($c) { $p.ExitCode })"
  if (-not $c) { $p.Kill() }
}
Say "os=$((Get-CimInstance Win32_OperatingSystem).Caption) $([Environment]::OSVersion.Version)"
Get-AppxPackage *WindowsAppRuntime* | ForEach-Object { Say "runtime $($_.Name) $($_.Version) $($_.Architecture)" }
$t = $env:RUNNER_TEMP
$null = [W]::Set(1920, 1080); Start-Sleep 1; Say "screen=$([System.Windows.Forms.SystemInformation]::PrimaryMonitorSize)"
Run 'normal' "$t\d1" 900 $false
Run 'narrow900-1' "$t\d1" 0 $true
Run 'narrow900-2' "$t\d1" 0 $false
Run 'narrow900-3' "$t\d1" 800 $false
Run 'narrow800-1' "$t\d1" 0 $false
$null = [W]::Set(1366, 768); Start-Sleep 1; Say "screen=$([System.Windows.Forms.SystemInformation]::PrimaryMonitorSize)"
Run 'new1366' "$t\d2" 0 $true
$null = [W]::Set(1024, 768); Start-Sleep 1; Say "screen=$([System.Windows.Forms.SystemInformation]::PrimaryMonitorSize)"
Run 'new1024' "$t\d3" 0 $false
Get-ChildItem "$t\d1", "$t\d2", "$t\d3" -Recurse -Filter '2*.log' -ErrorAction SilentlyContinue | ForEach-Object { $f = $_; Get-Content $f.FullName | Select-String 'EROR|FATL' | Select-Object -First 4 | ForEach-Object { Say "log $($f.Directory.Parent.Name) $_" } }
exit 0
