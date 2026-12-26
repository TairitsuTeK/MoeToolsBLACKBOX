using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace MoeMediaPlayer;

/// <summary>
/// 按 2.png 设计的自绘进度条：细长圆角灰色轨道 + 灰色圆形滑块（外圈深灰、内圈浅灰）。
/// 直接 OnRender 绘制，不包含可视树子元素，更新进度时开销极低；拖动过程中通过事件通知预览与提交。
/// </summary>
public sealed class MoeSeekBar : FrameworkElement
{
    private const double KnobRadius = 11.0;
    private const double RailHeight = 5.0;

    private double _maximum = 1;
    private double _value;
    private bool _dragging;

    public double Maximum
    {
        get => _maximum;
        set
        {
            var v = Math.Max(0, value);
            if (Math.Abs(v - _maximum) < 0.0001) return;
            _maximum = v;
            if (_value > _maximum) _value = _maximum;
            InvalidateVisual();
        }
    }

    public double Value
    {
        get => _value;
        set
        {
            var v = Math.Clamp(value, 0, _maximum);
            if (Math.Abs(v - _value) < 0.0001) return;
            _value = v;
            InvalidateVisual();
        }
    }

    public bool IsDragging => _dragging;

    /// <summary>开始拖动（鼠标按下）时触发。</summary>
    public event Action SeekStarted;
    /// <summary>拖动过程中值变化时触发（用于实时刷新时间文本）。</summary>
    public event Action<double> SeekPreview;
    /// <summary>松开鼠标完成跳转时触发。</summary>
    public event Action<double> SeekCompleted;

    public MoeSeekBar()
    {
        Height = 28;
        Focusable = false;
        Cursor = Cursors.Hand;
        SnapsToDevicePixels = true;
        ClipToBounds = false;
    }

    private double Ratio => _maximum > 0 ? Math.Clamp(_value / _maximum, 0, 1) : 0;

    protected override void OnRender(DrawingContext dc)
    {
        double w = ActualWidth, h = ActualHeight;
        if (w <= 0 || h <= 0) return;
        double cy = Math.Round(h / 2);
        double railTop = cy - RailHeight / 2;

        // 轨道（2.png：5px 高、#595C68、两端圆头）
        var rail = new Rect(0, railTop, w, RailHeight);
        dc.DrawRoundedRectangle(PlaybackBar.Rail, null, rail, RailHeight / 2, RailHeight / 2);

        double usable = Math.Max(0, w - KnobRadius * 2);
        double knobX = KnobRadius + usable * Ratio;

        // 已播放部分：略亮的灰色
        if (knobX > KnobRadius + 0.5)
        {
            var played = new Rect(0, railTop, knobX, RailHeight);
            dc.DrawRoundedRectangle(PlaybackBar.RailPlayed, null, played, RailHeight / 2, RailHeight / 2);
        }

        // 滑块：外圈深灰 + 内圈浅灰（2.png 的灰色圆形滑块）
        var center = new Point(knobX, cy);
        dc.DrawEllipse(PlaybackBar.KnobRing, null, center, KnobRadius, KnobRadius);
        var inner = _dragging || IsMouseOver ? PlaybackBar.KnobHover : PlaybackBar.Knob;
        dc.DrawEllipse(inner, null, center, KnobRadius - 4.5, KnobRadius - 4.5);
    }

    private void UpdateFromX(double x)
    {
        double usable = Math.Max(1, ActualWidth - KnobRadius * 2);
        double ratio = Math.Clamp((x - KnobRadius) / usable, 0, 1);
        double v = ratio * Math.Max(0, _maximum);
        if (Math.Abs(v - _value) < 0.0001) return;
        _value = v;
        InvalidateVisual();
        SeekPreview?.Invoke(v);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonDown(e);
        if (!IsEnabled) return;
        CaptureMouse();
        _dragging = true;
        SeekStarted?.Invoke();
        UpdateFromX(e.GetPosition(this).X);
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (_dragging) UpdateFromX(e.GetPosition(this).X);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseLeftButtonUp(e);
        if (!_dragging) return;
        UpdateFromX(e.GetPosition(this).X);
        _dragging = false;
        ReleaseMouseCapture();
        InvalidateVisual();
        SeekCompleted?.Invoke(_value);
        e.Handled = true;
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (!_dragging) return;
        _dragging = false;
        InvalidateVisual();
        SeekCompleted?.Invoke(_value);
    }

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        if (!_dragging) InvalidateVisual();
    }
}
