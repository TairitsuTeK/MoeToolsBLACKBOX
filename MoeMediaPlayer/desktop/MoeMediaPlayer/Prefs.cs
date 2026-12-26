using System.IO;
using System.Text.Json.Nodes;

namespace MoeMediaPlayer;

/// <summary>播放器界面偏好设置（深浅色主题、播放顺序、界面排版预设、播放区域样式），仅保存在本机。</summary>
public static class Prefs
{
    public static bool Dark { get; set; }
    public static string PlayMode { get; set; } = PlayModes.Sequence;
    public static string Layout { get; set; } = Layouts.Compact;
    public static string VisualStyle { get; set; } = VisualStyles.Cover;

    public static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MoeMediaPlayer", "prefs.json");

    public static void Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return;
            var text = File.ReadAllText(FilePath).TrimStart('\uFEFF');
            if (JsonNode.Parse(text) is not JsonObject node) return;
            Dark = J.B(node, "dark", false);
            PlayMode = PlayModes.Normalize(J.S(node, "playMode", PlayModes.Sequence));
            Layout = Layouts.Normalize(J.S(node, "layout", Layouts.Compact));
            VisualStyle = VisualStyles.Normalize(J.S(node, "visualStyle", VisualStyles.Cover));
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
            var node = new JsonObject { ["dark"] = Dark, ["playMode"] = PlayMode, ["layout"] = Layout, ["visualStyle"] = VisualStyle };
            File.WriteAllText(FilePath, node.ToJsonString(new System.Text.Json.JsonSerializerOptions { WriteIndented = true }));
        }
        catch
        {
            // 保存失败不影响使用
        }
    }

    public static void Apply()
    {
        Ui.ApplyTheme(Dark);
        Ui.SetFontScale(Layouts.Get(Layout).FontScale);
    }
}
