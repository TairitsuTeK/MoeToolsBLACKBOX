using System.Collections.Generic;

namespace MoeToolsBLACKBOX;

/// <summary>界面文字查字典（默认中文；预留 English 供后续扩展，未命中时回退中文）。</summary>
public static partial class L
{
    public static string Lang { get; private set; } = "zh";
    public static bool IsEn => Lang == "en";

    private static readonly Dictionary<string, string> En = new()
    {
        ["关闭"] = "Close",
        ["最小化"] = "Minimize",
        ["确定"] = "OK",
        ["双击打开"] = "Double-click to open",
        ["定位程序："] = "Locate program: ",
        ["程序文件 (*.exe)|*.exe"] = "Program (*.exe)|*.exe",
        ["请选择对应的程序文件："] = "Please select the matching program file: ",
        ["未找到程序文件："] = "Program file not found: ",
        ["启动失败："] = "Launch failed: ",
    };

    public static void SetLang(string lang) =>
        Lang = string.Equals(lang, "en", System.StringComparison.OrdinalIgnoreCase) ? "en" : "zh";

    public static string T(string zh)
    {
        if (string.IsNullOrEmpty(zh) || Lang != "en") return zh ?? "";
        return En.TryGetValue(zh, out var en) ? en : zh;
    }

    /// <summary>直接指定中英文（用于动态拼接文本）。</summary>
    public static string T(string zh, string en) => Lang == "en" ? en : zh;
}
