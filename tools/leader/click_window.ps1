# Clicks a running player window with a real OS mouse click, at a fraction of its client area.
# usage: click_window.ps1 -ProcessId <pid> -FracX 0.234 -FracY 0.4375   (the title Start button at 1280x800)
# It brings the window to the front and moves the mouse, so it briefly takes the user's focus.
# It clicks only after checking that the player is the foreground window and is the window under the point.
# Otherwise it stops without clicking (on 2026-12-04 two clicks landed on the Claude app because
# SetForegroundWindow was refused by the Windows foreground lock).
param([int]$ProcessId, [double]$FracX, [double]$FracY)
Add-Type @"
using System;
using System.Runtime.InteropServices;
public static class WinClick {
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
  [DllImport("user32.dll")] public static extern bool GetClientRect(IntPtr h, out RECT r);
  [DllImport("user32.dll")] public static extern bool ClientToScreen(IntPtr h, ref POINT p);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
  [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint flags);
  [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, IntPtr pid);
  [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a, uint b, bool attach);
  [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, uint dx, uint dy, uint d, UIntPtr e);

  // SetForegroundWindow alone is refused when this process is not in front; sharing the input
  // state with the current foreground thread for the call lets Windows accept it.
  public static bool Activate(IntPtr target) {
    if (GetForegroundWindow() == target) return true;
    uint mine = GetCurrentThreadId();
    uint front = GetWindowThreadProcessId(GetForegroundWindow(), IntPtr.Zero);
    bool attached = front != 0 && front != mine && AttachThreadInput(mine, front, true);
    try { BringWindowToTop(target); SetForegroundWindow(target); }
    finally { if (attached) AttachThreadInput(mine, front, false); }
    return GetForegroundWindow() == target;
  }
}
"@
$h = (Get-Process -Id $ProcessId).MainWindowHandle
if ($h -eq [IntPtr]::Zero) { throw "Process $ProcessId has no main window." }
if (-not [WinClick]::Activate($h)) { Start-Sleep -Milliseconds 300; [void][WinClick]::Activate($h) }
Start-Sleep -Milliseconds 400
if ([WinClick]::GetForegroundWindow() -ne $h) { throw "Not clicked: the player window is not in front." }
$r = New-Object WinClick+RECT; [void][WinClick]::GetClientRect($h, [ref]$r)
$p = New-Object WinClick+POINT
$p.X = [int](($r.Right - $r.Left) * $FracX); $p.Y = [int](($r.Bottom - $r.Top) * $FracY)
[void][WinClick]::ClientToScreen($h, [ref]$p)
if ([WinClick]::GetAncestor([WinClick]::WindowFromPoint($p), 2) -ne $h) {
    throw "Not clicked: another window covers ($($p.X), $($p.Y))."
}
[void][WinClick]::SetCursorPos($p.X, $p.Y)
Start-Sleep -Milliseconds 150
if ([WinClick]::GetForegroundWindow() -ne $h) { throw "Not clicked: the player lost the front before the click." }
[WinClick]::mouse_event(0x0002, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 80
[WinClick]::mouse_event(0x0004, 0, 0, 0, [UIntPtr]::Zero)
"clicked screen ($($p.X), $($p.Y)) client $($r.Right)x$($r.Bottom)"
