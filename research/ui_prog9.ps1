$ErrorActionPreference = 'Stop'
Add-Type @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class W23 {
    public delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr h, EnumProc f, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessage(IntPtr h, uint m, IntPtr w, StringBuilder l);
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    public static List<IntPtr> ByText(IntPtr par, string t) { var r = new List<IntPtr>(); EnumChildWindows(par, delegate(IntPtr h, IntPtr l) { var s = new StringBuilder(512); GetWindowText(h, s, 512); if (s.ToString() == t) r.Add(h); return true; }, IntPtr.Zero); return r; }
    public static List<IntPtr> ByCls(IntPtr par, string p) { var r = new List<IntPtr>(); EnumChildWindows(par, delegate(IntPtr h, IntPtr l) { var s = new StringBuilder(128); GetClassName(h, s, 128); if (s.ToString().Contains(p)) r.Add(h); return true; }, IntPtr.Zero); return r; }
    public static string Text(IntPtr h) { var s = new StringBuilder(2048); GetWindowText(h, s, 2048); return s.ToString(); }
    public static void SetTxt(IntPtr h, string t) { SendMessage(h, 0x000C, IntPtr.Zero, new StringBuilder(t)); }
    public static void Click(IntPtr h) { SendMessage(h, 0x00F5, IntPtr.Zero, IntPtr.Zero); }
    public static int ProgressPos(IntPtr h) { return (int)SendMessage(h, 0x408, IntPtr.Zero, IntPtr.Zero); }
}
"@
$srcFile = $args[0]
$p = Start-Process $args[1] -PassThru
Start-Sleep -Seconds 6
$p.Refresh(); $h = $p.MainWindowHandle
$edits = [W23]::ByCls($h, 'WindowsForms10.EDIT')
if ($edits.Count -gt 0) { [W23]::SetTxt($edits[0], $srcFile) }
$pb = ([W23]::ByCls($h, 'msctls_progress32'))[0]
$btns = [W23]::ByText($h, '开 始 转 换')
if ($btns.Count -gt 0) { [W23]::Click($btns[0]) }
$last = ''
for ($k = 0; $k -lt 80; $k++) {
    Start-Sleep -Milliseconds 100
    $pos = [W23]::ProgressPos($pb)
    $st = ''
    foreach ($s in [W23]::ByCls($h, 'WindowsForms10.STATIC')) { $t = [W23]::Text($s); if ($t -like '状态：*') { $st = $t; break } }
    if ($st -ne $last -or $pos -gt 0) { Write-Output ('t=' + ($k*100) + 'ms 进度=' + $pos + ' 状态=[' + $st + ']'); $last = $st }
    if ($st -like '状态：就绪*' -and $k -gt 15) { break }
}
Start-Sleep -Milliseconds 500
$endPos = [W23]::ProgressPos($pb)
Write-Output ('最终进度条: ' + $endPos)
Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue