using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace MoeMediaPlayer;

/// <summary>播放器设置页面：深浅色主题与样式排版预设（仅保存在本机）。播放顺序改由播放控制栏的随机 / 单曲循环按钮切换。</summary>
public static class SettingsDialog
{
    public static void Show(Window owner)
    {
        var dlg = new ModernWindow(owner, "播放器设置", 540, 360);
        var root = new StackPanel { Margin = new Thickness(20, 6, 20, 18) };
        var tip = Ui.Text("以下设置仅保存在本机；切换深浅色主题或排版预设不会丢失当前播放列表与播放进度。", 11.5, Ui.BrMuted, wrap: true);
        tip.Margin = new Thickness(0, 2, 0, 12);
        root.Children.Add(tip);

        bool dark = Prefs.Dark;
        string layout = Layouts.Normalize(Prefs.Layout);

        root.Children.Add(Ui.Field("颜色主题",
            Ui.Seg(dark ? "dark" : "light", new[] { ("light", "☀ 浅色模式"), ("dark", "🌙 深色模式") }, v => dark = v == "dark"),
            "切换播放器界面的浅色 / 深色主题"));
        root.Children.Add(Ui.Field("样式排版预设",
            Ui.Seg(layout, new[] { ("compact", "紧凑"), ("standard", "标准"), ("spacious", "宽松") }, v => layout = v),
            "紧凑：更小的窗口与控件留白（默认）；标准：经典布局；宽松：更大的窗口与整体字号"));

        var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
        row.Children.Add(Ui.Btn("取消", false, () => dlg.Close()));
        var ok = Ui.Btn("保存并应用", true, () => { });
        ok.Margin = new Thickness(8, 0, 0, 0);
        ok.Click += (s, e) =>
        {
            var oldDark = Prefs.Dark;
            var oldLayout = Prefs.Layout;
            Prefs.Dark = dark;
            Prefs.Layout = Layouts.Normalize(layout);
            Prefs.Save();
            bool visualChanged = oldDark != Prefs.Dark || oldLayout != Prefs.Layout;
            bool layoutChanged = oldLayout != Prefs.Layout;
            dlg.Close();
            if (owner is MainWindow mw)
            {
                mw.Dispatcher.BeginInvoke(new Action(() => mw.ApplySettings(visualChanged, layoutChanged)), DispatcherPriority.Background);
            }
        };
        row.Children.Add(ok);
        root.Children.Add(row);
        dlg.Body = root;
        dlg.ShowDialog();
    }
}
