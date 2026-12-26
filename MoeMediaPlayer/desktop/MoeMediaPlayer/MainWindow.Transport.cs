using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MoeMediaPlayer;

public partial class MainWindow
{
    /// <summary>
    /// 2.png 风格的播放控制行：居中「随机、上一项、圆形播放键、下一项、单曲循环」，
    /// 右侧「音量（悬停显示音量条）、播放样式、更多」。
    /// </summary>
    private UIElement BuildTransportRow()
    {
        var m = _layout;
        double iconSize = m.BarIconSize;
        double glyphSize = m.BarGlyphSize;

        var row = new Grid { Margin = new Thickness(0, 4, 0, 2) };

        var center = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        };

        _shuffleBtn = PlaybackBar.IconButton(PlaybackBar.GlyphShuffle, "随机播放", ToggleShuffle, iconSize, glyphSize);
        _shuffleBtn.Margin = new Thickness(0, 0, 2, 0);
        center.Children.Add(_shuffleBtn);

        var prev = PlaybackBar.IconButton(PlaybackBar.GlyphPrev, "上一项", PrevTrack, iconSize, glyphSize);
        prev.Margin = new Thickness(0, 0, 2, 0);
        center.Children.Add(prev);

        _playBtn = PlaybackBar.CircleButton(PlaybackBar.GlyphPlay, "播放 / 暂停（空格）", TogglePlay, m.PlayDiameter, glyphSize + 4);
        _playBtn.Margin = new Thickness(4, 0, 4, 0);
        center.Children.Add(_playBtn);

        var next = PlaybackBar.IconButton(PlaybackBar.GlyphNext, "下一项", NextTrack, iconSize, glyphSize);
        next.Margin = new Thickness(2, 0, 0, 0);
        center.Children.Add(next);

        _repeatBtn = PlaybackBar.IconButton(PlaybackBar.GlyphRepeat, "单曲循环", ToggleRepeat, iconSize, glyphSize);
        _repeatBtn.Margin = new Thickness(2, 0, 0, 0);
        center.Children.Add(_repeatBtn);

        row.Children.Add(center);

        var right = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Center,
        };

        _muteBtn = PlaybackBar.IconButton(PlaybackBar.GlyphVolume, "静音 / 取消静音（M）", ToggleMute, iconSize, glyphSize);
        _muteBtn.MouseEnter += (s, e) => ShowVolumePopup();
        _muteBtn.MouseLeave += (s, e) => ScheduleHideVolumePopup();
        right.Children.Add(_muteBtn);

        _styleBtn = PlaybackBar.CustomIconButton(BuildPipIcon(), "悬浮窗播放（迷你播放器，可展开回主窗口）", ToggleFloatingMode, iconSize);
        _styleBtn.Margin = new Thickness(2, 0, 0, 0);
        right.Children.Add(_styleBtn);

        Button moreBtn = null;
        moreBtn = PlaybackBar.IconButton(PlaybackBar.GlyphMore, "更多（倍速 / 同步提高音调 / 停止 / 设置）", () => OpenMoreMenu(moreBtn), iconSize, glyphSize);
        moreBtn.Margin = new Thickness(2, 0, 0, 0);
        right.Children.Add(moreBtn);

        row.Children.Add(right);
        BuildVolumePopup();
        row.Children.Add(_volumePopup);
        BuildMorePopup(moreBtn);
        row.Children.Add(_morePopup);

        UpdatePlayModeUi();
        UpdateTransportUi();
        return row;
    }

    /// <summary>2.png 右侧的小窗 / 画中画风格图标（矢量绘制，避免字体图标缺字）。</summary>
    private static UIElement BuildPipIcon()
    {
        var g = new Grid { Width = 18, Height = 15 };
        g.Children.Add(new Border
        {
            BorderBrush = PlaybackBar.Text, BorderThickness = new Thickness(1.5), CornerRadius = new CornerRadius(3),
        });
        g.Children.Add(new Border
        {
            Width = 8, Height = 6, Background = PlaybackBar.Text, CornerRadius = new CornerRadius(1.5),
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 2.5, 2.5),
        });
        return g;
    }
}
