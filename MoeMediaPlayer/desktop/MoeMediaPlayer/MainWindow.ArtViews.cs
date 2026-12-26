using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MoeMediaPlayer;

public partial class MainWindow
{
    private Grid BuildCoverView()
    {
        var size = Math.Round(Math.Max(116, _layout.DiscSize * 1.4));
        var corner = new CornerRadius(size * 0.09);
        var g = new Grid { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var frame = new Border
        {
            Width = size, Height = size, CornerRadius = corner, Background = PlaybackBar.BgSoft,
            BorderBrush = PlaybackBar.Edge, BorderThickness = new Thickness(1), ClipToBounds = true,
        };
        var inner = new Grid();
        _coverFallback = BuildDefaultCover(size, corner);
        inner.Children.Add(_coverFallback);
        _coverImage = new Border { Background = null, CornerRadius = corner, Visibility = Visibility.Collapsed };
        inner.Children.Add(_coverImage);
        frame.Child = inner;
        // Viewbox(DownOnly)：窗口较矮 / 最小尺寸时自动等比缩小封面，避免被裁切
        g.Children.Add(new Viewbox
        {
            Stretch = Stretch.Uniform,
            StretchDirection = StretchDirection.DownOnly,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            Child = frame,
        });
        return g;
    }

    /// <summary>没有封面（或切歌待加载）时的默认播放器封面：水色渐变底 + 唱片纹路同心环 + 中心音符徽标 + 「暂无封面」标签。</summary>
    private static Border BuildDefaultCover(double size, CornerRadius corner)
    {
        var layer = new Grid();

        // 柔和高光叠加，增强玻璃质感
        var glass = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        glass.GradientStops.Add(new GradientStop(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF), 0));
        glass.GradientStops.Add(new GradientStop(Color.FromArgb(0x00, 0xFF, 0xFF, 0xFF), 0.55));
        glass.GradientStops.Add(new GradientStop(Color.FromArgb(0x26, 0x0A, 0x1A, 0x3A), 1));
        glass.Freeze();
        layer.Children.Add(new Border { Background = glass });

        // 唱片纹路：三圈同心圆环（不使用阴影，保持清晰轻量）
        var grooves = new Grid { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        foreach (var frac in new[] { 0.86, 0.68, 0.50 })
        {
            var d = size * frac;
            grooves.Children.Add(new Border
            {
                Width = d, Height = d, CornerRadius = new CornerRadius(d / 2),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x3D, 0xFF, 0xFF, 0xFF)), BorderThickness = new Thickness(1),
                IsHitTestVisible = false,
            });
        }
        layer.Children.Add(grooves);

        // 中心音符徽标
        var badgeSize = size * 0.34;
        layer.Children.Add(new Border
        {
            Width = badgeSize, Height = badgeSize, CornerRadius = new CornerRadius(badgeSize / 2),
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(Color.FromArgb(0x3D, 0x0F, 0x1B, 0x33)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x8C, 0xFF, 0xFF, 0xFF)), BorderThickness = new Thickness(1.5),
            Child = new TextBlock
            {
                Text = "♪", Foreground = Brushes.White, FontSize = Math.Round(badgeSize * 0.52), FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            },
        });

        // 底部「暂无封面」标签
        layer.Children.Add(new Border
        {
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, Math.Round(size * 0.075)),
            Padding = new Thickness(size * 0.06, size * 0.022, size * 0.06, size * 0.022),
            CornerRadius = new CornerRadius(size * 0.03),
            Background = new SolidColorBrush(Color.FromArgb(0x47, 0x0B, 0x18, 0x2E)),
            Child = new TextBlock
            {
                Text = "暂无封面", Foreground = new SolidColorBrush(Color.FromArgb(0xD9, 0xFF, 0xFF, 0xFF)),
                FontSize = Math.Round(Math.Max(10, size * 0.085)), FontWeight = FontWeights.Medium,
            },
        });

        return new Border { Background = Ui.BrGrad, CornerRadius = corner, Child = layer };
    }

    private Grid BuildDiscView()
    {
        var discSize = _layout.DiscSize;
        var g = new Grid { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        var disc = new Border
        {
            Width = discSize, Height = discSize, CornerRadius = new CornerRadius(discSize / 2), Background = Ui.BrGrad,
            Child = new TextBlock
            {
                Text = "♪", Foreground = Brushes.White, FontSize = Math.Round(discSize * 0.39), FontWeight = FontWeights.Bold,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            },
        };
        g.Children.Add(disc);
        g.Children.Add(new Border
        {
            Width = discSize * 0.76, Height = discSize * 0.76, CornerRadius = new CornerRadius(discSize * 0.38),
            BorderBrush = new SolidColorBrush(Color.FromArgb(60, 0xFF, 0xFF, 0xFF)), BorderThickness = new Thickness(1),
            IsHitTestVisible = false,
        });
        return g;
    }
}
