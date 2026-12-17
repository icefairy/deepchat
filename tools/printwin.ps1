param([string]$out = "D:\codesichat\shot_pw.png", [long]$hwnd = 0)
Add-Type -AssemblyName System.Drawing
Add-Type -Namespace Nat -Name U -MemberDefinition @"
[DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdc, uint flags);
[DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr hwnd, out RECT r);
public struct RECT { public int L, T, R, B; }
"@
if ($hwnd -ne 0) { $h = [IntPtr]$hwnd } else {
  $addr = Add-Type -Namespace Nat2 -Name E -MemberDefinition @"
[DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
public delegate bool EnumProc(IntPtr h, IntPtr l);
[DllImport("user32.dll")] public static extern int GetWindowText(IntPtr h, System.Text.StringBuilder sb, int n);
[DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
"@ -PassThru
  $found = [IntPtr]::Zero
  $cb = [Nat2.E+EnumProc]{ param($h,$l) if ([Nat2.E]::IsWindowVisible($h)) { $sb = New-Object System.Text.StringBuilder 256; [Nat2.E]::GetWindowText($h,$sb,256) | Out-Null; if ($sb.ToString() -like "*- DeepChat") { $script:found = $h; return $false } }; return $true }
  [Nat2.E]::EnumWindows($cb, [IntPtr]::Zero) | Out-Null
  if ($found -eq [IntPtr]::Zero) { Write-Output "no DeepChat window"; exit 1 }
  $h = $found
}
$r = New-Object Nat.U+RECT
[Nat.U]::GetWindowRect($h, [ref]$r) | Out-Null
$w = $r.R - $r.L; $hh = $r.B - $r.T
$bmp = New-Object System.Drawing.Bitmap $w, $hh
$g = [System.Drawing.Graphics]::FromImage($bmp)
$hdc = $g.GetHdc()
$ok = [Nat.U]::PrintWindow($h, $hdc, 2)
$g.ReleaseHdc($hdc); $g.Dispose()
$bmp.Save($out)
Write-Output "hwnd=$h size=${w}x${hh} ok=$ok -> $out"
