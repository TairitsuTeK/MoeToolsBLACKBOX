using System.Diagnostics;

namespace MoeMediaPlayer;

/// <summary>
/// 播放引擎：由 Rust 核心探测元数据，实际解码播放交给随程序发布的 ffplay（FFmpeg），
/// 支持 MP4 / MKV / AVI / MOV / FLV / WEBM / TS 等视频与 MP3 / FLAC / WAV / AAC / OGG / APE 等音频。
/// 视频画面通过把 ffplay 窗口嵌入 WPF 宿主窗口实现；暂停 / 继续用挂起进程实现，seek / 音量通过带 -ss 参数重启 ffplay 实现。
/// </summary>
public sealed partial class PlayerEngine
{
    private readonly string _ffplay;
    private IntPtr _hostHwnd;
    private IntPtr _ffplayHwnd;
    private Process _process;
    private string _path = "";
    private long _durationMs;
    private bool _audioOnly;
    private bool _paused;
    private bool _hasStarted;
    private long _accMs;
    private readonly Stopwatch _sw = new();
    private int _volume = 80;
    private bool _muted;
    private double _speed = 1.0;
    private bool _pitchWithSpeed;
    private int _sampleRate = 48000;
    private bool _hasAudio = true;
    private bool _visualOnly;
    private int _startToken;

    public event Action PlaybackEnded;
    public string FfplayPath => _ffplay;
    public bool IsActive => _process != null;
    public bool IsPaused => _paused;
    public bool HasStarted => _hasStarted;
    public bool AudioOnly => _audioOnly;
    public bool VisualOnly => _visualOnly;
    public string CurrentPath => _path;
    public long DurationMs => _durationMs;
    public double Speed => _speed;
    public bool PitchWithSpeed => _pitchWithSpeed;

    public PlayerEngine(string ffplayPath)
    {
        _ffplay = ffplayPath;
    }

    public void AttachHost(IntPtr hostHwnd)
    {
        _hostHwnd = hostHwnd;
        FitToHost();
    }

    public void FitToHost()
    {
        if (_ffplayHwnd == IntPtr.Zero || _hostHwnd == IntPtr.Zero) return;
        var (w, h) = HostClientSize();
        if (w <= 0 || h <= 0) return;
        MoveWindow(_ffplayHwnd, 0, 0, w, h, true);
    }

    public long CurrentMs
    {
        get
        {
            if (!_hasStarted) return 0;
            // 倍速播放时，媒体时间按倍速推进（Stopwatch 是真实经过时间）
            long ms = _accMs + (_paused ? 0 : (long)Math.Round(_sw.ElapsedMilliseconds * _speed));
            if (_durationMs > 0) ms = Math.Min(ms, _durationMs);
            return Math.Max(0, ms);
        }
    }

    public void Load(string path, long durationMs, bool isVideo, int sampleRate = 0, bool hasAudio = true)
    {
        KillProcess();
        _path = path;
        _durationMs = Math.Max(0, durationMs);
        _audioOnly = !isVideo;
        _sampleRate = sampleRate > 0 ? sampleRate : 48000;
        _hasAudio = hasAudio;
        _visualOnly = false;
        _hasStarted = false;
        _paused = false;
        _accMs = 0;
        _sw.Reset();
    }

    /// <summary>
    /// 视频播放时仅解码音频（-vn -nodisp），隐藏视频输出并让播放区域显示可视化样式，节省视频解码与渲染开销。
    /// 切换时按当前位置与暂停状态重启 ffplay。
    /// </summary>
    public void SetVisualOnly(bool on)
    {
        if (_visualOnly == on) return;
        _visualOnly = on;
        if (_hasStarted && _process != null)
        {
            var pos = CurrentMs;
            var wasPaused = _paused;
            StartProcess(pos, wasPaused);
        }
    }

    public void StartFrom(long startMs)
    {
        if (string.IsNullOrEmpty(_path)) return;
        _hasStarted = true;
        StartProcess(Math.Clamp(startMs, 0, Math.Max(0, _durationMs)), false);
    }

    public void SetVolume(int volume, bool muted)
    {
        _volume = Math.Clamp(volume, 0, 100);
        _muted = muted;
        if (_hasStarted && _process != null)
        {
            var pos = CurrentMs;
            var wasPaused = _paused;
            StartProcess(pos, wasPaused);
        }
    }

    /// <summary>
    /// 设置播放倍速与音调策略：pitchWithSpeed=false 使用 atempo 保持原音调；
    /// true 使用 asetrate + aresample 让音调随倍速同步升降（加速升高、减速降低）。
    /// 播放中切换会按当前媒体位置与暂停状态重启 ffplay，使新滤镜立即生效。
    /// </summary>
    public void SetSpeed(double speed, bool pitchWithSpeed)
    {
        speed = Math.Clamp(speed, 0.5, 2.0);
        if (Math.Abs(speed - _speed) < 0.0001 && pitchWithSpeed == _pitchWithSpeed) return;
        var pos = CurrentMs; // 仍按旧倍速计算当前位置
        var wasPaused = _paused;
        _speed = speed;
        _pitchWithSpeed = pitchWithSpeed;
        if (_hasStarted && _process != null)
            StartProcess(pos, wasPaused);
    }

    public void Stop()
    {
        KillProcess();
        _hasStarted = false;
        _paused = false;
        _accMs = 0;
        _sw.Reset();
    }

    public void Pause()
    {
        if (_process == null || _paused) return;
        _accMs = CurrentMs;
        _sw.Stop();
        _paused = true;
        // 视频窗口可能仍在后台线程等待嵌入（刚启动时）；此时不要立刻挂起 ffplay，
        // 否则窗口永远无法创建，由后台等待线程在窗口就绪后按 _paused 状态再挂起。
        if (_ffplayHwnd != IntPtr.Zero || _audioOnly || _visualOnly)
            SuspendProcess(_process);
    }

    public void Resume()
    {
        if (_process == null || !_paused) return;
        ResumeProcess(_process);
        _sw.Restart();
        _paused = false;
    }

    public void Seek(long ms)
    {
        if (!_hasStarted || string.IsNullOrEmpty(_path)) return;
        var target = Math.Clamp(ms, 0, Math.Max(0, _durationMs));
        StartProcess(target, _paused);
    }
}
