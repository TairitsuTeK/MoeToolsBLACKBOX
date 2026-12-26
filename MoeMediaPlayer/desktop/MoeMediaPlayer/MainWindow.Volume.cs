using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Threading;

namespace MoeMediaPlayer;

public partial class MainWindow
{
    private void BuildVolumePopup()
    {
        _volumeSlider = PlaybackBar.DarkSlider();
        _volumeSlider.Minimum = 0;
        _volumeSlider.Maximum = 100;
        _volumeSlider.Value = _volume;
        _volumeSlider.Width = 132;
        AutomationProperties.SetName(_volumeSlider, "音量");
        _volumeSlider.ValueChanged += (s, e) =>
        {
            _volume = (int)Math.Round(_volumeSlider.Value);
            UpdateMuteTooltip();
        };
        _volumeSlider.AddHandler(Thumb.DragCompletedEvent, new DragCompletedEventHandler((s, e) =>
        {
            ApplyVolumeChange();
            ScheduleHideVolumePopup();
        }));
        _volumeSlider.PreviewMouseLeftButtonUp += (s, e) => ApplyVolumeChange();

        _volumePopupBorder = new Border
        {
            Background = PlaybackBar.BgSoft, BorderBrush = PlaybackBar.Edge, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 6, 10, 6), Child = _volumeSlider,
        };
        _volumePopupBorder.MouseEnter += (s, e) => _volumeHideTimer?.Stop();
        _volumePopupBorder.MouseLeave += (s, e) => ScheduleHideVolumePopup();

        _volumePopup = new Popup
        {
            PlacementTarget = _muteBtn,
            Placement = PlacementMode.Top,
            AllowsTransparency = true,
            StaysOpen = true,
            PopupAnimation = PopupAnimation.Fade,
            VerticalOffset = -4,
            HorizontalOffset = -50,
            Child = _volumePopupBorder,
        };

        _volumeHideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(220) };
        _volumeHideTimer.Tick += (s, e) =>
        {
            _volumeHideTimer.Stop();
            if (_muteBtn != null && _muteBtn.IsMouseOver) return;
            if (_volumePopupBorder != null && _volumePopupBorder.IsMouseOver) return;
            if (_volumeSlider != null && _volumeSlider.IsMouseCaptureWithin) return;
            if (_volumePopup != null) _volumePopup.IsOpen = false;
        };
    }

    private void ShowVolumePopup()
    {
        if (_volumePopup == null) return;
        _volumeHideTimer?.Stop();
        if (_volumeSlider != null && !_volumeSlider.IsMouseCaptureWithin) _volumeSlider.Value = _volume;
        _volumePopup.IsOpen = true;
    }

    private void ScheduleHideVolumePopup()
    {
        if (_volumeHideTimer == null) return;
        _volumeHideTimer.Stop();
        _volumeHideTimer.Start();
    }

    private void UpdateMuteTooltip()
    {
        if (_muteBtn == null) return;
        _muteBtn.ToolTip = _muted
            ? $"已静音（音量 {_volume}%）· 点击取消静音（M），悬停调节音量"
            : $"音量 {_volume}% · 点击静音（M），悬停调节音量";
    }
}
