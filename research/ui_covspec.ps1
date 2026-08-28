$ErrorActionPreference = 'Stop'
Add-Type @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class W13 {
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
}
"@
$srcFile = $args[0]
$outDir = $args[1]
$p = Start-Process $args[2] -PassThru
Start-Sleep -Seconds 6
$p.Refresh(); $h = $p.MainWindowHandle
# 1. 勾选“转换后覆盖原文件”
$over = [W13]::ByText($h, '转换后覆盖原文件')
if ($over.Count -gt 0) { [W13]::Click($over[0]); Write-Output 'overwrite checked' }
# 2. 勾选“指定目录”
$cust = [W13]::ByText($h, '指定目录：')
if ($cust.Count -gt 0) { [W13]::Click($cust[0]); Start-Sleep -Milliseconds 300; Write-Output 'custom dir checked' }
# 3. 设置输出目录（第二个 Edit）和路径（第一个 Edit）
$edits = [W13]::ByCls($h, 'WindowsForms10.EDIT')
if ($edits.Count -gt 1) { [W13]::SetTxt($edits[1], $outDir); Write-Output 'out dir set' }
if ($edits.Count -gt 0) { [W13]::SetTxt($edits[0], $srcFile); Write-Output 'path set' }
# 4. 转换
$btns = [W13]::ByText($h, '开 始 转 换')
if ($btns.Count -gt 0) { [W13]::Click($btns[0]); Write-Output 'convert clicked' }
Start-Sleep -Seconds 12
# 验证
Write-Output ('原文件已删除(应为True): ' + (-not (Test-Path $srcFile)))
Write-Output '--- 指定输出目录内容 ---'
Get-ChildItem $outDir -File -ErrorAction SilentlyContinue | ForEach-Object { Write-Output ($_.Name + ' | ' + [math]::Round($_.Length/1KB,0) + ' KB') }
$sum = ''
foreach ($s in [W13]::ByCls($h, 'WindowsForms10.STATIC')) { $t = [W13]::Text($s); if ($t -like '共 *个文件*') { $sum = $t; break } }
Write-Output ('汇总: ' + $sum)
Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue