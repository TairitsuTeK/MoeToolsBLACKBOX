using System.Windows;
using System.Windows.Media;

namespace MoeToolsBLACKBOX;

public static partial class Ui
{
    /// <summary>窗口背景渐变中间色（随主题变化）。</summary>
    public static Color BgGradMid => IsDark ? Color.FromRgb(0x12, 0x20, 0x2A) : Color.FromRgb(0xEF, 0xF9, 0xFE);
    /// <summary>窗口背景渐变结束色（随主题变化）。</summary>
    public static Color BgGradEnd => IsDark ? Color.FromRgb(0x17, 0x2C, 0x3D) : Color.FromRgb(0xE3, 0xEE, 0xFF);

    private static Color ColorOf(uint rgb) => Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb);

    private static SolidColorBrush NewBrush(uint rgb)
    {
        var b = new SolidColorBrush(ColorOf(rgb));
        b.Freeze();
        return b;
    }

    private static LinearGradientBrush NewGrad(uint a, uint b)
    {
        var g = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        g.GradientStops.Add(new GradientStop(ColorOf(a), 0));
        g.GradientStops.Add(new GradientStop(ColorOf(b), 1));
        g.Freeze();
        return g;
    }

    /// <summary>切换应用界面主题（浅色 / 深色）：重建全部画刷实例，配合界面与样式的整体重建。</summary>
    public static void ApplyTheme(bool dark)
    {
        IsDark = dark;
        if (dark)
        {
            BrBg = NewBrush(0x0E161D); BrBg2 = NewBrush(0x12202A); BrPanel = NewBrush(0x16242E); BrPanelSoft = NewBrush(0x1C2E3A);
            BrBorder = NewBrush(0x273D4B); BrBorderStrong = NewBrush(0x37586B); BrText = NewBrush(0xE4F1F8); BrMuted = NewBrush(0x98B6C6);
            BrFaint = NewBrush(0x648494); BrPrimary = NewBrush(0x4FC1E0); BrPrimaryStrong = NewBrush(0x8ADCF2); BrPrimarySoft = NewBrush(0x1E3F4E);
            BrAccent = NewBrush(0x8EA2FF); BrDanger = NewBrush(0xFF7A97); BrDangerBg = NewBrush(0x472430); BrSoftBg = NewBrush(0x213A48);
            BrHover = NewBrush(0x223B49); BrWarnBg = NewBrush(0x3A3220); BrWarn = NewBrush(0xF5C86B); BrOk = NewBrush(0x4CD6B8);
            BrSelection = NewBrush(0x3B6C82);
            BrGrad = NewGrad(0x2A9FC4, 0x5675E8);
        }
        else
        {
            BrBg = NewBrush(0xF3FAFD); BrBg2 = NewBrush(0xE9F4FF); BrPanel = NewBrush(0xFFFFFF); BrPanelSoft = NewBrush(0xF5FBFE);
            BrBorder = NewBrush(0xDCEDF5); BrBorderStrong = NewBrush(0xBFE0EC); BrText = NewBrush(0x1F4252); BrMuted = NewBrush(0x6992A3);
            BrFaint = NewBrush(0xA3C3CF); BrPrimary = NewBrush(0x3DBBD9); BrPrimaryStrong = NewBrush(0x1C98B8); BrPrimarySoft = NewBrush(0xD8F3FA);
            BrAccent = NewBrush(0x6A8BFF); BrDanger = NewBrush(0xE0506F); BrDangerBg = NewBrush(0xFFE6EE); BrSoftBg = NewBrush(0xEAF7FD);
            BrHover = NewBrush(0xE4F4FA); BrWarnBg = NewBrush(0xFFF9EC); BrWarn = NewBrush(0x9A6B06); BrOk = NewBrush(0x17A48C);
            BrSelection = NewBrush(0x7FD0E8);
            BrGrad = NewGrad(0x35B7D8, 0x6B90F8);
        }
    }

    public static void SetFontScale(double scale) => FontScale = Math.Clamp(scale, 0.85, 1.3);

    /// <summary>按界面缩放计算字号并取整为整数像素，避免 WPF 以分数像素排布文字造成模糊。</summary>
    public static double Fs(double size) => Math.Max(8, Math.Round(size * FontScale));
}
