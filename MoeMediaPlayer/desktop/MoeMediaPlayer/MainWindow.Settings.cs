using System.Windows;
using System.Windows.Threading;

namespace MoeMediaPlayer;

public partial class MainWindow
{
    private sealed class UiSnapshot
    {
        public string Title = "";
        public string Meta = "";
        public string Cur = "0:00:00";
        public string Dur = "0:00:00";
        public string AudioTitle = "";
        public string AudioMeta = "";
        public string Display = "empty";
        public bool VideoOverridden;
        public double ProgressMax = 1;
        public double ProgressValue = 0;
        public bool Active;
        public bool Paused;
        public long PositionMs;
        public int CurrentIndex = -1;
    }

    /// <summary>应用设置页保存的偏好：主题 / 排版变化会重建界面并尽量保持当前播放进度（播放顺序由控制栏按钮即时保存）。</summary>
    public void ApplySettings(bool visualChanged, bool layoutChanged)
    {
        if (!visualChanged) return;
        RebuildForPrefs(layoutChanged);
    }

    private UiSnapshot CaptureSnapshot()
    {
        bool active = _engine != null && _engine.HasStarted && _engine.IsActive;
        return new UiSnapshot
        {
            Title = _currentTitle ?? "还没有播放内容",
            Meta = _currentMeta ?? "",
            Cur = _curTime?.Text ?? "0:00:00",
            Dur = _durTime?.Text ?? "0:00:00",
            AudioTitle = _audioTitle?.Text ?? "",
            AudioMeta = _audioMeta?.Text ?? "",
            Display = _displayState,
            VideoOverridden = _videoOverridden,
            ProgressMax = _seekBar?.Maximum ?? 1,
            ProgressValue = _seekBar?.Value ?? 0,
            Active = active,
            Paused = _engine?.IsPaused ?? false,
            PositionMs = active && _engine != null ? _engine.CurrentMs : 0,
            CurrentIndex = _currentIndex,
        };
    }

    private void RestoreSnapshot(UiSnapshot snap)
    {
        _currentTitle = snap.Title;
        _currentMeta = snap.Meta;
        if (_audioTitle != null) _audioTitle.Text = snap.AudioTitle;
        if (_audioMeta != null) _audioMeta.Text = snap.AudioMeta;
        if (_curTime != null) _curTime.Text = snap.Cur;
        if (_durTime != null) _durTime.Text = snap.Dur;
        if (_seekBar != null)
        {
            _seekBar.Maximum = snap.ProgressMax;
            _seekBar.Value = Math.Min(snap.ProgressMax, Math.Max(0, snap.ProgressValue));
        }
        if (snap.Display == "audio")
        {
            _displayState = "audio";
            _videoOverridden = false;
        }
        else if (snap.Display == "video")
        {
            _displayState = "video";
            _videoOverridden = snap.VideoOverridden;
        }
        else
        {
            _displayState = "empty";
            _videoOverridden = false;
        }
        ApplyDisplayMode();
        if (_displayState != "empty") LoadCoverForCurrent();
        UpdateTransportUi();
        UpdateSpeedUi();
    }

    private void RebuildForPrefs(bool layoutChanged)
    {
        var snap = CaptureSnapshot();
        _speedTimer?.Stop();
        _speedDragging = false;
        _timer?.Stop();
        _winampView?.SetPlaying(false);
        _vizView?.SetPlaying(false);
        CloseMorePopup();
        if (_volumePopup != null) _volumePopup.IsOpen = false;
        // 重建会重建原生视频宿主，先停止当前 ffplay；若正在播放，重建后按原位置与暂停状态恢复
        if (snap.Active) _engine?.Stop();

        Prefs.Apply();
        if (Application.Current != null)
        {
            Application.Current.Resources.MergedDictionaries.Clear();
            Application.Current.Resources.MergedDictionaries.Add(Ui.BuildStyles());
        }
        _layout = Layouts.Get(Prefs.Layout);
        MinWidth = _layout.MinWidth;
        MinHeight = _layout.MinHeight;
        Background = Ui.BrBg;
        FontSize = Ui.Fs(13.5);
        if (layoutChanged) ApplyLayoutWindowSize();
        BuildShell();
        InitializePlaylist();
        if (snap.Active && snap.CurrentIndex >= 0 && snap.CurrentIndex < _playlist.Count)
        {
            // 重新探测（命中缓存）并恢复播放位置 / 暂停状态（主题与排版变化不会丢失播放进度）
            PlayIndex(snap.CurrentIndex, snap.PositionMs, snap.Paused, snap.Display == "video" ? snap.VideoOverridden : (bool?)null);
        }
        else
        {
            RestoreSnapshot(snap);
        }
        Win11.Apply(this, true);
    }
}
