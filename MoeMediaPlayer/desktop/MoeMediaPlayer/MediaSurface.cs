using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace MoeMediaPlayer;

/// <summary>视频输出宿主：创建一个原生子窗口（黑色背景），用于嵌入 ffplay 的 SDL 窗口（避免 WPF 空域问题）。</summary>
public sealed class MediaSurface : HwndHost
{
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern IntPtr CreateWindowExW(
        uint exStyle, string className, string windowName, uint style,
        int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr instance, IntPtr param);

    [DllImport("user32.dll")]
    private static extern bool DestroyWindow(IntPtr hwnd);

    [DllImport("user32.dll")]
    public static extern bool GetClientRect(IntPtr hwnd, out RECT rect);

    public IntPtr HostHandle { get; private set; }
    public event Action<IntPtr> HandleReady;

    public MediaSurface()
    {
        Focusable = false;
        ClipToBounds = true;
    }

    protected override HandleRef BuildWindowCore(HandleRef hwndParent)
    {
        const uint WS_CHILD = 0x40000000, WS_VISIBLE = 0x10000000, WS_CLIPCHILDREN = 0x02000000, WS_CLIPSIBLINGS = 0x04000000, SS_BLACKRECT = 0x00000004;
        HostHandle = CreateWindowExW(0, "static", null, WS_CHILD | WS_VISIBLE | WS_CLIPCHILDREN | WS_CLIPSIBLINGS | SS_BLACKRECT, 0, 0,
            Math.Max(64, (int)ActualWidth), Math.Max(64, (int)ActualHeight), hwndParent.Handle, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero);
        HandleReady?.Invoke(HostHandle);
        return new HandleRef(this, HostHandle);
    }

    protected override void DestroyWindowCore(HandleRef hwnd)
    {
        if (hwnd.Handle != IntPtr.Zero) DestroyWindow(hwnd.Handle);
        HostHandle = IntPtr.Zero;
    }

    public (int Width, int Height) ClientPixelSize()
    {
        if (HostHandle == IntPtr.Zero) return (0, 0);
        GetClientRect(HostHandle, out var r);
        return (Math.Max(1, r.Right - r.Left), Math.Max(1, r.Bottom - r.Top));
    }
}
