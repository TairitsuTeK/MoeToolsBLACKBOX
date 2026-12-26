using System.Diagnostics;
using System.Runtime.InteropServices;

namespace MoeMediaPlayer;

public sealed partial class PlayerEngine
{
    private (int, int) HostClientSize()
    {
        if (_hostHwnd == IntPtr.Zero) return (960, 540);
        if (!MediaSurface.GetClientRect(_hostHwnd, out var r)) return (960, 540);
        return (Math.Max(1, r.Right - r.Left), Math.Max(1, r.Bottom - r.Top));
    }

    private static void SuspendProcess(Process p)
    {
        try { NtSuspendProcess(p.Handle); } catch { }
    }

    private static void ResumeProcess(Process p)
    {
        try { NtResumeProcess(p.Handle); } catch { }
    }

    private static IntPtr WaitForWindow(Process proc, int timeoutMs)
        => WaitForWindowCore(proc, timeoutMs);

    private static IntPtr WaitForWindowCore(Process proc, int timeoutMs)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            try
            {
                if (proc.HasExited) return IntPtr.Zero;
            }
            catch { return IntPtr.Zero; }
            var h = FindWindowForPid(proc.Id);
            if (h != IntPtr.Zero) return h;
            Thread.Sleep(20);
        }
        return IntPtr.Zero;
    }

    private IntPtr WaitForWindow(Process proc, int token, int timeoutMs)
    {
        var sw = Stopwatch.StartNew();
        while (sw.ElapsedMilliseconds < timeoutMs)
        {
            if (token != _startToken || !ReferenceEquals(_process, proc)) return IntPtr.Zero;
            try
            {
                if (proc.HasExited) return IntPtr.Zero;
            }
            catch { return IntPtr.Zero; }
            var h = FindWindowForPid(proc.Id);
            if (h != IntPtr.Zero) return h;
            Thread.Sleep(20);
        }
        return IntPtr.Zero;
    }

    private bool EmbedWindow(IntPtr hwnd)
    {
        if (_hostHwnd == IntPtr.Zero) return false;
        try
        {
            var style = GetWindowLongPtr(hwnd, -16).ToInt64();
            const long WS_POPUP = 0x80000000, WS_CHILD = 0x40000000, WS_VISIBLE = 0x10000000;
            const long WS_CAPTION = 0x00C00000, WS_THICKFRAME = 0x00040000, WS_BORDER = 0x00800000;
            const long WS_MINIMIZEBOX = 0x00020000, WS_MAXIMIZEBOX = 0x00010000, WS_SYSMENU = 0x00080000;
            style &= ~(WS_POPUP | WS_CAPTION | WS_THICKFRAME | WS_BORDER | WS_MINIMIZEBOX | WS_MAXIMIZEBOX | WS_SYSMENU);
            style |= WS_CHILD | WS_VISIBLE;
            SetParent(hwnd, _hostHwnd);
            SetWindowLongPtr(hwnd, -16, new IntPtr(style));
            var (w, h) = HostClientSize();
            const uint SWP_FRAMECHANGED = 0x0020, SWP_SHOWWINDOW = 0x0040, SWP_NOZORDER = 0x0004;
            SetWindowPos(hwnd, IntPtr.Zero, 0, 0, w, h, SWP_FRAMECHANGED | SWP_SHOWWINDOW | SWP_NOZORDER);
            ShowWindow(hwnd, 5);
            return true;
        }
        catch (Exception ex)
        {
            Diag.Log("embed ffplay failed: " + ex.Message);
            return false;
        }
    }

    private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
    [DllImport("user32.dll")] private static extern IntPtr SetParent(IntPtr child, IntPtr parent);
    [DllImport("user32.dll")] private static extern bool MoveWindow(IntPtr hWnd, int x, int y, int w, int h, bool repaint);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int cmd);
    [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int w, int h, uint flags);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int idx);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong32(IntPtr hWnd, int idx);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int idx, IntPtr val);
    [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] private static extern int SetWindowLong32(IntPtr hWnd, int idx, int val);
    [DllImport("ntdll.dll")] private static extern int NtSuspendProcess(IntPtr hProcess);
    [DllImport("ntdll.dll")] private static extern int NtResumeProcess(IntPtr hProcess);

    private static IntPtr GetWindowLongPtr(IntPtr hWnd, int idx)
        => IntPtr.Size == 8 ? GetWindowLongPtr64(hWnd, idx) : new IntPtr(GetWindowLong32(hWnd, idx));

    private static IntPtr SetWindowLongPtr(IntPtr hWnd, int idx, IntPtr val)
        => IntPtr.Size == 8 ? SetWindowLongPtr64(hWnd, idx, val) : new IntPtr(SetWindowLong32(hWnd, idx, val.ToInt32()));

    private static IntPtr FindWindowForPid(int pid)
    {
        IntPtr found = IntPtr.Zero;
        EnumWindows((h, l) =>
        {
            GetWindowThreadProcessId(h, out var p);
            if (p == (uint)pid && IsWindowVisible(h))
            {
                found = h;
                return false;
            }
            return true;
        }, IntPtr.Zero);
        return found;
    }
}
