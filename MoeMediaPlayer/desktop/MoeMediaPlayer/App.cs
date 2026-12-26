using System.Windows;
using System.Windows.Threading;

namespace MoeMediaPlayer;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        try
        {
            Run(args);
        }
        catch (Exception ex)
        {
            Diag.Log("startup fatal: " + ex);
            try { MediaDialogs.Warn(null, "启动失败：" + ex.Message + "\n\n详细信息已写入日志。"); }
            catch { MessageBox.Show("启动失败：" + ex.Message, "萌站播放器", MessageBoxButton.OK, MessageBoxImage.Error); }
        }
    }

    private static void Run(string[] args)
    {
        Prefs.Load();
        Prefs.Apply();
        FfmpegRuntime.EnsureExtracted();
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        app.Resources.MergedDictionaries.Add(Ui.BuildStyles());
        app.DispatcherUnhandledException += (s, e) =>
        {
            Diag.Log("dispatcher exception: " + e.Exception);
            e.Handled = true;
            try { MediaDialogs.Warn(null, e.Exception.Message); } catch { }
        };
        var win = new MainWindow(args != null && args.Length > 0 ? args[0] : null);
        app.Run(win);
    }
}
