using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MoeToolsBLACKBOX;

public partial class MainWindow
{
    private const double CaptionButtonWidth = 40;
    private const double CaptionButtonHeight = 34;

    /// <summary>右上角窗口按钮（最小化 / 关闭）：水色系圆角悬停高亮的图标按钮。</summary>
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
            CornerRadius = new CornerRadius(7), Margin = new Thickness(3, 3, 3, 3), Opacity = 0,
            Background = danger ? new SolidColorBrush(Color.FromRgb(0xC4, 0x2B, 0x1C)) : new SolidColorBrush(Ui.BrHover.Color),
            IsHitTestVisible = false,
        };
        var grid = new Grid();
        grid.Children.Add(overlay);
        grid.Children.Add(tb);
        var b = new Border
        {
            Width = CaptionButtonWidth, Height = CaptionButtonHeight, Background = Brushes.Transparent, Child = grid,
            Cursor = Cursors.Hand, ToolTip = L.T(tip), VerticalAlignment = VerticalAlignment.Center,
        };
        b.MouseEnter += (s, e) => { tb.Foreground = danger ? Brushes.White : Ui.BrPrimaryStrong; overlay.Opacity = 1; };
        b.MouseLeave += (s, e) => { tb.Foreground = Ui.BrText; overlay.Opacity = 0; };
        b.MouseLeftButtonDown += (s, e) => { e.Handled = true; act?.Invoke(); };
        return b;
    }
}
