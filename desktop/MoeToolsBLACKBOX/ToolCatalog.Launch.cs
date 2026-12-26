using System.Diagnostics;
using System.IO;

namespace MoeToolsBLACKBOX;

public static partial class ToolCatalog
{
    /// <summary>启动对应程序（工作目录设为程序所在目录）。</summary>
    public static bool Launch(ToolEntry tool, out string error)
    {
        error = null;
        try
        {
            var path = tool.Found ? tool.ResolvedPath : Resolve(tool);
            if (string.IsNullOrEmpty(path) || !File.Exists(path))
            {
                error = L.T("未找到程序文件：") + tool.ExeName;
                return false;
            }
            var psi = new ProcessStartInfo
            {
                FileName = path,
                WorkingDirectory = Path.GetDirectoryName(path) ?? "",
                UseShellExecute = true,
            };
            Process.Start(psi);
            Diag.Log("launch " + tool.Id + ": " + path);
            return true;
        }
        catch (Exception ex)
        {
            error = ex.Message;
            Diag.Log("launch failed " + tool.Id + ": " + ex);
            return false;
        }
    }
}
