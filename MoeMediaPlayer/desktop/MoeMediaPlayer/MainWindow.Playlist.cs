using System.Windows;
using System.Windows.Controls;

namespace MoeMediaPlayer;

public partial class MainWindow
{
    private Border BuildPlaylistPanel()
    {
        var m = _layout;
        var card = new Border
        {
            Background = Ui.BrPanel, BorderBrush = Ui.BrBorder, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(m.CardRadius),
            Padding = new Thickness(m.CardPaddingH, m.CardPaddingV, Math.Max(6, m.CardPaddingH - 2), m.CardPaddingV),
        };
        var dock = new DockPanel();
        var head = new DockPanel { Margin = new Thickness(0, 0, 4, m.SectionGap * 0.8) };
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        titleRow.Children.Add(Ui.Text("播放列表", m.ShowSpeedState ? 15 : 14, Ui.BrText, bold: true));
        _listCount = Ui.Text("0 项", 11, Ui.BrMuted);
        _listCount.Margin = new Thickness(8, 1, 0, 0);
        titleRow.Children.Add(_listCount);
        DockPanel.SetDock(titleRow, Dock.Left);
        head.Children.Add(titleRow);
        var clear = Ui.Btn("清空", false, ClearPlaylist, small: true);
        clear.HorizontalAlignment = HorizontalAlignment.Right;
        DockPanel.SetDock(clear, Dock.Right);
        head.Children.Add(clear);
        DockPanel.SetDock(head, Dock.Top);
        dock.Children.Add(head);

        var body = new Grid();
        _listEmpty = new TextBlock
        {
            Text = "还没有媒体\n打开文件 / 文件夹，或把音视频拖进窗口",
            FontSize = Ui.Fs(12), Foreground = Ui.BrMuted, TextAlignment = TextAlignment.Center, TextWrapping = TextWrapping.Wrap,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 24, 10, 24),
        };
        body.Children.Add(_listEmpty);
        _listPanel = new StackPanel { Margin = new Thickness(0, 0, 4, 0) };
        body.Children.Add(new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = _listPanel, Padding = new Thickness(0),
        });
        dock.Children.Add(body);
        card.Child = dock;
        return card;
    }

    private void InitializePlaylist()
    {
        // 界面重建后旧的播放列表行引用已失效，强制重新构建行
        _listRows.Clear();
        _renderedPlaylistVersion = -1;
        RefreshPlaylist();
    }
}
