using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace MoeToolsBLACKBOX;

public partial class MainWindow
{
    /// <summary>左侧分类栏：工具箱标题（可拖动窗口）+ 分类列表 + 底部版本号。</summary>
    private UIElement BuildSidebar()
    {
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var backdrop = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0x8C, 0x0A, 0x12, 0x19)),
            BorderBrush = Ui.BrBorder,
            BorderThickness = new Thickness(0, 0, 1, 0),
        };
        grid.Children.Add(backdrop);

        grid.Children.Add(BuildSidebarHeader());

        _categoryList = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
        Grid.SetRow(_categoryList, 1);
        grid.Children.Add(_categoryList);

        var version = new Border
        {
            Height = 40,
            Child = new TextBlock
            {
                Text = "Version : 1.0.0", FontSize = Ui.Fs(11.5), Foreground = Ui.BrFaint,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            },
        };
        Grid.SetRow(version, 2);
        grid.Children.Add(version);
        return grid;
    }

    private Border BuildSidebarHeader()
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        try
        {
            row.Children.Add(new Image
            {
                Source = new BitmapImage(new Uri("pack://application:,,,/Assets/app.ico")),
                Width = 22, Height = 22, VerticalAlignment = VerticalAlignment.Center,
            });
        }
        catch { }
        var title = Ui.Text("MoeTools BLACKBOX", 15, Ui.BrText, bold: true);
        title.Margin = new Thickness(8, 0, 0, 0);
        row.Children.Add(title);
        var header = new Border
        {
            Height = 64,
            Background = Brushes.Transparent,
            BorderBrush = Ui.BrBorder,
            BorderThickness = new Thickness(0, 0, 0, 1),
            Child = row,
        };
        header.MouseLeftButtonDown += (s, e) =>
        {
            if (e.ButtonState != MouseButtonState.Pressed) return;
            try { DragMove(); } catch { }
        };
        return header;
    }

    private void BuildCategoryItems()
    {
        if (_categoryList == null) return;
        _categoryList.Children.Clear();
        _categoryItems.Clear();
        foreach (var (id, label) in Categories)
        {
            var text = new TextBlock
            {
                Text = L.T(label), FontSize = Ui.Fs(13.5), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            };
            var item = new Border { Height = 44, Background = Brushes.Transparent, Cursor = Cursors.Hand, Child = text };
            var captured = id;
            item.MouseEnter += (s, e) => { if (_category != captured) item.Background = Ui.BrHover; };
            item.MouseLeave += (s, e) => { if (_category != captured) item.Background = Brushes.Transparent; };
            item.MouseLeftButtonDown += (s, e) => { e.Handled = true; SelectCategory(captured); };
            _categoryItems[captured] = item;
            _categoryList.Children.Add(item);
        }
        PaintCategories();
    }

    /// <summary>右侧主区域：顶部提示栏（提示文字 + 窗口按钮，可拖动）+ 工具图标网格。</summary>
    private UIElement BuildMain()
    {
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(46) });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.Children.Add(BuildTopBar());

        _gridHost = new WrapPanel
        {
            Orientation = Orientation.Horizontal,
            Background = Brushes.Transparent,
            Margin = new Thickness(18, 8, 18, 16),
        };
        _gridHost.MouseLeftButtonDown += (s, e) => ResetSelection();
        Grid.SetRow(_gridHost, 1);
        grid.Children.Add(_gridHost);
        return grid;
    }

    private UIElement BuildTopBar()
    {
        var bar = new DockPanel { Background = Brushes.Transparent };
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 6, 0) };
        buttons.Children.Add(WinButton("\uE921", "最小化", () => WindowState = WindowState.Minimized, false));
        buttons.Children.Add(WinButton("\uE8BB", "关闭", Close, true));
        DockPanel.SetDock(buttons, Dock.Right);
        bar.Children.Add(buttons);
        _hintText = new TextBlock
        {
            FontSize = Ui.Fs(11.5), Foreground = Ui.BrMuted,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(16, 0, 8, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
        };
        bar.Children.Add(_hintText);
        bar.MouseLeftButtonDown += (s, e) =>
        {
            if (e.ButtonState != MouseButtonState.Pressed) return;
            try { DragMove(); } catch { }
        };
        return bar;
    }
}
