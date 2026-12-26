using System.Windows;
using System.Windows.Media;
using System.Windows.Threading;

namespace MoeMediaPlayer;

/// <summary>
/// 现代音频可视化（极光声环）：深色玻璃面板中央为环形渐变频谱柱与随频谱快速起伏的能量轮廓线，
/// 中心是呼吸光球与脉冲细环；背景两条水平实时声波曲线由频谱包络驱动并高速流动（保持横向，不变环形）。
/// 频谱实时取自系统音频输出（WASAPI Loopback + FFT）的 64 个频段能量，经自适应电平（AGC）与对比混合后大幅摆动、极快响应；
/// 所有频谱柱统一渐变（明亮青白 → 青蓝 → 靛紫），无已播放 / 未播放明暗区分，不显示进度条。
/// 仅在可见且正在播放时以约 50fps 刷新，暂停 / 切换样式 / 卸载后立即停止定时器并释放音频捕获；
/// 若无法捕获系统音频，自动回退为根据媒体路径生成的模拟律动。
/// </summary>
public sealed class AudioVisualizerView : FrameworkElement
{
    private const int MaxBars = AudioSpectrumAnalyzer.BandCount;

    // ---- 面板与辅助线 ----
    private static readonly LinearGradientBrush PanelBrush = MakeVerticalBrush(
        (0.0, Color.FromRgb(0x09, 0x0F, 0x1E)),
        (0.50, Color.FromRgb(0x0F, 0x18, 0x2E)),
        (1.0, Color.FromRgb(0x17, 0x1B, 0x3A)));
    private static readonly Pen FramePen = MakePen(MakeBrush(0x4A, 0x5A, 0x9A, 0x66), 1.0);
    private static readonly Pen GuidePen = MakePen(MakeBrush(0x7F, 0xD6, 0xF0, 0x1C), 1.0);

    // ---- 频谱柱渐变（外端明亮青白 -> 青蓝 -> 内端靛紫） ----
    private static readonly LinearGradientBrush BarBrush = MakeVerticalBrush(
        (0.0, Color.FromRgb(0xEA, 0xFE, 0xFF)),
        (0.32, Color.FromRgb(0x8F, 0xE9, 0xFF)),
        (0.68, Color.FromRgb(0x5E, 0x9B, 0xFF)),
        (1.0, Color.FromRgb(0x7A, 0x5B, 0xFF)));
    private static readonly LinearGradientBrush BarGlowBrush = MakeVerticalBrush(
        (0.0, Color.FromArgb(0x4A, 0xA8, 0xED, 0xFF)),
        (0.50, Color.FromArgb(0x4A, 0x6F, 0xD8, 0xF6)),
        (1.0, Color.FromArgb(0x4A, 0x7A, 0x5B, 0xFF)));
    private static readonly LinearGradientBrush InnerBarBrush = MakeVerticalBrush(
        (0.0, Color.FromArgb(0x66, 0xC9, 0xF8, 0xFF)),
        (0.55, Color.FromArgb(0x44, 0x6F, 0xD8, 0xF6)),
        (1.0, Color.FromArgb(0x22, 0x7A, 0x5B, 0xFF)));
    private static readonly Pen RingBasePen = MakePen(MakeBrush(0x9C, 0xE6, 0xFF, 0x3C), 1.2);
    private static readonly Pen HullPen = MakePen(MakeBrush(0x9C, 0xEC, 0xFF, 0x7A), 1.2);

    // ---- 中心光晕 / 光球 / 脉冲环 ----
    private static readonly RadialGradientBrush CenterGlowBrush = MakeRadialGlow(
        Color.FromArgb(0x5C, 0x6F, 0xDC, 0xFF), Color.FromArgb(0x1E, 0x8E, 0x93, 0xFF));
    private static readonly RadialGradientBrush CoreOrbBrush = MakeRadialGlow(
        Color.FromArgb(0xEE, 0xD9, 0xFA, 0xFF), Color.FromArgb(0xA6, 0x6F, 0xB8, 0xFF));
    private static readonly Pen CoreRingPenA = MakePen(MakeBrush(0x8F, 0xE4, 0xFF, 0x55), 1.3);
    private static readonly Pen CoreRingPenB = MakePen(MakeBrush(0xA3, 0xA0, 0xFF, 0x3F), 1.0);

