using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;

namespace MoeMediaPlayer;

/// <summary>置顶迷你悬浮播放窗：歌曲信息 + 可拖动进度条 + 播放控制，顶部可展开回主窗口。</summary>
public sealed partial class MiniPlayerWindow : Window
{
    private readonly Action _onTogglePlay, _onPrev, _onNext, _onShuffle, _onRepeat, _onExpand;
    private readonly Action<double> _onSeekCommit;
    private readonly TextBlock _title, _meta, _curTime, _durTime;
    private readonly MoeSeekBar _seek;
    private readonly Button _playBtn, _shuffleBtn, _repeatBtn;
    private bool _allowClose;
    private bool _isClosed;

    public bool IsSeekDragging { get; private set; }
    public bool IsClosed => _isClosed;

    public MiniPlayerWindow(Action onTogglePlay, Action onPrev, Action onNext, Action onShuffle, Action onRepeat, Action<double> onSeekCommit, Action onExpand)
    {
        _onTogglePlay = onTogglePlay;
        _onPrev = onPrev;
        _onNext = onNext;
        _onShuffle = onShuffle;
        _onRepeat = onRepeat;
        _onSeekCommit = onSeekCommit;
        _onExpand = onExpand;

        Title = "悬浮播放器 · 萌站播放器";
        Width = 420;
        Height = 160;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = false;
        ResizeMode = ResizeMode.NoResize;
        ShowInTaskbar = false;
        Topmost = true;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Background = PlaybackBar.Bg;
        FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
        FontSize = Ui.Fs(13);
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

        SourceInitialized += (s, e) => Win11.Apply(this, true, resizable: false);
        Closed += (s, e) => _isClosed = true;
        Closing += (s, e) =>
        {
            if (_allowClose) return;
            e.Cancel = true;
            _onExpand?.Invoke();
        };

        var grid = new Grid { Margin = new Thickness(12, 7, 12, 9) };
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        // 标题栏：可拖动移动，双击展开回主窗口；右侧为展开 / 关闭按钮
        var header = new Grid { Background = Brushes.Transparent, Height = 24 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var brand = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        brand.Children.Add(new Border
        {
            Width = 18, Height = 18, CornerRadius = new CornerRadius(6), Background = PlaybackBar.BgSoft,
            Child = new TextBlock { Text = "♪", FontSize = 11, Foreground = PlaybackBar.Accent, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        });
        brand.Children.Add(new TextBlock { Text = "悬浮播放器", FontSize = Ui.Fs(11), Foreground = PlaybackBar.Muted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) });
        header.Children.Add(brand);
        var actions = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        actions.Children.Add(PlaybackBar.IconButton("\uE740", "展开回主窗口", () => _onExpand?.Invoke(), 26, 12));
        actions.Children.Add(PlaybackBar.IconButton("\uE8BB", "关闭悬浮窗并返回主窗口", () => _onExpand?.Invoke(), 26, 10));
        Grid.SetColumn(actions, 1);
        header.Children.Add(actions);
        header.MouseLeftButtonDown += (s, e) =>
        {
            if (e.ButtonState != MouseButtonState.Pressed) return;
            if (e.ClickCount == 2)
            {
                _onExpand?.Invoke();
                return;
            }
            try { DragMove(); } catch { }
        };
        grid.Children.Add(header);

        var info = new StackPanel { Margin = new Thickness(0, 2, 0, 0) };
        _title = new TextBlock { Text = "还没有播放内容", FontSize = Ui.Fs(13.5), FontWeight = FontWeights.SemiBold, Foreground = PlaybackBar.Text, TextTrimming = TextTrimming.CharacterEllipsis };
        _meta = new TextBlock { Text = "", FontSize = Ui.Fs(10.5), Foreground = PlaybackBar.Muted, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 1, 0, 0) };
        info.Children.Add(_title);
        info.Children.Add(_meta);
        Grid.SetRow(info, 1);
        grid.Children.Add(info);

        var seekRow = new Grid { Margin = new Thickness(0, 2, 0, 0) };
        seekRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        seekRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        seekRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        _curTime = new TextBlock { Text = "0:00:00", FontSize = Ui.Fs(11), Foreground = PlaybackBar.Text, VerticalAlignment = VerticalAlignment.Center, MinWidth = 48 };
        _durTime = new TextBlock { Text = "0:00:00", FontSize = Ui.Fs(10), Foreground = PlaybackBar.Muted, VerticalAlignment = VerticalAlignment.Center, MinWidth = 48, TextAlignment = TextAlignment.Right };
        _seek = new MoeSeekBar { Height = 22, Margin = new Thickness(6, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center };
        _seek.SeekStarted += () => { IsSeekDragging = true; };
        _seek.SeekPreview += ms => { _curTime.Text = MainWindow.FormatTime((long)ms); };
        _seek.SeekCompleted += ms =>
        {
            IsSeekDragging = false;
            _onSeekCommit?.Invoke(ms);
        };
        Grid.SetColumn(_seek, 1);
        Grid.SetColumn(_durTime, 2);
        seekRow.Children.Add(_curTime);
        seekRow.Children.Add(_seek);
        seekRow.Children.Add(_durTime);
        Grid.SetRow(seekRow, 2);
        grid.Children.Add(seekRow);

        var controls = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 3, 0, 0) };
        _shuffleBtn = PlaybackBar.IconButton(PlaybackBar.GlyphShuffle, "随机播放", () => _onShuffle?.Invoke(), 28, 14);
        controls.Children.Add(_shuffleBtn);
        controls.Children.Add(PlaybackBar.IconButton(PlaybackBar.GlyphPrev, "上一项", () => _onPrev?.Invoke(), 28, 14));
        _playBtn = PlaybackBar.CircleButton(PlaybackBar.GlyphPlay, "播放 / 暂停", () => _onTogglePlay?.Invoke(), 38, 15);
        _playBtn.Margin = new Thickness(4, 0, 4, 0);
        controls.Children.Add(_playBtn);
        controls.Children.Add(PlaybackBar.IconButton(PlaybackBar.GlyphNext, "下一项", () => _onNext?.Invoke(), 28, 14));
        _repeatBtn = PlaybackBar.IconButton(PlaybackBar.GlyphRepeat, "单曲循环", () => _onRepeat?.Invoke(), 28, 14);
        controls.Children.Add(_repeatBtn);
        Grid.SetRow(controls, 3);
        grid.Children.Add(controls);

        Content = new Border { Background = PlaybackBar.Bg, BorderBrush = PlaybackBar.Edge, BorderThickness = new Thickness(1), Child = grid };
    }
}