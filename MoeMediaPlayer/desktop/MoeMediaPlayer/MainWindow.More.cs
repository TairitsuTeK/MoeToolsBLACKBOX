using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace MoeMediaPlayer;

public partial class MainWindow
{
    private const double MorePopupWidth = 288;

    /// <summary>右下角「…」弹出面板：倍速滑条、同步提高音调，以及停止 / 播放样式 / 打开文件 / 设置。</summary>
    private void BuildMorePopup(FrameworkElement anchor)
    {
        var panel = new Border
        {
            Width = MorePopupWidth,
            Background = PlaybackBar.Bg,
            BorderBrush = PlaybackBar.Edge,
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12),
            Padding = new Thickness(10, 9, 10, 8),
        };
        TextOptions.SetTextFormattingMode(panel, TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(panel, TextRenderingMode.ClearType);
        RenderOptions.SetClearTypeHint(panel, ClearTypeHint.Enabled);

        var sp = new StackPanel();
        sp.Children.Add(BuildSpeedControls());
        sp.Children.Add(new Border { Height = 1, Background = PlaybackBar.Divider, Margin = new Thickness(2, 7, 2, 6) });

        void AddRow(string text, Action act)
        {
            sp.Children.Add(PlaybackBar.MenuRowButton(text, () =>
            {
                CloseMorePopup();
                act?.Invoke();
            }));
        }
        AddRow("停止播放", StopPlayback);
        AddRow("播放样式…", () => Dispatcher.BeginInvoke(new Action(() => OpenVisualStyleMenu(anchor)), DispatcherPriority.Background));
        AddRow("打开文件…", OpenFiles);
        AddRow("设置…", OpenSettings);
        panel.Child = sp;

        _morePopup = new Popup
        {
            PlacementTarget = anchor,
            Placement = PlacementMode.Top,
            AllowsTransparency = true,
            StaysOpen = true,
            PopupAnimation = PopupAnimation.Fade,
            VerticalOffset = -6,
            HorizontalOffset = 0,
            Child = panel,
        };
        _morePopup.Closed += (s, e) => _moreLastClosedTick = Environment.TickCount64;
    }

    private void CloseMorePopup()
    {
        if (_morePopup == null || !_morePopup.IsOpen) return;
        _morePopup.IsOpen = false;
        _moreLastClosedTick = Environment.TickCount64;
    }

    /// <summary>点击主窗口其它位置时关闭「…」弹出面板（弹层内部点击不会进入主窗口事件）。</summary>
    protected override void OnPreviewMouseDown(System.Windows.Input.MouseButtonEventArgs e)
    {
        if (_morePopup != null && _morePopup.IsOpen)
        {
            bool insidePopup = _morePopup.Child is UIElement child && child.IsMouseOver;
            if (!insidePopup) CloseMorePopup();
        }
        base.OnPreviewMouseDown(e);
    }

    /// <summary>切换到其它窗口时关闭「…」弹出面板（与弹层内部交互导致失活时保持打开）。</summary>
    protected override void OnDeactivated(EventArgs e)
    {
        if (_morePopup != null && _morePopup.IsOpen)
        {
            bool insidePopup = _morePopup.Child is UIElement child && child.IsMouseOver;
            if (!insidePopup) CloseMorePopup();
        }
        base.OnDeactivated(e);
    }
}
