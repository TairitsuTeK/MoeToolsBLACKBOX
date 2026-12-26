namespace MoeMediaPlayer;

public partial class MainWindow
{
    private void ResetPlayerView()
    {
        _timer?.Stop();
        _durationMs = 0;
        _coverToken++;
        ClearCover();
        _vizView?.SetTrack("");
        _winampView?.SetTrack("");
        _currentTitle = "还没有播放内容";
        _currentMeta = "打开一个视频或音频文件，支持 FFmpeg 全格式解码";
        if (_seekBar != null)
        {
            _seekBar.Maximum = 1;
            _seekBar.Value = 0;
        }
        if (_curTime != null) _curTime.Text = FormatTime(0);
        if (_durTime != null) _durTime.Text = FormatTime(0);
        _displayState = "empty";
        _mediaIsVideo = false;
        _videoOverridden = false;
        ApplyDisplayMode();
        UpdateTransportUi();
    }

    private void UpdateTransportUi()
    {
        bool showPause = _engine != null && _engine.IsActive && !_engine.IsPaused;
        if (_playBtn != null) PlaybackBar.SetGlyph(_playBtn, showPause ? PlaybackBar.GlyphPause : PlaybackBar.GlyphPlay);
        if (_muteBtn != null)
        {
            PlaybackBar.SetGlyph(_muteBtn, _muted ? PlaybackBar.GlyphMute : PlaybackBar.GlyphVolume);
            UpdateMuteTooltip();
        }
        UpdateMiniPlayerState();
    }
}
