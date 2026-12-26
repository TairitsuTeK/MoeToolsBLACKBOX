using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace MoeSiteStudio;

/// <summary>
/// Windows 11 风格的外部窗口阴影：给无边框透明弹窗在卡片外侧留出一圈透明边距，
/// 用三层由紧到松的柔和黑色投影（贴边描影 + 主投影 + 环境光晕）做出与系统窗口一致的悬浮层次，
/// 让重叠的窗口能清楚区分前后关系。主窗口使用 DWM 原生阴影（见 Win11.cs / MainWindow.Util.cs）。
/// </summary>
public static class WindowShadow
{
    /// <summary>卡片外侧为阴影预留的透明边距（DIP）；带阴影的窗口总尺寸 = 卡片尺寸 + 2 × Pad。</summary>
    public const double Pad = 36;

    /// <summary>
    /// 生成铺满整个窗口的阴影底板（放在卡片下方、与卡片同一个 Grid 中，卡片后添加即可盖住黑色底衬）。
    /// 各层比卡片略向内收，避免底衬从卡片圆角边缘露出；投影统一向下偏移，底部更明显，贴近 Windows 11 窗口观感。
    /// </summary>
    public static Grid Backdrop(double cornerRadius)
    {
        var host = new Grid { IsHitTestVisible = false };
        // 自下而上：远距离环境光晕 → 主投影 → 贴边描影（强化窗口轮廓）
        host.Children.Add(Layer(cornerRadius, 2.0, 28, 8, 0.18)); // 环境光晕：大范围柔和扩散
        host.Children.Add(Layer(cornerRadius, 1.5, 14, 4, 0.20)); // 主投影：窗口边缘外侧的过渡
        host.Children.Add(Layer(cornerRadius, 1.0, 5, 1, 0.16));  // 贴边描影：紧贴边缘的清晰轮廓
        return host;
    }

    private static Border Layer(double radius, double inset, double blur, double depth, double opacity)
    {
        var black = Color.FromRgb(0x00, 0x00, 0x00);
        return new Border
        {
            Margin = new Thickness(Pad + inset),
            CornerRadius = new CornerRadius(Math.Max(0, radius - inset)),
            Background = new SolidColorBrush(black),
            Effect = new DropShadowEffect
            {
                BlurRadius = blur,
                ShadowDepth = depth,
                Direction = 270, // 正下方偏移（WPF 角度：270° 朝下），底部阴影比顶部更明显
                Opacity = opacity,
                Color = black,
                RenderingBias = RenderingBias.Quality,
            },
        };
    }
}
