namespace MoeMediaPlayer;

public partial class MainWindow
{
    private void SetPlayMode(string mode)
    {
        mode = PlayModes.Normalize(mode);
        if (mode == _playMode)
        {
            UpdatePlayModeUi();
            return;
        }
        _playMode = mode;
        _shuffleHistory.Clear();
        Prefs.PlayMode = _playMode;
        Prefs.Save();
        UpdatePlayModeUi();
    }

    private void ToggleShuffle() => SetPlayMode(_playMode == PlayModes.Shuffle ? PlayModes.Sequence : PlayModes.Shuffle);

    private void ToggleRepeat() => SetPlayMode(_playMode == PlayModes.Single ? PlayModes.Sequence : PlayModes.Single);

    private void UpdatePlayModeUi()
    {
        if (_shuffleBtn == null || _repeatBtn == null) return;
        bool shuffle = _playMode == PlayModes.Shuffle;
        bool single = _playMode == PlayModes.Single;
        PlaybackBar.SetIconActive(_shuffleBtn, shuffle);
        PlaybackBar.SetIconActive(_repeatBtn, single);
        PlaybackBar.SetGlyph(_repeatBtn, single ? PlaybackBar.GlyphRepeatOne : PlaybackBar.GlyphRepeat);
        _shuffleBtn.ToolTip = shuffle ? "当前：随机播放（点击关闭）" : "随机播放";
        _repeatBtn.ToolTip = single ? "当前：单曲循环（点击关闭）" : "单曲循环";
        UpdateMiniPlayerState();
    }

    private int PickShuffleNext()
    {
        int count = _playlist.Count;
        if (count == 0) return -1;
        if (count == 1) return 0;
        int next = _currentIndex;
        for (int guard = 0; guard < 100 && next == _currentIndex; guard++) next = _rng.Next(count);
        if (next == _currentIndex) next = (_currentIndex + 1) % count;
        if (_currentIndex >= 0 && _currentIndex < count)
        {
            _shuffleHistory.Add(_currentIndex);
            if (_shuffleHistory.Count > 256) _shuffleHistory.RemoveAt(0);
        }
        return next;
    }

    private int PickShufflePrev()
    {
        while (_shuffleHistory.Count > 0)
        {
            int idx = _shuffleHistory[^1];
            _shuffleHistory.RemoveAt(_shuffleHistory.Count - 1);
            if (idx >= 0 && idx < _playlist.Count && idx != _currentIndex) return idx;
        }
        int count = _playlist.Count;
        if (count == 0) return -1;
        if (count == 1) return 0;
        int prev = _currentIndex;
        for (int guard = 0; guard < 100 && prev == _currentIndex; guard++) prev = _rng.Next(count);
        if (prev == _currentIndex) prev = (_currentIndex - 1 + count) % count;
        return prev;
    }

    private void OpenSettings()
    {
        SettingsDialog.Show(this);
    }
}
