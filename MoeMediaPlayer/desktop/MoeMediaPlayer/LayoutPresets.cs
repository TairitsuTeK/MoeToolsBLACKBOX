namespace MoeMediaPlayer;

/// <summary>界面排版预设：控制窗口默认尺寸、卡片留白、播放列表宽度与整体字号密度。</summary>
public sealed class LayoutMetrics
{
    public string Key = "compact";
    public string Label = "紧凑";
    public double TargetWidth = 960;
    public double TargetHeight = 620;
    public double MinWidth = 760;
    public double MinHeight = 480;
    public double TitleBarHeight = 34;
    public double CaptionButtonWidth = 42;
    public double RootMarginX = 10;
    public double RootMarginTop = 4;
    public double RootMarginBottom = 10;
    public double HeaderGap = 8;
    public double ColumnGap = 8;
    public double PlaylistWidth = 244;
    public double CardPaddingH = 10;
    public double CardPaddingV = 8;
    public double CardRadius = 15;
    public double DisplayRadius = 16;
    public double FontScale = 0.95;
    public bool ShowSubtitle = false;
    public bool ShowHint = false;
    public bool ShowSpeedState = false;
    public double LogoSize = 30;
    public double HeaderTitleSize = 17;
    public double ListRowPadding = 5;
    public double ListRowMargin = 4;
    public double ListIconSize = 24;
    public double ListItemRadius = 9;
    public double VolumeSliderWidth = 88;
    public double SpeedSliderWidth = 136;
    public double TransportButtonWidth = 34;
    public double TransportButtonHeight = 32;
    public double PlayButtonWidth = 46;
    public double PlayButtonHeight = 36;
    public double SectionGap = 7;
    public double DiscSize = 112;
    public double PlayDiameter = 52;
    public double BarIconSize = 32;
    public double BarGlyphSize = 16;
}

public static class Layouts
{
    public const string Compact = "compact";
    public const string Standard = "standard";
    public const string Spacious = "spacious";

    public static readonly LayoutMetrics CompactMetrics = new()
    {
        Key = Compact, Label = "紧凑",
        TargetWidth = 960, TargetHeight = 620, MinWidth = 760, MinHeight = 480,
        TitleBarHeight = 34, CaptionButtonWidth = 42,
        RootMarginX = 10, RootMarginTop = 4, RootMarginBottom = 10, HeaderGap = 8,
        ColumnGap = 8, PlaylistWidth = 244, CardPaddingH = 10, CardPaddingV = 8,
        CardRadius = 15, DisplayRadius = 16, FontScale = 0.95,
        ShowSubtitle = false, ShowHint = false, ShowSpeedState = false,
        LogoSize = 30, HeaderTitleSize = 17, ListRowPadding = 5, ListRowMargin = 4,
        ListIconSize = 24, ListItemRadius = 9, VolumeSliderWidth = 88, SpeedSliderWidth = 136,
        TransportButtonWidth = 34, TransportButtonHeight = 32, PlayButtonWidth = 46, PlayButtonHeight = 36,
        SectionGap = 7, DiscSize = 112,
        PlayDiameter = 52, BarIconSize = 32, BarGlyphSize = 16,
    };

    public static readonly LayoutMetrics StandardMetrics = new()
    {
        Key = Standard, Label = "标准",
        TargetWidth = 1100, TargetHeight = 700, MinWidth = 800, MinHeight = 520,
        TitleBarHeight = 38, CaptionButtonWidth = 46,
        RootMarginX = 12, RootMarginTop = 5, RootMarginBottom = 12, HeaderGap = 10,
        ColumnGap = 10, PlaylistWidth = 288, CardPaddingH = 12, CardPaddingV = 10,
        CardRadius = 18, DisplayRadius = 22, FontScale = 1.0,
        ShowSubtitle = true, ShowHint = true, ShowSpeedState = true,
        LogoSize = 34, HeaderTitleSize = 19, ListRowPadding = 7, ListRowMargin = 6,
        ListIconSize = 28, ListItemRadius = 11, VolumeSliderWidth = 120, SpeedSliderWidth = 168,
        TransportButtonWidth = 40, TransportButtonHeight = 36, PlayButtonWidth = 52, PlayButtonHeight = 40,
        SectionGap = 10, DiscSize = 144,
        PlayDiameter = 56, BarIconSize = 34, BarGlyphSize = 18,
    };

    public static readonly LayoutMetrics SpaciousMetrics = new()
    {
        Key = Spacious, Label = "宽松",
        TargetWidth = 1260, TargetHeight = 800, MinWidth = 880, MinHeight = 580,
        TitleBarHeight = 40, CaptionButtonWidth = 48,
        RootMarginX = 16, RootMarginTop = 6, RootMarginBottom = 16, HeaderGap = 12,
        ColumnGap = 14, PlaylistWidth = 336, CardPaddingH = 16, CardPaddingV = 13,
        CardRadius = 22, DisplayRadius = 22, FontScale = 1.06,
        ShowSubtitle = true, ShowHint = true, ShowSpeedState = true,
        LogoSize = 38, HeaderTitleSize = 21, ListRowPadding = 8, ListRowMargin = 7,
        ListIconSize = 30, ListItemRadius = 12, VolumeSliderWidth = 136, SpeedSliderWidth = 190,
        TransportButtonWidth = 44, TransportButtonHeight = 38, PlayButtonWidth = 58, PlayButtonHeight = 44,
        SectionGap = 12, DiscSize = 168,
        PlayDiameter = 60, BarIconSize = 38, BarGlyphSize = 19,
    };

    public static string Normalize(string key) => key switch
    {
        Standard => Standard,
        Spacious => Spacious,
        _ => Compact,
    };

    public static LayoutMetrics Get(string key) => Normalize(key) switch
    {
        Standard => StandardMetrics,
        Spacious => SpaciousMetrics,
        _ => CompactMetrics,
    };
}
