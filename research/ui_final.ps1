$ErrorActionPreference = 'Stop'
Add-Type @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class W26 {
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
$p = Start-Process $args[1] -PassThru
Start-Sleep -Seconds 6
$p.Refresh(); $h = $p.MainWindowHandle
$edits = [W26]::ByCls($h, 'WindowsForms10.EDIT')
if ($edits.Count -gt 0) { [W26]::SetTxt($edits[0], $args[0]) }
$pb = ([W26]::ByCls($h, 'msctls_progress32'))[0]
$btns = [W26]::ByText($h, '开 始 转 换')
if ($btns.Count -gt 0) { [W26]::Click($btns[0]) }
$deadline = (Get-Date).AddSeconds(60)
do {
    Start-Sleep -Milliseconds 500
    $st = ''
    foreach ($s in [W26]::ByCls($h, 'WindowsForms10.STATIC')) { $t = [W26]::Text($s); if ($t -like '状态：*') { $st = $t; break } }
} while ($st -notlike '状态：就绪*' -and (Get-Date) -lt $deadline)
Start-Sleep -Milliseconds 800
$endPos = [W26]::ProgressPos($pb)
$sum = ''
foreach ($s in [W26]::ByCls($h, 'WindowsForms10.STATIC')) { $t = [W26]::Text($s); if ($t -like '共 *个文件*') { $sum = $t; break } }
Write-Output ('完成后状态: ' + $st)
Write-Output ('完成后进度条(应为0): ' + $endPos)
Write-Output ('汇总: ' + $sum)
Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue