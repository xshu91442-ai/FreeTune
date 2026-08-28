$ErrorActionPreference = 'Stop'
Add-Type @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class W22 {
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
    public static string ListItemText(IntPtr lv, int idx, int sub) {
        // LVM_GETITEMTEXT
        var item = new LVITEM();
        item.mask = 1; // LVIF_TEXT
        item.iSubItem = sub;
        var buf = new StringBuilder(512);
        item.pszText = buf;
        item.cchTextMax = 512;
        IntPtr p = Marshal.AllocHGlobal(Marshal.SizeOf(typeof(LVITEM)));
        Marshal.StructureToPtr(item, p, false);
        SendMessage(lv, 0x1073, (IntPtr)idx, p);
        item = (LVITEM)Marshal.PtrToStructure(p, typeof(LVITEM));
        string res = item.pszText == null ? "" : item.pszText.ToString();
        Marshal.FreeHGlobal(p);
        return res;
    }
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct LVITEM { public uint mask; public int iItem; public int iSubItem; public uint state; public uint stateMask; public StringBuilder pszText; public int cchTextMax; public int iImage; public IntPtr lParam; }
}
"@
$srcFile = $args[0]
$p = Start-Process $args[1] -PassThru
Start-Sleep -Seconds 6
$p.Refresh(); $h = $p.MainWindowHandle
$edits = [W22]::ByCls($h, 'WindowsForms10.EDIT')
if ($edits.Count -gt 0) { [W22]::SetTxt($edits[0], $srcFile) }
$pb = ([W22]::ByCls($h, 'msctls_progress32'))[0]
$lv = ([W22]::ByCls($h, 'SysListView32'))[0]
$btns = [W22]::ByText($h, '开 始 转 换')
if ($btns.Count -gt 0) { [W22]::Click($btns[0]) }
for ($k = 0; $k -lt 60; $k++) {
    Start-Sleep -Milliseconds 100
    $pos = [W22]::ProgressPos($pb)
    $st = ''
    foreach ($s in [W22]::ByCls($h, 'WindowsForms10.STATIC')) { $t = [W22]::Text($s); if ($t -like '状态：*') { $st = $t; break } }
    $itemStatus = ''
    $cnt = [W22]::SendMessage($lv, 0x1004, [IntPtr]::Zero, [IntPtr]::Zero)
    if ($cnt.ToInt32() -gt 0) { $itemStatus = [W22]::ListItemText($lv, 0, 2) }
    if ($k % 5 -eq 0 -or $pos -gt 0 -or $itemStatus -like '*转换*') { Write-Output ('t=' + ($k*100) + 'ms 进度=' + $pos + ' 状态=[' + $st + '] 列表状态=[' + $itemStatus + ']') }
    if ($st -like '状态：就绪*' -and $k -gt 10) { break }
}
Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue