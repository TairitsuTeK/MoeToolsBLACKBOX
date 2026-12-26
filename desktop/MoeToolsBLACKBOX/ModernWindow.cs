using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;

namespace MoeToolsBLACKBOX;

/// <summary>
/// 统一的现代化弹窗底座：无边框 + 整窗水色卡片（与 MoeMediaPlayer 同款，
/// 不使用 AllowsTransparency 透明层叠窗口，保留 ClearType 清晰文字与 Win11 原生 DWM 圆角 / 阴影 / 动画）。
/// </summary>
public class ModernWindow : Window
{
    private readonly ContentControl _bodyHost;

    public UIElement Body
    {
        get => _bodyHost.Content as UIElement;
        set => _bodyHost.Content = value;
    }

    public ModernWindow(Window owner, string title, double width, double height)
    {
        Title = title;
        Owner = owner;
        Width = width;
        Height = height;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = false;
        Background = Ui.BrBg;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        WindowStartupLocation = owner == null ? WindowStartupLocation.CenterScreen : WindowStartupLocation.CenterOwner;
        FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
        FontSize = Ui.Fs(13.5);

        // 清晰文字渲染：布局取整到设备像素 + Display 字体格式化模式 + ClearType
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
        RenderOptions.SetClearTypeHint(this, ClearTypeHint.Enabled);

        try
        {
            WindowChrome.SetWindowChrome(this, new WindowChrome
            {
                CaptionHeight = 0,
                ResizeBorderThickness = new Thickness(0),
                GlassFrameThickness = new Thickness(0),
                CornerRadius = new CornerRadius(0),
                UseAeroCaptionButtons = false,
            });
        }
        catch { }

        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var head = new DockPanel { Margin = new Thickness(18, 12, 12, 4), Background = Brushes.Transparent };
        var close = new Border
        {
            Width = 30, Height = 30, CornerRadius = new CornerRadius(9), Background = Brushes.Transparent, Cursor = Cursors.Hand,
            Child = new TextBlock
            {
                Text = "✕", FontSize = 11, Foreground = Ui.BrMuted,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            },
            ToolTip = L.T("关闭"),
        };
        close.MouseEnter += (s, e) => close.Background = Ui.BrHover;
        close.MouseLeave += (s, e) => close.Background = Brushes.Transparent;
        close.MouseLeftButtonDown += (s, e) => { e.Handled = true; Close(); };
        DockPanel.SetDock(close, Dock.Right);
        head.Children.Add(close);
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        titleRow.Children.Add(new Border
        {
            Width = 28, Height = 28, CornerRadius = new CornerRadius(9), Background = Ui.BrGrad,
            Child = new TextBlock
            {
                Text = "✦", Foreground = Brushes.White, FontSize = 13,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            },
        });
        var titleText = Ui.Text(title, 14.5, Ui.BrText, bold: true);
        titleText.Margin = new Thickness(9, 0, 0, 0);
        titleRow.Children.Add(titleText);
        head.Children.Add(titleRow);
        head.MouseLeftButtonDown += (s, e) =>
        {
            if (e.ButtonState == MouseButtonState.Pressed)
            {
                try { DragMove(); } catch { }
            }
        };
        grid.Children.Add(head);

        _bodyHost = new ContentControl { Margin = new Thickness(0), Focusable = false };
        Grid.SetRow(_bodyHost, 1);
        grid.Children.Add(_bodyHost);

        base.Content = new Border
        {
            Background = Ui.BrBg,
            BorderBrush = Ui.BrBorder,
            BorderThickness = new Thickness(1),
            Child = grid,
        };

        PreviewKeyDown += (s, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Close();
            }
        };
        SourceInitialized += (s, e) => Win11.Apply(this, true, resizable: false);
    }
}
