using System.IO;
using System.Text.Json.Nodes;

namespace MoeToolsBLACKBOX;

/// <summary>本机偏好设置：各工具的自定义程序路径（仅保存在本机）。</summary>
public static class Prefs
{
    public static string SiteStudioPath { get; set; } = "";
    public static string MediaPlayerPath { get; set; } = "";

    public static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MoeToolsBLACKBOX", "prefs.json");

    public static void Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return;
            var text = File.ReadAllText(FilePath).TrimStart('\uFEFF');
            if (JsonNode.Parse(text) is not JsonObject node) return;
            SiteStudioPath = ReadString(node, "siteStudioPath", "");
            MediaPlayerPath = ReadString(node, "mediaPlayerPath", "");
        }
        catch
        {
            // 配置损坏时使用默认值
        }
    }

    public static void Save()
    {
        try
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            var node = new JsonObject
            {
                ["siteStudioPath"] = SiteStudioPath ?? "",
                ["mediaPlayerPath"] = MediaPlayerPath ?? "",
            };
            File.WriteAllText(FilePath, node.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // 保存失败不影响使用
        }
    }

    public static void Apply()
    {
        L.SetLang("zh");
        Ui.ApplyTheme(true);
        Ui.SetFontScale(1.0);
    }

    private static string ReadString(JsonObject node, string key, string fallback)
    {
        try { return node[key] is JsonValue v && v.TryGetValue(out string s) ? s : fallback; }
        catch { return fallback; }
    }
}
