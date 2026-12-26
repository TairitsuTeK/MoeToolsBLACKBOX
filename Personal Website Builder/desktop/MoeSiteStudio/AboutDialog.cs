using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MoeSiteStudio;

/// <summary>「关于萌站工坊」窗口：应用信息、技术栈与常用快捷键一览。</summary>
public static class AboutDialog
{
    public static void Show(Window owner)
    {
        var dlg = new ModernWindow(owner, L.T("关于萌站工坊"), 590, 505);
        var root = new StackPanel { Margin = new Thickness(24, 4, 24, 18) };

        var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 2, 0, 12) };
        head.Children.Add(new Border
        {
            Width = 54, Height = 54, CornerRadius = new CornerRadius(16), Background = Ui.BrGrad, Effect = Ui.Shadow(14, 2, 0.25),
            Child = new TextBlock { Text = "✦", Foreground = Brushes.White, FontSize = 24, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        });
        var titles = new StackPanel { Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        titles.Children.Add(Ui.Text("萌站工坊 · MoeSiteStudio", 18, Ui.BrText, bold: true));
        titles.Children.Add(Ui.Text("版本 1.0.0 · 个人网站制造器", 12, Ui.BrMuted));
        head.Children.Add(titles);
        root.Children.Add(head);

        root.Children.Add(Ui.Text(
            "不用写代码，把可爱的小站搭出来。本地运行、免登录、纯静态导出；界面采用 .NET 10 WPF 原生控件，页面渲染、校验、导出与本地预览由 Rust 核心完成。",
            12.5, Ui.BrText, wrap: true));

        var card = new Border
        {
            Background = Ui.BrPanelSoft, BorderBrush = Ui.BrBorder, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(14), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 14, 0, 0),
        };
        var keys = new StackPanel();
        keys.Children.Add(Ui.Text("⌨ 常用快捷键", 12.5, Ui.BrPrimaryStrong, bold: true));
        foreach (var (key, desc) in new[]
        {
            ("Ctrl + N", "新建项目（弹出模板选择）"), ("Ctrl + O", "打开已有项目"),
            ("Ctrl + S", "保存当前项目"), ("Ctrl + E", "导出网站"),
            ("Delete", "删除选中的组件"), ("Esc", "关闭当前弹窗"),
        })
        {
            var row = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(86) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.Children.Add(Ui.Text(key, 12, Ui.BrText, bold: true));
            var d = Ui.Text(desc, 12, Ui.BrMuted);
            Grid.SetColumn(d, 1);
            row.Children.Add(d);
            keys.Children.Add(row);
        }
        card.Child = keys;
        root.Children.Add(card);

        var copyright = Ui.Text("© 2026 萌站工坊 · MIT License · 所有项目文件都保存在你自己的电脑里，不依赖任何云端服务", 11, Ui.BrFaint, wrap: true);
        copyright.Margin = new Thickness(0, 12, 0, 0);
        root.Children.Add(copyright);

        var ok = Ui.Btn("确定", true, () => dlg.Close());
        ok.HorizontalAlignment = HorizontalAlignment.Right;
        ok.Margin = new Thickness(0, 14, 0, 0);
        root.Children.Add(ok);

        dlg.Body = root;
        dlg.ShowDialog();
    }
}
