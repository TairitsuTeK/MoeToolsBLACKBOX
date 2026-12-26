namespace MoeMediaPlayer;

public sealed partial class PlayerEngine
{
    internal static string FormatSpeed(double speed)
        => speed.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);

    /// <summary>视频倍速滤镜：按倍速缩放 PTS，使视频画面与变速后的音频保持同步。</summary>
    internal static string BuildVideoFilter(double speed)
        => "setpts=PTS/" + FormatSpeed(speed);

    /// <summary>
    /// 音频倍速滤镜：
    /// - pitchWithSpeed=false：atempo 改变速度但保持原音调（超过 2 倍 / 低于 0.5 倍时自动串联）；
    /// - pitchWithSpeed=true：asetrate 按倍速改变采样率解释，再 aresample 回原采样率，使音调与速度同步升降。
    /// </summary>
    internal static string BuildAudioFilter(double speed, bool pitchWithSpeed, int sampleRate)
    {
        speed = Math.Clamp(speed, 0.5, 2.0);
        var inv = System.Globalization.CultureInfo.InvariantCulture;
        if (pitchWithSpeed)
        {
            int rate = sampleRate > 0 ? sampleRate : 48000;
            return $"asetrate={rate}*{FormatSpeed(speed)},aresample={rate}";
        }
        double remain = speed;
        var parts = new List<string>();
        while (remain > 2.0 + 1e-9)
        {
            parts.Add("atempo=2.0");
            remain /= 2.0;
        }
        while (remain < 0.5 - 1e-9)
        {
            parts.Add("atempo=0.5");
            remain /= 0.5;
        }
        parts.Add("atempo=" + remain.ToString("0.###", inv));
        return string.Join(",", parts);
    }
}
