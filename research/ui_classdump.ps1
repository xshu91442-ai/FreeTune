$ErrorActionPreference = 'Stop'
Add-Type @"
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class W15 {
    public delegate bool EnumProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] public static extern bool EnumChildWindows(IntPtr h, EnumProc f, IntPtr l);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern IntPtr SendMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    public static string Dump(IntPtr par) {
        var sb = new StringBuilder();
        EnumChildWindows(par, delegate(IntPtr h, IntPtr l) {
            var cls = new StringBuilder(128); GetClassName(h, cls, 128);
            var txt = new StringBuilder(64); GetWindowText(h, txt, 64);
            sb.AppendLine(cls + " | " + txt);
            return true;
        }, IntPtr.Zero);
        return sb.ToString();
    }
    public static List<IntPtr> ByCls(IntPtr par, string p) { var r = new List<IntPtr>(); EnumChildWindows(par, delegate(IntPtr h, IntPtr l) { var s = new StringBuilder(128); GetClassName(h, s, 128); if (s.ToString().Contains(p)) r.Add(h); return true; }, IntPtr.Zero); return r; }
    public static int ProgressPos(IntPtr h) { return (int)SendMessage(h, 0x408, IntPtr.Zero, IntPtr.Zero); }
}
"@
$p = Start-Process $args[0] -PassThru
Start-Sleep -Seconds 6
$p.Refresh(); $h = $p.MainWindowHandle
Write-Output '--- 子窗口类名 ---'
Write-Output ([W15]::Dump($h))
Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue