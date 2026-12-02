# Clicks a running player window with a real OS mouse click, at a fraction of its client area.
# usage: click_window.ps1 -ProcessId <pid> -FracX 0.234 -FracY 0.4375   (the title Start button at 1280x800)
# It brings the window to the front and moves the mouse, so it briefly takes the user's focus.
param([int]$ProcessId, [double]$FracX, [double]$FracY)
# Brings the player window forward and sends a real OS left click at a fraction of its client area.
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class WinClick {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
  [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);
}
"@
$h = (Get-Process -Id $ProcessId).MainWindowHandle
[void][WinClick]::SetForegroundWindow($h)
Start-Sleep -Milliseconds 400
$r = New-Object WinClick+RECT; [void][WinClick]::GetClientRect($h, [ref]$r)
$p = New-Object WinClick+POINT
$p.X = [int](($r.Right - $r.Left) * $FracX); $p.Y = [int](($r.Bottom - $r.Top) * $FracY)
[void][WinClick]::ClientToScreen($h, [ref]$p)
[void][WinClick]::SetCursorPos($p.X, $p.Y)
Start-Sleep -Milliseconds 150
[WinClick]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 80
[WinClick]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
"clicked screen ($($p.X), $($p.Y)) client $($r.Right)x$($r.Bottom)"