    // ---- 背景水平声波（横向渐变） ----
    private static readonly Pen WavePenA = MakePen(MakeHorizontalBrush(
        (0.0, Color.FromArgb(0x00, 0x7F, 0xD6, 0xF0)),
        (0.22, Color.FromArgb(0xD8, 0x7F, 0xD6, 0xF0)),
        (0.78, Color.FromArgb(0xD8, 0xA3, 0xA0, 0xFF)),
        (1.0, Color.FromArgb(0x00, 0xA3, 0xA0, 0xFF))), 1.8);
    private static readonly Pen WavePenB = MakePen(MakeHorizontalBrush(
        (0.0, Color.FromArgb(0x00, 0x9A, 0x8C, 0xFF)),
        (0.28, Color.FromArgb(0x99, 0x9A, 0x8C, 0xFF)),
        (0.72, Color.FromArgb(0x99, 0x7F, 0xD6, 0xF0)),
        (1.0, Color.FromArgb(0x00, 0x7F, 0xD6, 0xF0))), 1.4);

    private static readonly SolidColorBrush TipBrush = MakeBrush(0xF2, 0xFC, 0xFF, 0xEE);
    private static readonly SolidColorBrush PeakBrush = MakeBrush(0xD9, 0xF4, 0xFF, 0xE6);

    private readonly double[] _levels = new double[MaxBars];
    private readonly double[] _peaks = new double[MaxBars];
    private readonly float[] _spectrum = new float[MaxBars];
    private readonly double[] _barLens = new double[MaxBars];
    private readonly DispatcherTimer _timer;
    private double _time;
    private double _energy;
    private double _bassLevel;
    private int _seed = 3;
    private bool _playing;
    private bool _spectrumAcquired;

