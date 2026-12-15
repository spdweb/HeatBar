# Saves one window to a PNG, even when other windows cover it (PrintWindow).
#   .\capture-window.ps1 -Process OpenRGB -Out ..\images\10-openrgb-devices-ram.png
#   -Title picks a window by title substring when the process has several.
#   -Screen copies the screen around all of the app's windows instead, so open dialogs are included.
param([Parameter(Mandatory)][string]$Process, [Parameter(Mandatory)][string]$Out, [string]$Title, [switch]$Screen)
Add-Type @'
using System.Runtime.InteropServices;
public static class Dpi { [DllImport("user32.dll")] public static extern bool SetProcessDPIAware(); }
'@
[void][Dpi]::SetProcessDPIAware()
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.Drawing
Add-Type @'
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
public static class WinCap {
    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] public static extern bool EnumWindows(EnumProc cb, IntPtr l);
    [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr h, IntPtr hdc, uint flags);
    [DllImport("dwmapi.dll")] public static extern int DwmGetWindowAttribute(IntPtr h, int a, out RECT r, int size);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    public static List<IntPtr> Windows(uint pid) {
        var list = new List<IntPtr>();
        EnumWindows((h, l) => { uint p; GetWindowThreadProcessId(h, out p);
            if (p == pid && IsWindowVisible(h)) list.Add(h); return true; }, IntPtr.Zero);
        return list;
    }
    public static string Text(IntPtr h) { var s = new StringBuilder(512); GetWindowText(h, s, 512); return s.ToString(); }
}
'@

$found = foreach ($p in Get-Process -Name $Process) {
    foreach ($h in [WinCap]::Windows([uint32]$p.Id)) {
        $t = [WinCap]::Text($h)
        if ($t -and (-not $Title -or $t -like "*$Title*")) { [pscustomobject]@{ Handle = $h; Title = $t } }
    }
}
if (-not $found) { throw "No visible window for $Process $Title" }

if ($Screen) {
    # Copy what's on screen around all of the app's windows (main window plus open dialogs).
    $L = [int]::MaxValue; $T = [int]::MaxValue; $R = [int]::MinValue; $B = [int]::MinValue
    foreach ($x in $found) {
        $f = New-Object WinCap+RECT
        if ([WinCap]::DwmGetWindowAttribute($x.Handle, 9, [ref]$f, 16) -ne 0) { [void][WinCap]::GetWindowRect($x.Handle, [ref]$f) }
        $L = [Math]::Min($L, $f.L); $T = [Math]::Min($T, $f.T); $R = [Math]::Max($R, $f.R); $B = [Math]::Max($B, $f.B)
    }
    $bmp = New-Object System.Drawing.Bitmap ($R - $L), ($B - $T)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($L, $T, 0, 0, $bmp.Size); $g.Dispose()
    $outPath = [IO.Path]::GetFullPath((Join-Path (Get-Location) $Out))
    $bmp.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Png); $bmp.Dispose()
    "Saved screen area of $($found.Count) window(s) ($($R - $L)x$($B - $T)) to $outPath"
    return
}
$w = @($found)[0]

# Full window rect, then the visible frame (no invisible resize border) to crop to.
$r = New-Object WinCap+RECT; [void][WinCap]::GetWindowRect($w.Handle, [ref]$r)
$f = New-Object WinCap+RECT
if ([WinCap]::DwmGetWindowAttribute($w.Handle, 9, [ref]$f, 16) -ne 0) { $f = $r }

$bmp = New-Object System.Drawing.Bitmap ($r.R - $r.L), ($r.B - $r.T)
$g = [System.Drawing.Graphics]::FromImage($bmp)
$hdc = $g.GetHdc(); [void][WinCap]::PrintWindow($w.Handle, $hdc, 2); $g.ReleaseHdc($hdc); $g.Dispose()

$crop = New-Object System.Drawing.Rectangle ($f.L - $r.L), ($f.T - $r.T), ($f.R - $f.L), ($f.B - $f.T)
$outBmp = $bmp.Clone($crop, $bmp.PixelFormat)
$outPath = [IO.Path]::GetFullPath((Join-Path (Get-Location) $Out))
$outBmp.Save($outPath, [System.Drawing.Imaging.ImageFormat]::Png)
$bmp.Dispose(); $outBmp.Dispose()
"Saved '$($w.Title)' ($($crop.Width)x$($crop.Height)) to $outPath"
