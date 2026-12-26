using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MoeMediaPlayer;

public partial class MainWindow
{
    private Grid BuildContent()
    {
        var m = _layout;
        var root = new Grid { Margin = new Thickness(m.RootMarginX, m.RootMarginTop, m.RootMarginX, m.RootMarginBottom) };
        root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var header = new DockPanel { Margin = new Thickness(2, 0, 2, m.HeaderGap) };
        var brand = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        var logoSize = m.LogoSize;
        brand.Children.Add(new Border
        {
            Width = logoSize, Height = logoSize, CornerRadius = new CornerRadius(logoSize * 0.33), Background = Ui.BrGrad,
            Child = new TextBlock { Text = "♪", Foreground = Brushes.White, FontSize = Math.Round(logoSize * 0.55), FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        });
        var title = Ui.Text("萌站播放器", m.HeaderTitleSize, Ui.BrText, bold: true);
        title.Margin = new Thickness(9, 0, 0, 0);
        brand.Children.Add(title);
        if (m.ShowSubtitle)
        {
            var sub = Ui.Text("MoeMediaPlayer · 简洁水色系媒体播放器 · FFmpeg 全格式解码", 11.5, Ui.BrMuted);
            sub.Margin = new Thickness(12, 2, 0, 0);
            brand.Children.Add(sub);
        }
        DockPanel.SetDock(brand, Dock.Left);
        header.Children.Add(brand);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        var openFolder = Ui.Btn("📂 打开文件夹", false, OpenFolder, small: true);
        AutomationProperties.SetName(openFolder, "打开文件夹");
        openFolder.Margin = new Thickness(0, 0, 6, 0);
        actions.Children.Add(openFolder);
        var openFile = Ui.Btn("＋ 打开文件", true, OpenFiles, small: true);
        AutomationProperties.SetName(openFile, "打开文件");
        openFile.Margin = new Thickness(0, 0, 6, 0);
        actions.Children.Add(openFile);
        var settings = Ui.Btn("⚙ 设置", false, OpenSettings, small: true);
        AutomationProperties.SetName(settings, "⚙ 设置");
        settings.ToolTip = "打开设置页面（深浅色主题 / 排版预设，Ctrl+,）";
        actions.Children.Add(settings);
        DockPanel.SetDock(actions, Dock.Right);
        header.Children.Add(actions);
        root.Children.Add(header);

        var main = new Grid();
        main.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        main.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(m.PlaylistWidth) });
        Grid.SetRow(main, 1);
        root.Children.Add(main);

        var left = new Grid { Margin = new Thickness(0, 0, m.ColumnGap, 0) };
        left.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var display = BuildDisplay();
        left.Children.Add(display);
        var controls = BuildControls();
        Grid.SetRow(controls, 1);
        controls.Margin = new Thickness(0, m.SectionGap, 0, 0);
        left.Children.Add(controls);
        main.Children.Add(left);

        var playlist = BuildPlaylistPanel();
        Grid.SetColumn(playlist, 1);
        main.Children.Add(playlist);
        return root;
    }

    private Border BuildDisplay()
    {
        // 注意：含 HwndHost 的父级不要加 Effect/Opacity，否则原生子窗口无法正常显示
        var card = new Border
        {
            CornerRadius = new CornerRadius(_layout.DisplayRadius),
            Background = new SolidColorBrush(Color.FromRgb(0x16, 0x1A, 0x26)),
            BorderBrush = PlaybackBar.Edge, BorderThickness = new Thickness(1), ClipToBounds = true,
        };
        var grid = new Grid();
        // 每次重建界面都创建新的原生宿主，避免复用已销毁的 HwndHost
        _surface = new MediaSurface();
        // 始终保留原生窗口句柄（初始尺寸为 0，不遮挡空状态 / 音频占位）；播放视频时再铺满
        _surface.HorizontalAlignment = HorizontalAlignment.Left;
        _surface.VerticalAlignment = VerticalAlignment.Top;
        _surface.Width = 0;
        _surface.Height = 0;
        _surface.SizeChanged += (s, e) => _engine?.FitToHost();
        _surface.HandleReady += h => _engine?.AttachHost(h);
        grid.Children.Add(_surface);

        _emptyPanel = new Border
        {
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Background = Brushes.Transparent,
            Child = BuildEmptyHint(),
        };
        grid.Children.Add(_emptyPanel);

        _audioPanel = BuildAudioVisualPanel();
        grid.Children.Add(_audioPanel);
        card.Child = grid;

        // 右键播放区域选择播放样式（歌曲封面 / 水色唱片 / 现代音频可视化 / 经典频谱 / 视频画面）
        card.ContextMenu = BuildVisualStyleMenu();
        card.ContextMenuOpening += (s, e) => FillVisualStyleMenu(card.ContextMenu as ContextMenu);
        return card;
    }
}
