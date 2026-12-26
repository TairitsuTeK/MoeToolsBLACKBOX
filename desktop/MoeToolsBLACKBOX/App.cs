using System.Windows;
using System.Windows.Threading;

namespace MoeToolsBLACKBOX;

public static class Program
{
    public const string AppTitle = "MoeTools BLACKBOX · 萌站工具箱";

    [STAThread]
    public static void Main(string[] args)
    {
        try
        {
            Run();
        }
        catch (Exception ex)
        {
            Diag.Log("startup fatal: " + ex);
            try { Dialogs.Warn(null, "启动失败：" + ex.Message + "\n\n详细信息已写入日志。"); }
            catch { MessageBox.Show("启动失败：" + ex.Message + "\n\n详细信息已写入日志。", "MoeTools BLACKBOX", MessageBoxButton.OK, MessageBoxImage.Error); }
        }
    }

    private static void Run()
    {
        Prefs.Load();
        Prefs.Apply();
        var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose };
        app.Resources.MergedDictionaries.Add(Ui.BuildStyles());
        app.DispatcherUnhandledException += (s, e) =>
        {
            Diag.Log("dispatcher exception: " + e.Exception);
            e.Handled = true;
            try { Dialogs.Warn(null, e.Exception.Message); } catch { }
        };
        var win = new MainWindow();
        app.Run(win);
    }
}
