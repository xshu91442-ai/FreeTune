$ErrorActionPreference = 'Stop'
Add-Type @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class W16 {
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
$edits = [W16]::ByCls($h, 'WindowsForms10.EDIT')
if ($edits.Count -gt 0) { [W16]::SetTxt($edits[0], $srcFile) }
$pbList = [W16]::ByCls($h, 'msctls_progress32')
if ($pbList.Count -eq 0) { Write-Output 'PROGRESS NOT FOUND'; Stop-Process $p -Force; exit 1 }
$pb = $pbList[0]
$btns = [W16]::ByText($h, '开 始 转 换')
$maxPos = 0
if ($btns.Count -gt 0) { [W16]::Click($btns[0]) }
# 连续采样进度条位置（转换中应 >0）
for ($k = 0; $k -lt 40; $k++) {
    Start-Sleep -Milliseconds 400
    $pos = [W16]::ProgressPos($pb)
    if ($pos -gt $maxPos) { $maxPos = $pos }
    $st = ''
    foreach ($s in [W16]::ByCls($h, 'WindowsForms10.STATIC')) { $t = [W16]::Text($s); if ($t -like '状态：*') { $st = $t; break } }
    if ($st -like '状态：就绪*' -and $k -gt 5) { break }
}
Start-Sleep -Milliseconds 600
$endPos = [W16]::ProgressPos($pb)
$st2 = ''
foreach ($s in [W16]::ByCls($h, 'WindowsForms10.STATIC')) { $t = [W16]::Text($s); if ($t -like '状态：*') { $st2 = $t; break } }
Write-Output ('转换中进度条最大位置(应>0): ' + $maxPos)
Write-Output ('完成后状态: ' + $st2)
Write-Output ('完成后进度条位置(应为0): ' + $endPos)
Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue