using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MoeMediaPlayer;

public partial class MainWindow
{
    /// <summary>按当前媒体类型 / 播放样式 / 视频覆盖状态统一更新显示区域（视频宿主尺寸、空状态、音频舞台）。</summary>
    private void ApplyDisplayMode()
    {
        bool showEmpty = _displayState == "empty";
        bool showVideo = _displayState == "video" && !_videoOverridden;
        bool showAudioVisual = _displayState == "audio" || (_displayState == "video" && _videoOverridden);

        if (_surface != null)
        {
            if (showVideo)
            {
                _surface.HorizontalAlignment = HorizontalAlignment.Stretch;
                _surface.VerticalAlignment = VerticalAlignment.Stretch;
                _surface.Width = double.NaN;
                _surface.Height = double.NaN;
            }
            else
            {
                _surface.HorizontalAlignment = HorizontalAlignment.Left;
                _surface.VerticalAlignment = VerticalAlignment.Top;
                _surface.Width = 0;
                _surface.Height = 0;
            }
        }

        if (showVideo)
        {
            UpdateLayout();
            if (_surface != null && _surface.HostHandle != IntPtr.Zero) _engine?.AttachHost(_surface.HostHandle);
            _engine?.FitToHost();
        }

        if (_emptyPanel != null) _emptyPanel.Visibility = showEmpty ? Visibility.Visible : Visibility.Collapsed;
        if (_audioPanel != null) _audioPanel.Visibility = showAudioVisual ? Visibility.Visible : Visibility.Collapsed;
        if (showAudioVisual) ApplyVisualStage();
        UpdateVisualAnimations();
    }

    private void ApplyVisualStage()
    {
        if (_coverView == null) return;
        var style = VisualStyles.Normalize(_visualStyle);
        _coverView.Visibility = style == VisualStyles.Cover ? Visibility.Visible : Visibility.Collapsed;
        _discView.Visibility = style == VisualStyles.Disc ? Visibility.Visible : Visibility.Collapsed;
        _vizView.Visibility = style == VisualStyles.Waveform ? Visibility.Visible : Visibility.Collapsed;
        _winampView.Visibility = style == VisualStyles.Winamp ? Visibility.Visible : Visibility.Collapsed;
        UpdateVisualAnimations();
    }

    private void UpdateVisualAnimations()
    {
        bool playing = _engine != null && _engine.IsActive && !_engine.IsPaused;
        bool audioVisible = _audioPanel != null && _audioPanel.Visibility == Visibility.Visible;
        var style = VisualStyles.Normalize(_visualStyle);
        bool winamp = audioVisible && style == VisualStyles.Winamp;
        _winampView?.SetPlaying(playing && winamp);
        bool viz = audioVisible && style == VisualStyles.Waveform;
        _vizView?.SetPlaying(playing && viz);
    }

    /// <summary>清空当前封面并回到默认播放器封面（同时重置已显示封面的曲目路径）。</summary>
    private void ClearCover()
    {
        _coverPath = null;
        SetCover(null);
    }

    /// <summary>异步读取当前曲目的歌曲封面（读取标签 / 图片在后台线程，完成后回到 UI 线程更新）。</summary>
    private void LoadCoverForCurrent()
    {
        if (_coverImage == null) return;
        var path = _currentIndex >= 0 && _currentIndex < _playlist.Count ? _playlist[_currentIndex].Path : null;
        long token = ++_coverToken;
        if (string.IsNullOrEmpty(path))
        {
            _coverPath = null;
            SetCover(null);
            return;
        }
        // 切到新曲目时先清掉上一首的封面（回到默认播放器封面），避免新曲目没有封面时仍显示旧图；
        // 同一曲目重新加载（如切换样式 / 主题重建）则保留当前封面，避免闪烁
        if (!string.Equals(_coverPath, path, StringComparison.OrdinalIgnoreCase))
        {
            _coverPath = path;
            SetCover(null);
        }
        Task.Run(() =>
        {
            var img = CoverArt.Load(path);
            if (Dispatcher.HasShutdownStarted || Dispatcher.HasShutdownFinished) return;
            try
            {
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (token != _coverToken) return;
                    // 二次校验当前曲目，防止快速切歌时把旧曲目的封面画到新曲目上
                    var current = _currentIndex >= 0 && _currentIndex < _playlist.Count ? _playlist[_currentIndex].Path : null;
                    if (!string.Equals(current, path, StringComparison.OrdinalIgnoreCase))
                    {
                        SetCover(null);
                        return;
                    }
                    SetCover(img);
                }), DispatcherPriority.Background);
            }
            catch { }
        });
    }

    private void SetCover(BitmapSource img)
    {
        if (_coverImage == null) return;
        if (img == null)
        {
            // 没有封面：隐藏封面层并显示默认播放器封面占位（并丢弃旧画刷）
            _coverImage.Background = null;
            _coverImage.Visibility = Visibility.Collapsed;
            if (_coverFallback != null) _coverFallback.Visibility = Visibility.Visible;
            return;
        }
        var brush = new ImageBrush(img)
        {
            Stretch = Stretch.UniformToFill,
            AlignmentX = AlignmentX.Center,
            AlignmentY = AlignmentY.Center,
        };
        brush.Freeze();
        _coverImage.Background = brush;
        _coverImage.Visibility = Visibility.Visible;
        if (_coverFallback != null) _coverFallback.Visibility = Visibility.Collapsed;
    }
}
