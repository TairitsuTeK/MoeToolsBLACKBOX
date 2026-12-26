namespace MoeMediaPlayer;

/// <summary>播放顺序：列表顺序 / 随机播放 / 单曲循环。</summary>
public static class PlayModes
{
    public const string Sequence = "sequence";
    public const string Shuffle = "shuffle";
    public const string Single = "single";

    public static string Normalize(string mode) => mode switch
    {
        Shuffle => Shuffle,
        Single => Single,
        _ => Sequence,
    };

    public static string Next(string mode) => Normalize(mode) switch
    {
        Sequence => Shuffle,
        Shuffle => Single,
        _ => Sequence,
    };

    public static string Label(string mode) => Normalize(mode) switch
    {
        Shuffle => "随机播放",
        Single => "单曲循环",
        _ => "列表顺序",
    };

    public static string ShortLabel(string mode) => Normalize(mode) switch
    {
        Shuffle => "🔀 随机",
        Single => "🔂 单曲",
        _ => "🔁 顺序",
    };
}
