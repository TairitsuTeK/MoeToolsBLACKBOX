using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

namespace MoeMediaPlayer;

public partial class MainWindow
{
    private void OpenVisualStyleMenu(FrameworkElement anchor)
    {
        var menu = BuildVisualStyleMenu();
        menu.PlacementTarget = anchor;
        menu.Placement = PlacementMode.Top;
        menu.IsOpen = true;
    }

    private void OpenMoreMenu(FrameworkElement anchor)
    {
        if (_morePopup == null) return;
        if (_morePopup.IsOpen)
        {
            CloseMorePopup();
            return;
        }
        // 点击「…」按钮关闭弹层时，PreviewMouseDown 会先关闭弹层并记录时刻，忽略随后同一次点击的 Click
        if (Environment.TickCount64 - _moreLastClosedTick < 220) return;
        _morePopup.IsOpen = true;
    }

    private ContextMenu BuildVisualStyleMenu()
    {
        var menu = new ContextMenu();
        FillVisualStyleMenu(menu);
        return menu;
    }

    private void FillVisualStyleMenu(ContextMenu menu)
    {
        if (menu == null) return;
        menu.Items.Clear();

        var head = new MenuItem { Header = "播放样式", IsEnabled = false };
        menu.Items.Add(head);

        bool videoPlaying = _displayState == "video";
        bool videoShowing = videoPlaying && !_videoOverridden;

        if (videoPlaying)
        {
            var video = new MenuItem { Header = (videoShowing ? "✓ " : "    ") + "视频画面" };
            video.Click += (s, e) => SetVideoPicture();
            menu.Items.Add(video);
        }

        foreach (var style in new[] { VisualStyles.Cover, VisualStyles.Disc, VisualStyles.Waveform, VisualStyles.Winamp })
        {
            var st = style;
            bool active = _visualStyle == style && !videoShowing;
            var item = new MenuItem { Header = (active ? "✓ " : "    ") + VisualStyles.Label(style) };
            item.Click += (s, e) => SetVisualStyle(st);
            menu.Items.Add(item);
        }
    }

    /// <summary>切换音频播放区域的可视化样式（歌曲封面 / 水色唱片 / 现代音频可视化 / 经典频谱）。</summary>
    private void SetVisualStyle(string style)
    {
        style = VisualStyles.Normalize(style);
        _visualStyle = style;
        Prefs.VisualStyle = style;
        Prefs.Save();

        if (_displayState == "video")
        {
            // 视频播放时选择可视化样式：引擎切换为仅音频（-vn -nodisp），隐藏视频画面，降低解码开销
            _videoOverridden = true;
            _engine?.SetVisualOnly(true);
        }
        ApplyDisplayMode();
        if (style == VisualStyles.Cover && (_displayState == "audio" || _videoOverridden)) LoadCoverForCurrent();
    }

    /// <summary>视频播放时切回视频画面。</summary>
    private void SetVideoPicture()
    {
        if (_displayState != "video") return;
        _videoOverridden = false;
        _engine?.SetVisualOnly(false);
        ApplyDisplayMode();
    }
}
