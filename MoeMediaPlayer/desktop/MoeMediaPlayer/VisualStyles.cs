namespace MoeMediaPlayer;

/// <summary>音频播放区域的可视化样式（右键播放界面或点击「播放样式」按钮选择）。</summary>
public static class VisualStyles
{
    public const string Cover = "cover";
    public const string Disc = "disc";
    // 内部键名沿用 waveform，兼容旧版 prefs.json 中已保存的 visualStyle（界面显示为「现代音频可视化」）
    public const string Waveform = "waveform";
    public const string Winamp = "winamp";

    public static string Normalize(string style) => style switch
    {
        Disc => Disc,
        Waveform => Waveform,
        Winamp => Winamp,
        _ => Cover,
    };

    public static string Label(string style) => Normalize(style) switch
    {
        Disc => "水色唱片",
        Waveform => "现代音频可视化",
        Winamp => "经典频谱（Winamp 风格）",
        _ => "歌曲封面",
    };

    /// <summary>由媒体路径生成稳定的伪随机种子，使每首歌拥有不同但固定的可视化形态。</summary>
    public static int SeedOf(string path)
    {
        if (string.IsNullOrEmpty(path)) return 7;
        unchecked
        {
            int h = 17;
            for (int i = 0; i < path.Length; i++) h = h * 31 + char.ToLowerInvariant(path[i]);
            h ^= h >> 15;
            h *= 0x2c1b3c6d;
            h ^= h >> 12;
            return h & 0x7FFFFFFF;
        }
    }
}
