using System.Windows;
using System.Windows.Media;

namespace MoeToolsBLACKBOX;

/// <summary>水色系视觉常量与主题画刷（与 MoeSiteStudio / MoeMediaPlayer 同款水色系，纯代码构建界面，无 XAML）。</summary>
public static partial class Ui
{
    public static readonly Color ColBg = Color.FromRgb(0xF3, 0xFA, 0xFD);
    public static readonly Color ColBg2 = Color.FromRgb(0xE9, 0xF4, 0xFF);
    public static readonly Color ColPanel = Colors.White;
    public static readonly Color ColPanelSoft = Color.FromRgb(0xF5, 0xFB, 0xFE);
    public static readonly Color ColBorder = Color.FromRgb(0xDC, 0xED, 0xF5);
    public static readonly Color ColBorderStrong = Color.FromRgb(0xBF, 0xE0, 0xEC);
    public static readonly Color ColText = Color.FromRgb(0x1F, 0x42, 0x52);
    public static readonly Color ColMuted = Color.FromRgb(0x69, 0x92, 0xA3);
    public static readonly Color ColFaint = Color.FromRgb(0xA3, 0xC3, 0xCF);
    public static readonly Color ColPrimary = Color.FromRgb(0x3D, 0xBB, 0xD9);
    public static readonly Color ColPrimaryStrong = Color.FromRgb(0x1C, 0x98, 0xB8);
    public static readonly Color ColAccent = Color.FromRgb(0x6A, 0x8B, 0xFF);
    public static readonly Color ColDanger = Color.FromRgb(0xE0, 0x50, 0x6F);
    public static readonly Color ColDangerBg = Color.FromRgb(0xFF, 0xE6, 0xEE);
    public static readonly Color ColSoftBg = Color.FromRgb(0xEA, 0xF7, 0xFD);
    public static readonly Color ColHover = Color.FromRgb(0xE4, 0xF4, 0xFA);
    public static readonly Color ColWarnBg = Color.FromRgb(0xFF, 0xF9, 0xEC);
    public static readonly Color ColWarn = Color.FromRgb(0x9A, 0x6B, 0x06);
    public static readonly Color ColOk = Color.FromRgb(0x17, 0xA4, 0x8C);

    // 主题画刷：每次切换主题都创建全新实例（并重建样式与界面），绝不原地修改旧画刷（旧画刷可能已被冻结）。
    public static SolidColorBrush BrBg { get; private set; } = new(ColBg);
    public static SolidColorBrush BrBg2 { get; private set; } = new(ColBg2);
    public static SolidColorBrush BrPanel { get; private set; } = new(ColPanel);
    public static SolidColorBrush BrPanelSoft { get; private set; } = new(ColPanelSoft);
    public static SolidColorBrush BrBorder { get; private set; } = new(ColBorder);
    public static SolidColorBrush BrBorderStrong { get; private set; } = new(ColBorderStrong);
    public static SolidColorBrush BrText { get; private set; } = new(ColText);
    public static SolidColorBrush BrMuted { get; private set; } = new(ColMuted);
    public static SolidColorBrush BrFaint { get; private set; } = new(ColFaint);
    public static SolidColorBrush BrPrimary { get; private set; } = new(ColPrimary);
    public static SolidColorBrush BrPrimaryStrong { get; private set; } = new(ColPrimaryStrong);
    public static SolidColorBrush BrPrimarySoft { get; private set; } = new(Color.FromRgb(0xD8, 0xF3, 0xFA));
    public static SolidColorBrush BrAccent { get; private set; } = new(ColAccent);
    public static SolidColorBrush BrDanger { get; private set; } = new(ColDanger);
    public static SolidColorBrush BrDangerBg { get; private set; } = new(ColDangerBg);
    public static SolidColorBrush BrSoftBg { get; private set; } = new(ColSoftBg);
    public static SolidColorBrush BrHover { get; private set; } = new(ColHover);
    public static SolidColorBrush BrWarnBg { get; private set; } = new(ColWarnBg);
    public static SolidColorBrush BrWarn { get; private set; } = new(ColWarn);
    public static SolidColorBrush BrOk { get; private set; } = new(ColOk);
    public static SolidColorBrush BrSelection { get; private set; } = new(Color.FromRgb(0x7F, 0xD0, 0xE8));
    public static LinearGradientBrush BrGrad { get; private set; } = NewGrad(0x35B7D8, 0x6B90F8);

    public static bool IsDark { get; private set; }
    public static double FontScale { get; private set; } = 1.0;
}
