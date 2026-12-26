using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MoeMediaPlayer;

public partial class MainWindow
{
    private UIElement BuildEmptyHint()
    {
        var m = _layout;
        var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, MaxWidth = 620 };
        var emptyLogo = Math.Max(54, m.DiscSize * 0.56);
        sp.Children.Add(new Border
        {
            Width = emptyLogo, Height = emptyLogo, CornerRadius = new CornerRadius(emptyLogo / 2), Background = new SolidColorBrush(Color.FromRgb(0x22, 0x2A, 0x3E)),
            HorizontalAlignment = HorizontalAlignment.Center,
            Child = new TextBlock { Text = "✦", Foreground = new SolidColorBrush(Color.FromRgb(0x7F, 0xD6, 0xF0)), FontSize = Math.Round(emptyLogo * 0.38), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        });
        sp.Children.Add(new TextBlock { Text = "拖入视频或音频到这里开始播放", Foreground = PlaybackBar.Text, FontSize = Ui.Fs(17), FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, m.ShowSubtitle ? 16 : 10, 0, 0) });
        sp.Children.Add(new TextBlock
        {
            Text = "支持 MP4 · MKV · AVI · MOV · FLV · WEBM · TS 等视频，MP3 · FLAC · WAV · AAC · OGG · APE 等音频",
            Foreground = new SolidColorBrush(Color.FromRgb(0x9C, 0xBC, 0xCB)), FontSize = Ui.Fs(12), TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 8, 0, 0),
        });
        if (m.ShowSubtitle)
        {
            sp.Children.Add(new TextBlock
            {
                Text = "点击右上角「打开文件 / 打开文件夹」，或把文件拖进窗口；右键播放区域可切换播放样式",
                Foreground = new SolidColorBrush(Color.FromRgb(0x7C, 0x9A, 0xAC)), FontSize = Ui.Fs(11.5), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 0),
            });
        }
        return sp;
    }

    /// <summary>音频播放区域：舞台可切换 歌曲封面 / 水色唱片 / 现代音频可视化 / 经典频谱，下方统一显示标题与元数据。</summary>
    private Border BuildAudioVisualPanel()
    {
        var m = _layout;
        var host = new Border { Background = Brushes.Transparent, Visibility = Visibility.Collapsed };
        var grid = new Grid { Margin = new Thickness(m.ShowSubtitle ? 22 : 16, m.ShowSubtitle ? 14 : 10, m.ShowSubtitle ? 22 : 16, m.ShowSubtitle ? 12 : 8) };
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var stage = new Grid { MinHeight = 88 };
        _coverView = BuildCoverView();
        stage.Children.Add(_coverView);
        _discView = BuildDiscView();
        _discView.Visibility = Visibility.Collapsed;
        stage.Children.Add(_discView);
        _vizView = new AudioVisualizerView { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 4, 0, 6), MinHeight = 84 };
        stage.Children.Add(_vizView);
        _winampView = new WinampView { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 4, 0, 6), MinHeight = 84 };
        stage.Children.Add(_winampView);
        grid.Children.Add(stage);

        _audioTitle = new TextBlock
        {
            Text = "", Foreground = Brushes.White, FontSize = Ui.Fs(16), FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 10, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 560,
        };
        Grid.SetRow(_audioTitle, 1);
        grid.Children.Add(_audioTitle);

        _audioMeta = new TextBlock
        {
            Text = "", Foreground = new SolidColorBrush(Color.FromRgb(0xA8, 0xC8, 0xD6)), FontSize = Ui.Fs(11.5),
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0),
            TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 560,
        };
        Grid.SetRow(_audioMeta, 2);
        grid.Children.Add(_audioMeta);

        host.Child = grid;
        return host;
    }
}
