using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace MoeMediaPlayer;

public partial class MainWindow
{
    private double _playbackSpeed = 1.0;
    private bool _pitchWithSpeed;
    private Slider _speedSlider;
    private CheckBox _pitchCheck;
    private TextBlock _speedState;
    private TextBlock _speedValue;
    private DispatcherTimer _speedTimer;
    private bool _speedDragging;

    private static string FormatSpeedLabel(double speed)
        => Math.Round(speed, 1).ToString("0.0", CultureInfo.InvariantCulture) + "×";

    /// <summary>右下角「…」弹出面板中的播放倍速滑条与「同步提高音调」复选框。</summary>
    private UIElement BuildSpeedControls()
    {
        var panel = new StackPanel();

        var head = new Grid { Margin = new Thickness(2, 0, 2, 1) };
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var label = new TextBlock
        {
            Text = "播放倍速", FontSize = Ui.Fs(11.5), Foreground = PlaybackBar.Muted, FontWeight = FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
        };
        head.Children.Add(label);
        _speedValue = new TextBlock
        {
            Text = FormatSpeedLabel(_playbackSpeed), FontSize = Ui.Fs(12), Foreground = PlaybackBar.Accent, FontWeight = FontWeights.SemiBold,
            HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(_speedValue, 1);
        head.Children.Add(_speedValue);
        panel.Children.Add(head);

        // 倍速滑动条：0.5× – 2.0×，分度值 0.1×，拖动时只更新数值显示，松手 / 停稳后才重启 ffplay
        _speedDragging = false;
        _speedTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(160) };
        _speedTimer.Tick += (s, e) =>
        {
            _speedTimer.Stop();
            if (!_speedDragging) ApplySliderSpeed();
        };
        _speedSlider = PlaybackBar.DarkSlider();
        _speedSlider.Minimum = 0.5;
        _speedSlider.Maximum = 2.0;
        _speedSlider.Value = _playbackSpeed;
        _speedSlider.TickFrequency = 0.1;
        _speedSlider.IsSnapToTickEnabled = true;
        _speedSlider.SmallChange = 0.1;
        _speedSlider.LargeChange = 0.5;
        _speedSlider.HorizontalAlignment = HorizontalAlignment.Stretch;
        _speedSlider.Margin = new Thickness(0, 1, 0, 1);
        _speedSlider.ToolTip = "拖动调节播放倍速（0.5× – 2.0×，分度值 0.1×），音频与视频同步变速";
        AutomationProperties.SetName(_speedSlider, "播放倍速");
        _speedSlider.ValueChanged += (s, e) =>
        {
            if (_speedValue != null) _speedValue.Text = FormatSpeedLabel(_speedSlider.Value);
            if (_speedTimer == null) return;
            _speedTimer.Stop();
            if (!_speedDragging) _speedTimer.Start();
        };
        _speedSlider.AddHandler(Thumb.DragStartedEvent, new DragStartedEventHandler((s, e) =>
        {
            _speedDragging = true;
            _speedTimer?.Stop();
        }));
        _speedSlider.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler((s, e) =>
        {
            _speedDragging = false;
            _speedTimer?.Stop();
            ApplySliderSpeed();
        }));
        panel.Children.Add(_speedSlider);

        _speedState = new TextBlock
        {
            Text = "原始速度 · 原音调", FontSize = Ui.Fs(10.5), Foreground = PlaybackBar.Faint,
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(2, 0, 2, 2),
        };
        panel.Children.Add(_speedState);

        _pitchCheck = PlaybackBar.DarkCheck("同步提高音调");
        _pitchCheck.FontSize = Ui.Fs(12);
        _pitchCheck.IsChecked = _pitchWithSpeed;
        _pitchCheck.Margin = new Thickness(2, 2, 0, 0);
        _pitchCheck.ToolTip = "勾选后变速时音调随倍速同步升降（加速时升高、减速时降低）；不勾选则保持原音调";
        AutomationProperties.SetName(_pitchCheck, "同步提高音调");
        _pitchCheck.Checked += (s, e) => OnPitchToggle(true);
        _pitchCheck.Unchecked += (s, e) => OnPitchToggle(false);
        panel.Children.Add(_pitchCheck);

        UpdateSpeedUi();
        return panel;
    }

    private void ApplySliderSpeed()
    {
        if (_speedSlider == null) return;
        SetPlaybackSpeed(Math.Round(_speedSlider.Value, 1));
    }

    private void OnPitchToggle(bool on)
    {
        _pitchWithSpeed = on;
        ApplySpeed();
        UpdateSpeedUi();
    }

    private void SetPlaybackSpeed(double speed)
    {
        _playbackSpeed = Math.Clamp(Math.Round(speed, 1), 0.5, 2.0);
        ApplySpeed();
        UpdateSpeedUi();
    }

    private void ApplySpeed()
    {
        // 引擎会在保持当前位置与暂停状态的前提下重启 ffplay，应用 atempo / asetrate 滤镜
        _engine?.SetSpeed(_playbackSpeed, _pitchWithSpeed);
    }

    private void UpdateSpeedUi()
    {
        if (_speedValue != null) _speedValue.Text = FormatSpeedLabel(_playbackSpeed);
        if (_speedState == null) return;
        if (Math.Abs(_playbackSpeed - 1.0) < 0.001)
            _speedState.Text = L.T("原始速度 · 原音调");
        else if (_pitchWithSpeed)
            _speedState.Text = _playbackSpeed > 1 ? L.T("音调随倍速升高") : L.T("音调随倍速降低");
        else
            _speedState.Text = L.T("保持原音调（变速不变调）");
    }
}
