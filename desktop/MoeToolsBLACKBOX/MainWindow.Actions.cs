using System.IO;
using System.Windows;
using System.Windows.Controls;

namespace MoeToolsBLACKBOX;

public partial class MainWindow
{
    /// <summary>启动工具：未找到时弹出定位对话框；短时间内的重复触发（双击）直接忽略。</summary>
    private void LaunchTool(ToolEntry tool)
    {
        long now = Environment.TickCount64;
        if (now - _lastLaunchTick < 800) return;
        _lastLaunchTick = now;
        if (!tool.Found)
        {
            LocateTool(tool);
            return;
        }
        if (!ToolCatalog.Launch(tool, out var err))
            Dialogs.Warn(this, L.T("启动失败：") + err);
    }

    /// <summary>打开文件对话框定位程序 exe（必须是对应的程序文件名），保存到本机设置后重建界面。</summary>
    private void LocateTool(ToolEntry tool)
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Title = L.T("定位程序：") + tool.ExeName,
            Filter = L.T("程序文件 (*.exe)|*.exe"),
            CheckFileExists = true,
            Multiselect = false,
            FileName = tool.ExeName,
        };
        try
        {
            var dir = Path.GetDirectoryName(ToolCatalog.DefaultHintPath(tool));
            var appDir = Path.GetDirectoryName(Environment.ProcessPath);
            dlg.InitialDirectory = !string.IsNullOrEmpty(dir) && Directory.Exists(dir)
                ? dir
                : (!string.IsNullOrEmpty(appDir) ? appDir : AppContext.BaseDirectory);
        }
        catch { }
        if (dlg.ShowDialog(this) != true) return;
        var chosen = dlg.FileName;
        if (!string.Equals(Path.GetFileName(chosen), tool.ExeName, StringComparison.OrdinalIgnoreCase))
        {
            Dialogs.Warn(this, L.T("请选择对应的程序文件：") + tool.ExeName);
            return;
        }
        if (tool.Id == ToolCatalog.SiteStudioId) Prefs.SiteStudioPath = chosen;
        else Prefs.MediaPlayerPath = chosen;
        Prefs.Save();
        _tools = ToolCatalog.Create();
        _selectedToolId = null;
        BuildUi();
    }
}
