$ErrorActionPreference = 'Stop'
Add-Type @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class W14 {
    public delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr h, EnumProc f, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessage(IntPtr h, uint m, IntPtr w, StringBuilder l);
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    public static List<IntPtr> ByText(IntPtr par, string t) { var r = new List<IntPtr>(); EnumChildWindows(par, delegate(IntPtr h, IntPtr l) { var s = new StringBuilder(512); GetWindowText(h, s, 512); if (s.ToString() == t) r.Add(h); return true; }, IntPtr.Zero); return r; }
    public static List<IntPtr> ByCls(IntPtr par, string p) { var r = new List<IntPtr>(); EnumChildWindows(par, delegate(IntPtr h, IntPtr l) { var s = new StringBuilder(128); GetClassName(h, s, 128); if (s.ToString().StartsWith(p)) r.Add(h); return true; }, IntPtr.Zero); return r; }
    public static string Text(IntPtr h) { var s = new StringBuilder(2048); GetWindowText(h, s, 2048); return s.ToString(); }
    public static void SetTxt(IntPtr h, string t) { SendMessage(h, 0x000C, IntPtr.Zero, new StringBuilder(t)); }
    public static void Click(IntPtr h) { SendMessage(h, 0x00F5, IntPtr.Zero, IntPtr.Zero); }
    public static int ProgressPos(IntPtr h) { return (int)SendMessage(h, 0x408 /*PBM_GETPOS*/, IntPtr.Zero, IntPtr.Zero); }
}
"@
$srcFile = $args[0]
$exe = $args[1]
$p = Start-Process $exe -PassThru
Start-Sleep -Seconds 6
$p.Refresh(); $h = $p.MainWindowHandle
$edits = [W14]::ByCls($h, 'WindowsForms10.EDIT')
if ($edits.Count -gt 0) { [W14]::SetTxt($edits[0], $srcFile) }
$btns = [W14]::ByText($h, '开 始 转 换')
if ($btns.Count -gt 0) { [W14]::Click($btns[0]) }
# 转换中读进度条
Start-Sleep -Seconds 2
$pb = [W14]::ByCls($h, 'msctls_progress32')
if ($pb.Count -eq 0) { $pb = [W14]::ByCls($h, 'WindowsForms10') | Where-Object { $true } ; $pb = [W14]::ByCls($h, 'msctls_progress32') }
$mid = 0
if ($pb.Count -gt 0) { $mid = [W14]::ProgressPos($pb[0]) }
Write-Output ('转换中进度条位置: ' + $mid)
Start-Sleep -Seconds 10
$st = ''
foreach ($s in [W14]::ByCls($h, 'WindowsForms10.STATIC')) { $t = [W14]::Text($s); if ($t -like '状态：*') { $st = $t; break } }
$endPos = -1
if ($pb.Count -gt 0) { $endPos = [W14]::ProgressPos($pb[0]) }
Write-Output ('完成后状态: ' + $st)
Write-Output ('完成后进度条位置(应为0): ' + $endPos)
Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue