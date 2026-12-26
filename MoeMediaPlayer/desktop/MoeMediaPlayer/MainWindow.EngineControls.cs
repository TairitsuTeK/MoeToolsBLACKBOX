using System.Windows;
using System.Windows.Threading;

namespace MoeMediaPlayer;

public partial class MainWindow
{
    private void TogglePlay()
    {
        if (_engine == null)
        {
            MediaDialogs.Warn(this, "没有找到 FFmpeg（ffplay.exe），无法播放。");
            return;
        }
        if (_currentIndex < 0)
        {
            if (_playlist.Count > 0) PlayIndex(0);
            else OpenFiles();
            return;
        }
        if (!_engine.HasStarted || !_engine.IsActive)
        {
            if (_seekBar != null) _seekBar.Value = 0;
            if (_curTime != null) _curTime.Text = FormatTime(0);
            _displayState = _mediaIsVideo ? "video" : "audio";
            _videoOverridden = false;
            ApplyDisplayMode();
            _engine.SetVisualOnly(false);
            _engine.StartFrom(0);
            _timer.Start();
            UpdateTransportUi();
            UpdateVisualAnimations();
            return;
        }
        if (_engine.IsPaused)
        {
            _engine.Resume();
            _timer.Start();
        }
        else
        {
            _engine.Pause();
            _timer.Stop();
        }
        UpdateTransportUi();
        UpdateVisualAnimations();
    }

    private void StopPlayback()
    {
        _engine?.Stop();
        _timer.Stop();
        if (_seekBar != null) _seekBar.Value = 0;
        if (_curTime != null) _curTime.Text = FormatTime(0);
        if (_currentIndex >= 0)
        {
            _displayState = _mediaIsVideo ? "empty" : "audio";
            _videoOverridden = false;
        }
        ApplyDisplayMode();
        UpdateTransportUi();
    }

    private void ApplySeek(long ms)
    {
        if (_seekBar == null) return;
        long max = _durationMs > 0 ? _durationMs : (long)_seekBar.Maximum;
        ms = Math.Clamp(ms, 0, Math.Max(0, max));
        if (_curTime != null) _curTime.Text = FormatTime(ms);
        if (_engine != null && _engine.HasStarted) _engine.Seek(ms);
        UpdateMiniPlayerState();
    }

    private void SeekRelative(long deltaMs)
    {
        if (_engine == null || !_engine.HasStarted) return;
        long target = Math.Clamp(_engine.CurrentMs + deltaMs, 0, Math.Max(0, _durationMs));
        _engine.Seek(target);
        if (_seekBar != null) _seekBar.Value = Math.Min(_seekBar.Maximum, target);
        if (_curTime != null) _curTime.Text = FormatTime(target);
        UpdateMiniPlayerState();
    }

    private void ToggleMute()
    {
        _muted = !_muted;
        UpdateTransportUi();
        if (_engine != null && _engine.HasStarted) _engine.SetVolume(_volume, _muted);
    }

    private void ApplyVolumeChange()
    {
        if (_engine != null && _engine.HasStarted) _engine.SetVolume(_volume, _muted);
    }

    private void AdjustVolume(int delta)
    {
        int nv = Math.Clamp(_volume + delta, 0, 100);
        if (_volumeSlider != null) _volumeSlider.Value = nv;
        _volume = nv;
        UpdateMuteTooltip();
        ApplyVolumeChange();
    }

    private void TickPlayback()
    {
        if (_engine == null || !_engine.HasStarted) return;
        if (_seeking) return;
        long ms = _engine.CurrentMs;
        if (_seekBar != null)
        {
            double shown = Math.Min(_seekBar.Maximum, Math.Max(0, ms));
            if (Math.Abs(_seekBar.Value - shown) >= 20) _seekBar.Value = shown;
        }
        string t = FormatTime(ms);
        if (_curTime != null && _curTime.Text != t) _curTime.Text = t;
        bool pauseGlyph = _engine.IsActive && !_engine.IsPaused;
        if (_playBtn != null) PlaybackBar.SetGlyph(_playBtn, pauseGlyph ? PlaybackBar.GlyphPause : PlaybackBar.GlyphPlay);
        UpdateMiniPlayerState();
    }

    private void OnPlaybackEnded()
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (!IsLoaded) return;
            _timer.Stop();
            if (_seekBar != null) _seekBar.Value = _seekBar.Maximum;
            if (_curTime != null) _curTime.Text = FormatTime(_durationMs);
            UpdateTransportUi();
            UpdateVisualAnimations();
            if (_currentIndex < 0 || _currentIndex >= _playlist.Count) return;
            if (_playMode == PlayModes.Single)
            {
                // 单曲循环：从头重新播放当前曲目
                int replay = _currentIndex;
                Dispatcher.BeginInvoke(new Action(() => PlayIndex(replay)), DispatcherPriority.Background);
            }
            else if (_playMode == PlayModes.Shuffle)
            {
                // 随机播放：随机选取下一首（尽量不重复当前曲目）
                int next = PickShuffleNext();
                Dispatcher.BeginInvoke(new Action(() => PlayIndex(next)), DispatcherPriority.Background);
            }
            else if (_currentIndex < _playlist.Count - 1)
            {
                int next = _currentIndex + 1;
                Dispatcher.BeginInvoke(new Action(() => PlayIndex(next)), DispatcherPriority.Background);
            }
        }), DispatcherPriority.Background);
    }
}
