using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace MoeMediaPlayer;

/// <summary>
/// 类似老 Winamp 的经典频谱效果图：黑色背景、绿色 / 黄色 / 红色分段柱状频谱与白色峰值帽。
/// 频谱实时取自系统音频输出（WASAPI Loopback + FFT，与「现代音频可视化」共用分析器），无法捕获时回退模拟律动。
/// 仅在可见且正在播放时以约 25fps 刷新，暂停或切换样式后立即停止定时器并释放音频捕获。
/// </summary>
public sealed class WinampView : FrameworkElement
{
    private static readonly SolidColorBrush BgBrush = Make(0x02, 0x03, 0x05);
    private static readonly SolidColorBrush GreenBrush = Make(0x00, 0xDD, 0x2A);
    private static readonly SolidColorBrush YellowBrush = Make(0xE8, 0xE2, 0x00);
    private static readonly SolidColorBrush RedBrush = Make(0xF5, 0x23, 0x1A);
    private static readonly SolidColorBrush PeakBrush = Make(0xF0, 0xF2, 0xF6);
    private static readonly Pen FramePen = MakeFramePen();

    private const int MaxCols = 28;
    private const int MaxSegs = 24;

    private readonly double[] _levels = new double[MaxCols];
    private readonly double[] _peaks = new double[MaxCols];
    private readonly float[] _spectrum = new float[AudioSpectrumAnalyzer.BandCount];
    private readonly DispatcherTimer _timer;
    private double _phase;
    private int _seed = 3;
    private bool _playing;
    private bool _spectrumAcquired;

    public WinampView()
    {
        IsHitTestVisible = false;
        SnapsToDevicePixels = true;
        ClipToBounds = true;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
        _timer.Tick += (s, e) => Tick();
        Unloaded += (s, e) => SetPlaying(false);
    }

    private static SolidColorBrush Make(byte r, byte g, byte b)
    {
        var br = new SolidColorBrush(Color.FromRgb(r, g, b));
        br.Freeze();
        return br;
    }

    private static Pen MakeFramePen()
    {
        var pen = new Pen(Make(0x1E, 0x25, 0x3D), 1.0);
        pen.Freeze();
        return pen;
    }

    public void SetTrack(string path)
    {
        _seed = VisualStyles.SeedOf(path);
        _phase = 0;
        Array.Clear(_levels, 0, _levels.Length);
        Array.Clear(_peaks, 0, _peaks.Length);
        UpdateLevels();
        for (int i = 0; i < MaxCols; i++) _peaks[i] = _levels[i];
        InvalidateVisual();
    }

    public void SetPlaying(bool playing)
    {
        _playing = playing;
        if (playing)
        {
            if (!_spectrumAcquired)
            {
                _spectrumAcquired = true;
                AudioSpectrumAnalyzer.Shared.Acquire();
            }
            if (!_timer.IsEnabled) _timer.Start();
        }
        else
        {
            if (_timer.IsEnabled) _timer.Stop();
            if (_spectrumAcquired)
            {
                _spectrumAcquired = false;
                AudioSpectrumAnalyzer.Shared.Release();
            }
            InvalidateVisual();
        }
    }

    private void Tick()
    {
        if (!_playing || !IsVisible) return;
        _phase += 0.045;
        UpdateLevels();
        InvalidateVisual();
    }

    private void UpdateLevels()
    {
        if (_spectrumAcquired && AudioSpectrumAnalyzer.Shared.TryRead(_spectrum, out _, out _))
        {
            UpdateSpectrumLevels();
            return;
        }
        UpdateSimulatedLevels();
    }

    /// <summary>真实频谱：将 64 段频段能量映射到 28 列经典频谱柱。</summary>
    private void UpdateSpectrumLevels()
    {
        int last = AudioSpectrumAnalyzer.BandCount - 1;
        for (int i = 0; i < MaxCols; i++)
        {
            int src = MaxCols > 1 ? (int)Math.Round(i * last / (double)(MaxCols - 1)) : 0;
            double target = Math.Clamp(_spectrum[Math.Clamp(src, 0, last)], 0, 1);
            _levels[i] += (target - _levels[i]) * (target > _levels[i] ? 0.65 : 0.25);
            _peaks[i] = Math.Max(_peaks[i] - 0.014, _levels[i]);
            if (_peaks[i] < _levels[i]) _peaks[i] = _levels[i];
        }
    }

    /// <summary>回退：模拟律动（音频捕获不可用时使用）。</summary>
    private void UpdateSimulatedLevels()
    {
        double t = _phase;
        for (int i = 0; i < MaxCols; i++)
        {
            double n = i / (double)MaxCols;
            double wave = Math.Abs(Math.Sin(t * (3.2 + (i % 5) * 0.55) + i * 0.73 + _seed * 0.011));
            double wave2 = Math.Abs(Math.Sin(t * (7.1 + (i % 3) * 0.9) + i * 1.37 + _seed * 0.017));
            double beat = 0.62 + 0.38 * Math.Abs(Math.Sin(t * 2.4 + _seed * 0.003));
            double boost = Math.Max(0, 1.0 - Math.Abs(n - 0.42) * 1.6);
            double target = Math.Clamp(0.28 + 0.92 * wave * wave2 + 0.48 * boost * beat, 0.06, 1.0);
            _levels[i] += (target - _levels[i]) * 0.38;
            _peaks[i] = Math.Max(_peaks[i] - 0.014, _levels[i]);
            if (_peaks[i] < _levels[i]) _peaks[i] = _levels[i];
        }
    }

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 8 || h < 8) return;

        dc.DrawRoundedRectangle(BgBrush, null, new Rect(0, 0, w, h), 8, 8);
        dc.DrawRectangle(null, FramePen, new Rect(3.5, 3.5, w - 7, h - 7));

        int cols = Math.Min(MaxCols, Math.Max(10, (int)(w / 18)));
        const double step = 4.2;
        int segs = Math.Max(6, Math.Min(MaxSegs, (int)((h - 20) / step)));
        double usableW = w - 28;
        double colW = usableW / cols;
        double blockW = Math.Max(3, Math.Min(12, colW * 0.62));
        double baseY = h - 10;

        for (int c = 0; c < cols; c++)
        {
            int src = (int)((double)c / Math.Max(1, cols - 1) * (MaxCols - 1));
            double level = Math.Clamp(_levels[src], 0, 1);
            double peak = Math.Clamp(_peaks[src], 0, 1);
            int lit = (int)Math.Round(level * segs);
            int peakSeg = (int)Math.Round(peak * segs);
            double x = (w - usableW) / 2 + c * colW + (colW - blockW) / 2;
            for (int s = 0; s < segs; s++)
            {
                bool on = s < lit;
                bool peakOn = s == peakSeg && peakSeg > 0;
                if (!on && !peakOn) continue;
                double frac = (s + 0.5) / segs;
                Brush br = peakOn ? PeakBrush : frac > 0.82 ? RedBrush : frac > 0.58 ? YellowBrush : GreenBrush;
                double y = baseY - (s + 1) * step + 1.4;
                dc.DrawRectangle(br, null, new Rect(Math.Round(x), Math.Round(y), Math.Round(blockW), 2.8));
            }
        }
    }
}
