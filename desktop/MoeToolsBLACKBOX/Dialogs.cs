using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MoeToolsBLACKBOX;

/// <summary>现代化提示弹窗（圆角卡片 + 水色主题，与 MoeMediaPlayer / MoeSiteStudio 同款）。</summary>
public static class Dialogs
{
    private const string DialogTitle = "MoeTools BLACKBOX";

    public static void Warn(Window owner, string message, string title = DialogTitle)
        => Show(owner, title, message, "⚠", Ui.BrWarnBg, Ui.BrWarn);

    public static void Info(Window owner, string message, string title = DialogTitle)
        => Show(owner, title, message, "❖", Ui.BrPrimarySoft, Ui.BrPrimaryStrong);

    private static void Show(Window owner, string title, string message, string glyph, Brush iconBg, Brush iconFg)
    {
        var dlg = new ModernWindow(owner, title, 480, 250);
        var root = new StackPanel { Margin = new Thickness(20, 6, 20, 18) };
        var body = new Grid();
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        body.Children.Add(new Border
        {
            Width = 44, Height = 44, CornerRadius = new CornerRadius(14), Background = iconBg, VerticalAlignment = VerticalAlignment.Top,
            Child = new TextBlock { Text = glyph, FontSize = 20, FontWeight = FontWeights.Bold, Foreground = iconFg, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        });
        var text = Ui.Text(message, 13, Ui.BrText, bold: true, wrap: true);
        text.Margin = new Thickness(12, 3, 0, 0);
        Grid.SetColumn(text, 1);
        body.Children.Add(text);
        root.Children.Add(body);
        var ok = Ui.Btn("确定", true, () => dlg.Close());
        ok.HorizontalAlignment = HorizontalAlignment.Right;
        ok.Margin = new Thickness(0, 16, 0, 0);
        root.Children.Add(ok);
        dlg.Body = root;
        dlg.ShowDialog();
    }
}
