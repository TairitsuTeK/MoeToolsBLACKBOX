using System.IO;
using System.Text;

namespace MoeToolsBLACKBOX;

/// <summary>诊断日志：写入 %LOCALAPPDATA%\MoeToolsBLACKBOX\app.log。</summary>
public static class Diag
{
    public static string Dir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MoeToolsBLACKBOX");

    public static string LogPath => Path.Combine(Dir, "app.log");

    public static void Log(string message)
    {
        try
        {
            Directory.CreateDirectory(Dir);
            var line = $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}";
            File.AppendAllText(LogPath, line, Encoding.UTF8);
        }
        catch
        {
            // 日志失败不影响使用
        }
    }
}
