using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;

namespace MoeMediaPlayer;

public partial class MainWindow
{
    /// <summary>
    /// 播放控制区域：按根目录 2.png 设计 —— 深色圆角面板，
    /// 上方一行「当前时间 + 细长进度条 + 总时长」，下方为居中的圆形播放键与图标按钮、右侧音量 / 播放样式 / 更多。
    /// 控制栏不再显示文件名与媒体参数（曲目名仍在播放列表 / 悬浮窗中显示）。
    /// </summary>
    private Border BuildControls()
    {
        var card = new Border
        {
            Background = PlaybackBar.Bg,
            BorderBrush = PlaybackBar.Edge,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(16),
            Padding = new Thickness(14, 8, 14, 8),
        };
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // 进度行：当前时间（左）+ 进度条 + 总时长（右）
        var prog = new Grid { Margin = new Thickness(0, 2, 0, 0) };
        prog.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        prog.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        prog.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _curTime = new TextBlock
        {
            Text = "0:00:00", FontSize = Ui.Fs(12.5), Foreground = PlaybackBar.Text,
            VerticalAlignment = VerticalAlignment.Center, MinWidth = 58,
        };
        prog.Children.Add(_curTime);

        _seekBar = new MoeSeekBar { Height = 28, Margin = new Thickness(10, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(_seekBar, "播放进度");
        _seekBar.SeekStarted += () => { _seeking = true; };
        _seekBar.SeekPreview += ms =>
        {
            if (_curTime != null) _curTime.Text = FormatTime((long)ms);
        };
        _seekBar.SeekCompleted += ms =>
        {
            _seeking = false;
            ApplySeek((long)ms);
        };
        Grid.SetColumn(_seekBar, 1);
        prog.Children.Add(_seekBar);

        _durTime = new TextBlock
        {
            Text = "0:00:00", FontSize = Ui.Fs(11), Foreground = PlaybackBar.Muted,
            VerticalAlignment = VerticalAlignment.Center, MinWidth = 54, TextAlignment = TextAlignment.Right,
        };
        Grid.SetColumn(_durTime, 2);
        prog.Children.Add(_durTime);
        Grid.SetRow(prog, 0);
        grid.Children.Add(prog);

        // 播放控制行（2.png 风格；倍速与同步提高音调位于右下角「…」弹出面板中）
        var trans = BuildTransportRow();
        Grid.SetRow(trans, 1);
        grid.Children.Add(trans);

        card.Child = grid;
        return card;
    }
}
