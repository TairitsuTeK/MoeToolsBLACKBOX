using System.Windows;

namespace MoeMediaPlayer;

public partial class MainWindow
{
    private MiniPlayerWindow _miniPlayer;
    private bool _isFloatingMode;
    private WindowState _floatRestoreState = WindowState.Normal;
    private Rect _floatRestoreBounds;

    /// <summary>切换「悬浮窗播放」（音量右侧的 PiP 图标按钮）。</summary>
    private void ToggleFloatingMode()
    {
        if (_isFloatingMode) ExitFloatingMode();
        else EnterFloatingMode();
    }

    private void EnterFloatingMode()
    {
        // 已关闭的 WPF 窗口不能再次 Show：复用隐藏的悬浮窗，若已关闭则重新创建
        if (_miniPlayer == null || _miniPlayer.IsClosed)
        {
            _miniPlayer = new MiniPlayerWindow(TogglePlay, PrevTrack, NextTrack, ToggleShuffle, ToggleRepeat, SeekFromMini, ExitFloatingMode);
        }
        _floatRestoreState = WindowState == WindowState.Maximized ? WindowState.Maximized : WindowState.Normal;
        _floatRestoreBounds = WindowState == WindowState.Normal
            ? new Rect(Left, Top, Width, Height)
            : RestoreBounds;
        if (_floatRestoreBounds.IsEmpty || double.IsNaN(_floatRestoreBounds.Width) || _floatRestoreBounds.Width <= 0)
            _floatRestoreBounds = new Rect(Left, Top, Width, Height);

        bool wasMaximized = WindowState == WindowState.Maximized;
        if (wasMaximized) WindowState = WindowState.Normal;

        var wa = SystemParameters.WorkArea;
        double mw = _miniPlayer.Width, mh = _miniPlayer.Height;
        double left = _floatRestoreBounds.X + _floatRestoreBounds.Width - mw - 24;
        double top = _floatRestoreBounds.Y + _floatRestoreBounds.Height - mh - 24;
        left = Math.Min(Math.Max(wa.Left + 8, left), wa.Right - mw - 8);
        top = Math.Min(Math.Max(wa.Top + 8, top), wa.Bottom - mh - 8);
        _miniPlayer.Left = left;
        _miniPlayer.Top = top;

        _isFloatingMode = true;
        PlaybackBar.SetIconColor(_styleBtn, PlaybackBar.Accent);
        UpdateMiniPlayerState();
        _miniPlayer.Show();
        _miniPlayer.Activate();
        Hide();
    }

    /// <summary>从悬浮窗展开回主窗口（恢复窗口位置 / 最大化状态）。</summary>
    private void ExitFloatingMode()
    {
        if (!_isFloatingMode) return;
        _isFloatingMode = false;
        // 仅隐藏悬浮窗以便下次直接复用；主窗口真正关闭时再 ForceClose
        _miniPlayer?.Hide();
        Show();
        if (_floatRestoreState == WindowState.Maximized)
        {
            WindowState = WindowState.Maximized;
        }
        else
        {
            WindowState = WindowState.Normal;
            if (!_floatRestoreBounds.IsEmpty)
            {
                Left = _floatRestoreBounds.X;
                Top = _floatRestoreBounds.Y;
                Width = _floatRestoreBounds.Width;
                Height = _floatRestoreBounds.Height;
            }
        }
        PlaybackBar.SetIconColor(_styleBtn, PlaybackBar.Icon);
        Activate();
    }

    private void SeekFromMini(double ms)
    {
        long target = (long)Math.Round(ms);
        if (_seekBar != null) _seekBar.Value = Math.Min(_seekBar.Maximum, Math.Max(0, target));
        ApplySeek(target);
        UpdateMiniPlayerState();
    }

    /// <summary>把主窗口当前播放状态同步到悬浮窗（标题 / 元数据 / 进度 / 播放状态 / 播放模式）。</summary>
    private void UpdateMiniPlayerState()
    {
        if (_miniPlayer == null || !_isFloatingMode) return;
        _miniPlayer.SetTrack(_currentTitle ?? "还没有播放内容", _currentMeta ?? "");
        _miniPlayer.SetPlaying(_engine != null && _engine.IsActive && !_engine.IsPaused);
        _miniPlayer.SetPlayMode(_playMode);
        if (!_miniPlayer.IsSeekDragging)
        {
            double max = _seekBar?.Maximum ?? 1;
            double value = _seekBar?.Value ?? 0;
            _miniPlayer.SetProgress(max, value, _curTime?.Text ?? FormatTime(0), _durTime?.Text ?? FormatTime(0));
        }
    }
}