    public AudioVisualizerView()
    {
        IsHitTestVisible = false;
        SnapsToDevicePixels = true;
        ClipToBounds = true;
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(20) };
        _timer.Tick += (s, e) => Tick();
        Unloaded += (s, e) => SetPlaying(false);
    }

    // ---------- 画刷工厂（全部冻结，渲染时零分配） ----------

    private static SolidColorBrush MakeBrush(byte r, byte g, byte b, byte a = 0xFF)
    {
        var br = new SolidColorBrush(Color.FromArgb(a, r, g, b));
        br.Freeze();
        return br;
    }

    private static LinearGradientBrush MakeVerticalBrush(params (double Offset, Color Color)[] stops)
    {
        var g = new LinearGradientBrush { StartPoint = new Point(0.5, 0), EndPoint = new Point(0.5, 1) };
        foreach (var (offset, color) in stops) g.GradientStops.Add(new GradientStop(color, offset));
        g.Freeze();
        return g;
    }

    private static LinearGradientBrush MakeHorizontalBrush(params (double Offset, Color Color)[] stops)
    {
        var g = new LinearGradientBrush { StartPoint = new Point(0, 0.5), EndPoint = new Point(1, 0.5) };
        foreach (var (offset, color) in stops) g.GradientStops.Add(new GradientStop(color, offset));
        g.Freeze();
        return g;
    }

    private static RadialGradientBrush MakeRadialGlow(Color core, Color mid)
    {
        var g = new RadialGradientBrush { Center = new Point(0.5, 0.5), GradientOrigin = new Point(0.5, 0.5), RadiusX = 0.5, RadiusY = 0.5 };
        g.GradientStops.Add(new GradientStop(core, 0));
        g.GradientStops.Add(new GradientStop(mid, 0.52));
        g.GradientStops.Add(new GradientStop(Color.FromArgb(0, mid.R, mid.G, mid.B), 1));
        g.Freeze();
        return g;
    }

    private static Pen MakePen(Brush brush, double thickness)
    {
        var pen = new Pen(brush, thickness);
        pen.Freeze();
        return pen;
    }

    // ---------- 对外接口 ----------

    public void SetTrack(string path)
    {
        _seed = VisualStyles.SeedOf(path);
        _time = 0;
        _energy = 0;
        _bassLevel = 0;
        Array.Clear(_levels, 0, _levels.Length);
        Array.Clear(_peaks, 0, _peaks.Length);
        UpdateLevels();
        for (int i = 0; i < MaxBars; i++) _peaks[i] = _levels[i];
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
        _time += 0.02;
        UpdateLevels();
        InvalidateVisual();
    }

    // ---------- 频谱电平：优先真实频谱（大幅快速摆动），捕获不可用时回退模拟律动 ----------

    private void UpdateLevels()
    {
        if (_spectrumAcquired && AudioSpectrumAnalyzer.Shared.TryRead(_spectrum, out float energy, out float bass))
        {
            UpdateSpectrumLevels(energy, bass);
            return;
        }
        UpdateSimulatedLevels();
        _energy += (0.55 - _energy) * 0.20;
        _bassLevel += (0.55 - _bassLevel) * 0.20;
    }

    /// <summary>真实频谱：快速起落（高攻击 / 较快释放），峰值快速回落，摆动干脆利落。</summary>
    private void UpdateSpectrumLevels(float energy, float bass)
    {
        for (int i = 0; i < MaxBars; i++)
        {
            double target = Math.Clamp(_spectrum[i], 0, 1);
            double cur = _levels[i];
            cur += (target - cur) * (target > cur ? 0.93 : 0.58);
            _levels[i] = cur;
            _peaks[i] = Math.Max(_peaks[i] - 0.035, cur);
        }
        _energy += (energy - _energy) * 0.70;
        _bassLevel += (bass - _bassLevel) * 0.70;
    }

    /// <summary>回退：根据媒体路径生成的确定性模拟律动（捕获不可用时使用），同样保持大摆动与快节奏。</summary>
    private void UpdateSimulatedLevels()
    {
        double t = _time;
        double beat = 0.58 + 0.42 * Math.Pow(Math.Abs(Math.Sin(t * 2.4 + _seed * 0.037)), 3);
        for (int i = 0; i < MaxBars; i++)
        {
            double n = MaxBars > 1 ? (double)i / (MaxBars - 1) : 0;
            double w1 = Math.Abs(Math.Sin(t * (3.1 + (i % 7) * 0.5) + i * 0.57 + _seed * 0.013));
            double w2 = Math.Abs(Math.Sin(t * (6.2 + (i % 5) * 0.9) + i * 1.19 + _seed * 0.021));
            double w3 = Math.Abs(Math.Sin(t * (1.2 + (i % 3) * 0.4) + i * 0.23 + _seed * 0.007));
            double band = 0.58 + 0.42 * Math.Cos((n - 0.36) * Math.PI * 1.25);
            double target = (0.12 + 0.9 * (0.46 * w1 + 0.34 * w2 + 0.20 * w3)) * band * (0.55 + 0.5 * beat);
            target = Math.Clamp(target, 0.05, 1.0);
            double cur = _levels[i];
            cur += (target - cur) * (target > cur ? 0.88 : 0.50);
            _levels[i] = cur;
            _peaks[i] = Math.Max(_peaks[i] - 0.035, cur);
        }
    }

    // ---------- 绘制 ----------

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w < 8 || h < 8) return;

        dc.DrawRoundedRectangle(PanelBrush, null, new Rect(0, 0, w, h), 12, 12);
        dc.DrawRoundedRectangle(null, FramePen, new Rect(0.5, 0.5, w - 1, h - 1), 12, 12);

        double padX = 16, padTop = 10, padBottom = 10;
        double innerW = w - padX * 2;
        double innerH = h - padTop - padBottom;
        if (innerW < 12 || innerH < 8) return;

        double centerX = w / 2;
        double cy = h / 2;
        double maxRadius = Math.Min(innerW, innerH) / 2;
        double baseRadius = maxRadius * 0.58;
        double maxBarLen = maxRadius * 0.34;
        double energy = Math.Clamp(_energy, 0, 1);
        double pulse = Math.Clamp(_bassLevel, 0, 1);

        // 1) 背景两条水平实时声波曲线（保持横向流动，不随柱状图变环形）
        DrawWave(dc, w, padX, cy, innerH, 0);
        DrawWave(dc, w, padX, cy, innerH, 1);

        // 2) 中心光晕 + 同心引导环
        double glowR = baseRadius * (1.35 + 0.35 * pulse);
        dc.DrawEllipse(CenterGlowBrush, null, new Point(centerX, cy), glowR, glowR);
        dc.DrawEllipse(null, GuidePen, new Point(centerX, cy), baseRadius, baseRadius);
        dc.DrawEllipse(null, GuidePen, new Point(centerX, cy), baseRadius + maxBarLen * 0.82, baseRadius + maxBarLen * 0.82);

        // 3) 中心呼吸光球与脉冲细环
        double orbR = baseRadius * (0.26 + 0.10 * energy);
        dc.DrawEllipse(CoreOrbBrush, null, new Point(centerX, cy), orbR, orbR);
        double ringA = baseRadius * (0.36 + 0.06 * pulse);
        double ringB = baseRadius * (0.50 + 0.05 * pulse);
        dc.DrawEllipse(null, CoreRingPenA, new Point(centerX, cy), ringA, ringA);
        dc.DrawEllipse(null, CoreRingPenB, new Point(centerX, cy), ringB, ringB);

        // 4) 环形几何：沿圆周均匀排布，柱长带轻度对比扩展使起伏幅度更大
        double circumference = 2 * Math.PI * baseRadius;
        int bars = Math.Clamp((int)(circumference / 3.7), 32, MaxBars);
        double stepAngle = 360.0 / bars;
        double barW = Math.Clamp(circumference / bars * 0.58, 1.6, 7.5);

        for (int c = 0; c < bars; c++)
        {
            int src = bars > 1 ? (int)Math.Round(c * (MaxBars - 1) / (double)(bars - 1)) : 0;
            double level = Math.Clamp(_levels[src], 0, 1);
            _barLens[c] = Math.Max(2.2, maxBarLen * Math.Pow(level, 1.12));
        }

        // 5) 环形能量轮廓线（连接各柱顶端，随频谱实时快速起伏）
        var hull = new StreamGeometry();
        using (var hc = hull.Open())
        {
            for (int c = 0; c < bars; c++)
            {
                double rad = (c * stepAngle - 90.0) * Math.PI / 180.0;
                double r = baseRadius + _barLens[c] + 2.0;
                var pt = new Point(centerX + Math.Cos(rad) * r, cy + Math.Sin(rad) * r);
                if (c == 0) hc.BeginFigure(pt, false, true);
                else hc.LineTo(pt, true, true);
            }
        }
        hull.Freeze();
        dc.DrawGeometry(null, HullPen, hull);

        // 6) 环形渐变频谱柱（向外主柱 + 向内淡色镜像短柱，柱体明亮青白 -> 青蓝 -> 靛紫渐变）
        for (int c = 0; c < bars; c++)
        {
            int src = bars > 1 ? (int)Math.Round(c * (MaxBars - 1) / (double)(bars - 1)) : 0;
            double level = Math.Clamp(_levels[src], 0, 1);
            double peak = Math.Clamp(_peaks[src], 0, 1);
            double len = _barLens[c];
            double x = centerX - barW / 2;
            double yTop = cy - baseRadius - len;
            double radius = Math.Min(barW / 2, len / 2);

            dc.PushTransform(new RotateTransform(c * stepAngle, centerX, cy));

            // 内侧淡色镜像短柱（层次感）
            double innerLen = Math.Max(1.6, len * 0.30);
            double iw = barW * 0.72;
            double innerY = cy - baseRadius + 2.2;
            dc.DrawRoundedRectangle(InnerBarBrush, null,
                new Rect(centerX - iw / 2, innerY, iw, innerLen),
                Math.Min(iw / 2, innerLen / 2), Math.Min(iw / 2, innerLen / 2));

            if (len > 4)
            {
                double glowRadius = Math.Min((barW + 3.0) / 2, (len + 3.0) / 2);
                dc.DrawRoundedRectangle(BarGlowBrush, null,
                    new Rect(x - 1.5, yTop - 1.5, barW + 3.0, len + 3.0), glowRadius, glowRadius);
            }

            dc.DrawRoundedRectangle(BarBrush, null, new Rect(x, yTop, barW, len), radius, radius);

            if (len > 4)
            {
                double r = Math.Max(0.85, barW * 0.34);
                dc.DrawEllipse(TipBrush, null, new Point(centerX, yTop - r - 0.7), r, r);
            }

            if (peak > level + 0.04 && peak > 0.1)
            {
                double peakY = cy - baseRadius - maxBarLen * peak;
                dc.DrawRoundedRectangle(PeakBrush, null, new Rect(x, peakY - 2.4, barW, 2.0), 1.0, 1.0);
            }

            dc.Pop();
        }
    }

    /// <summary>背景曲线声波：由实时频谱包络驱动上下两条水平曲线，并叠加高速流动的相位波动，随音频同步快速起伏。</summary>
    private void DrawWave(DrawingContext dc, double w, double padX, double cy, double innerH, int index)
    {
        double maxAmp = innerH * (index == 0 ? 0.46 : 0.40);
        double dir = index == 0 ? -1 : 1; // 0 在上方、1 在下方，形成包络
        double s = _seed * 0.017;
        double t = _time * (index == 0 ? 14.0 : -12.2); // 高速流动相位
        double energy = Math.Clamp(_energy, 0, 1);
        double span = Math.Max(1, w - padX * 2);

        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            bool first = true;
            const double step = 6;
            for (double x = padX; x <= w - padX + 0.01; x += step)
            {
                double n = Math.Clamp((x - padX) / span, 0, 1);
                double taper = Math.Sin(Math.PI * n);

                // 当前横向位置的实时频谱能量（线性插值）
                double pos = n * (MaxBars - 1);
                int i0 = (int)pos;
                int i1 = Math.Min(MaxBars - 1, i0 + 1);
                double frac = pos - i0;
                double spec = _levels[i0] * (1 - frac) + _levels[i1] * frac;

                // 高速流动相位（两组正弦叠加，快速来回穿梭）
                double ripple = 0.5 + 0.5 * (
                    Math.Sin(n * Math.PI * 2 * 2.6 + t + s + index * 1.7) * 0.58 +
                    Math.Sin(n * Math.PI * 2 * 5.2 - t * 1.6 + s * 1.9 + index * 0.9) * 0.42);

                // 包络随局部频谱与整体能量实时扩张 / 收缩
                double env = (0.12 + 0.88 * spec) * (0.40 + 0.60 * energy);
                double amp = maxAmp * taper * env * (0.42 + 0.58 * ripple);
                double y = cy + dir * amp;
                var p = new Point(x, y);
                if (first)
                {
                    ctx.BeginFigure(p, false, false);
                    first = false;
                }
                else
                {
                    ctx.LineTo(p, true, true);
                }
            }
        }
        geo.Freeze();
        dc.DrawGeometry(null, index == 0 ? WavePenA : WavePenB, geo);
    }
}
