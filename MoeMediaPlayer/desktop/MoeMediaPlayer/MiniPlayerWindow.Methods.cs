namespace MoeMediaPlayer;

public sealed partial class MiniPlayerWindow
{
    /// <summary>由主窗口关闭悬浮窗时调用（不再触发“返回主窗口”）。</summary>
    public void ForceClose()
    {
        _allowClose = true;
        Close();
    }

    public void SetTrack(string title, string meta)
    {
        if (_title.Text != title) _title.Text = title ?? "";
        if (_meta.Text != meta) _meta.Text = meta ?? "";
    }

    public void SetPlaying(bool playing)
        => PlaybackBar.SetGlyph(_playBtn, playing ? PlaybackBar.GlyphPause : PlaybackBar.GlyphPlay);

    public void SetPlayMode(string mode)
    {
        mode = PlayModes.Normalize(mode);
        bool shuffle = mode == PlayModes.Shuffle;
        bool single = mode == PlayModes.Single;
        PlaybackBar.SetIconActive(_shuffleBtn, shuffle);
        PlaybackBar.SetIconActive(_repeatBtn, single);
        PlaybackBar.SetGlyph(_repeatBtn, single ? PlaybackBar.GlyphRepeatOne : PlaybackBar.GlyphRepeat);
    }

    public void SetProgress(double max, double value, string cur, string dur)
    {
        if (Math.Abs(_seek.Maximum - max) > 0.0001) _seek.Maximum = max;
        _seek.Value = value;
        if (_curTime.Text != cur) _curTime.Text = cur;
        if (_durTime.Text != dur) _durTime.Text = dur;
    }
}
