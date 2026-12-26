using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace MoeToolsBLACKBOX;

/// <summary>
/// Windows 11 风格窗口适配：DWM 圆角、深色标题栏属性，以及保留原生最小化 / 最大化动画所需的窗口样式。
/// 在 Windows 10 及更早系统上这些调用会被系统忽略，不会报错。
/// </summary>
public static class Win11
{
    [DllImport("dwmapi.dll")]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

    [DllImport("user32.dll")]
    private static extern int GetWindowLong(IntPtr hwnd, int idx);

    [DllImport("user32.dll")]
    private static extern int SetWindowLong(IntPtr hwnd, int idx, int val);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

    public static void Apply(Window w, bool customFrame = false, bool resizable = true)
    {
        try
        {
            var hwnd = new WindowInteropHelper(w).Handle;
            if (hwnd == IntPtr.Zero) return;
            // DWMWA_WINDOW_CORNER_PREFERENCE = 33, DWMWCP_ROUND = 2（Windows 11 圆角窗口）
            try { int round = 2; DwmSetWindowAttribute(hwnd, 33, ref round, 4); } catch { }
            // DWMWA_USE_IMMERSIVE_DARK_MODE = 20（旧版本为 19）：让系统阴影 / 动画 / 边框匹配深浅色
            try { int dark = Ui.IsDark ? 1 : 0; DwmSetWindowAttribute(hwnd, 20, ref dark, 4); } catch { }
            try { int dark2 = Ui.IsDark ? 1 : 0; DwmSetWindowAttribute(hwnd, 19, ref dark2, 4); } catch { }
            // DWMWA_TRANSITIONS_FORCEDISABLED = 3：设为 0，明确启用 Windows 11 DWM 原生打开 / 关闭 / 最小化 / 最大化过渡动画
            try { int transitions = 0; DwmSetWindowAttribute(hwnd, 3, ref transitions, 4); } catch { }
            if (!customFrame) return;

            // WPF 的 WindowStyle=None 窗口创建为 WS_POPUP，DWM 不会为其播放原生打开 / 关闭 / 最小化 / 最大化动画。
            // 在窗口显示前（SourceInitialized）把底层样式还原成普通 Overlapped 窗口（WS_CAPTION / WS_THICKFRAME / 最小化 / 最大化框），
            // 非客户区仍由 WindowChrome 的 WM_NCCALCSIZE 处理，因此不会出现系统标题栏，但原生 DWM 动画、阴影、圆角、贴靠全部生效。
            const int GWL_STYLE = -16;
            const int WS_POPUP = unchecked((int)0x80000000);
            const int WS_CAPTION = 0x00C00000;
            const int WS_MINIMIZEBOX = 0x00020000;
            const int WS_MAXIMIZEBOX = 0x00010000;
            const int WS_SYSMENU = 0x00080000;
            const int WS_THICKFRAME = 0x00040000;
            const int WS_CLIPCHILDREN = 0x02000000;
            const int WS_CLIPSIBLINGS = 0x04000000;

            int style = GetWindowLong(hwnd, GWL_STYLE);
            int newStyle = style & ~WS_POPUP;
            newStyle |= WS_CAPTION | WS_SYSMENU | WS_CLIPCHILDREN | WS_CLIPSIBLINGS;
            if (resizable) newStyle |= WS_THICKFRAME | WS_MINIMIZEBOX | WS_MAXIMIZEBOX;
            else newStyle |= WS_MINIMIZEBOX;
            if (newStyle == style) return;

            SetWindowLong(hwnd, GWL_STYLE, newStyle);
            // SWP_FRAMECHANGED | SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE：让新的窗口样式立即生效
            try { SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0, 0x0020 | 0x0002 | 0x0001 | 0x0004 | 0x0010); } catch { }
        }
        catch
        {
            // 非 Windows 11 或 API 不可用时忽略
        }
    }
}
