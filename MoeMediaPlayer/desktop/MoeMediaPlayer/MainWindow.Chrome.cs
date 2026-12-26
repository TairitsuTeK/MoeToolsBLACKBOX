using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MoeMediaPlayer;

public partial class MainWindow
{
    private TextBlock _maxGlyph;

    private Border BuildTitleBar()
    {
        var bar = new Border { Background = Brushes.Transparent, BorderThickness = new Thickness(0) };
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), Background = Brushes.Transparent };
        try
        {
            left.Children.Add(new Image
            {
                Source = new BitmapImage(new Uri("pack://application:,,,/Assets/app.ico")),
                Width = 18, Height = 18, VerticalAlignment = VerticalAlignment.Center,
            });
        }
        catch { }
        var title = Ui.Text(AppTitle, 12, Ui.BrText, bold: true);
        title.Margin = new Thickness(8, 0, 0, 0);
        left.Children.Add(title);
        grid.Children.Add(left);
        var right = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 4, 0) };
        right.Children.Add(WinButton("\uE921", "最小化", () => WindowState = WindowState.Minimized, false));
        var maxBtn = WinButton("\uE922", "最大化 / 还原", () => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized, false);
        _maxGlyph = maxBtn.Tag as TextBlock;
        right.Children.Add(maxBtn);
        right.Children.Add(WinButton("\uE8BB", "关闭", Close, true));
        Grid.SetColumn(right, 2);
        grid.Children.Add(right);
        bar.Child = grid;
        bar.MouseLeftButtonDown += (s, e) =>
        {
            if (e.ButtonState != MouseButtonState.Pressed) return;
            if (e.ClickCount == 2)
            {
                WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
                return;
            }
            if (WindowState == WindowState.Maximized) WindowState = WindowState.Normal;
            try { DragMove(); } catch { }
        };
        return bar;
    }

    private Border WinButton(string glyph, string tip, Action act, bool danger)
    {
        var tb = new TextBlock
        {
            Text = glyph, FontSize = 10,
            FontFamily = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets"),
            Foreground = Ui.BrText, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        var overlay = new Border
        {
            CornerRadius = new CornerRadius(7), Margin = new Thickness(4, 5, 4, 5), Opacity = 0,
            Background = danger ? new SolidColorBrush(Color.FromRgb(0xC4, 0x2B, 0x1C)) : new SolidColorBrush(Ui.BrHover.Color),
            IsHitTestVisible = false,
        };
        var grid = new Grid();
        grid.Children.Add(overlay);
        grid.Children.Add(tb);
        var b = new Border { Width = _layout.CaptionButtonWidth, Height = _layout.TitleBarHeight, Background = Brushes.Transparent, Child = grid, Cursor = Cursors.Hand, ToolTip = tip, Tag = tb };
        b.MouseEnter += (s, e) => { tb.Foreground = danger ? Brushes.White : Ui.BrPrimaryStrong; overlay.Opacity = 1; };
        b.MouseLeave += (s, e) => { tb.Foreground = Ui.BrText; overlay.Opacity = 0; };
        b.MouseLeftButtonDown += (s, e) => { e.Handled = true; act?.Invoke(); };
        return b;
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (_maxGlyph != null) _maxGlyph.Text = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";
    }

    [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] private static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")] private static extern int ReleaseDC(IntPtr hwnd, IntPtr dc);
    [DllImport("gdi32.dll")] private static extern int GetDeviceCaps(IntPtr dc, int index);

    private void FitWindowToScreen()
    {
        try
        {
            // SystemParameters.WorkArea 使用与 WPF 窗口尺寸一致的设备无关单位；预留边缘区域避免遮挡任务栏
            var wa = SystemParameters.WorkArea;
            double screenW = wa.Width > 0 ? wa.Width : 1280;
            double screenH = wa.Height > 0 ? wa.Height : 720;
            Width = Math.Max(MinWidth, Math.Min(_layout.TargetWidth, screenW - 40));
            Height = Math.Max(MinHeight, Math.Min(_layout.TargetHeight, screenH - 80));
        }
        catch
        {
            Width = _layout.TargetWidth;
            Height = _layout.TargetHeight;
        }
    }

    /// <summary>排版预设切换后调整窗口尺寸，并把窗口居中放到可见工作区内。</summary>
    private void ApplyLayoutWindowSize()
    {
        if (WindowState != WindowState.Normal) return;
        FitWindowToScreen();
        try
        {
            var wa = SystemParameters.WorkArea;
            if (wa.Width > 0 && wa.Height > 0)
            {
                Left = wa.Left + Math.Max(0, (wa.Width - Width) / 2);
                Top = wa.Top + Math.Max(0, (wa.Height - Height) / 2);
            }
        }
        catch { }
    }

    // 无边框窗口最大化时铺满工作区（不覆盖任务栏）
    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }
    [StructLayout(LayoutKind.Sequential)]
    private struct MINMAXINFO
    {
        public POINT ptReserved;
        public POINT ptMaxSize;
        public POINT ptMaxPosition;
        public POINT ptMinTrackSize;
        public POINT ptMaxTrackSize;
    }

    private void HookMaximize()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        HwndSource.FromHwnd(hwnd)?.AddHook(WndProc);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == 0x0024 && WindowState != WindowState.Minimized)
        {
            var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
            mmi.ptMaxPosition.X = 0;
            mmi.ptMaxPosition.Y = 0;
            var wa = SystemParameters.WorkArea;
            var dpi = VisualTreeHelper.GetDpi(this);
            mmi.ptMaxSize.X = (int)Math.Round(wa.Width * dpi.DpiScaleX);
            mmi.ptMaxSize.Y = (int)Math.Round(wa.Height * dpi.DpiScaleY);
            Marshal.StructureToPtr(mmi, lParam, true);
            handled = true;
        }
        return IntPtr.Zero;
    }
}
