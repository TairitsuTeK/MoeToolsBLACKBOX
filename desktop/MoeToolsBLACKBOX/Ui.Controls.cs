using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace MoeToolsBLACKBOX;

public static partial class Ui
{
    /// <summary>鼠标悬停时轻微放大（带回弹缓动），离开还原。</summary>
    public static void AddHoverScale(FrameworkElement el, double to = 1.04, double ms = 140)
    {
        if (el == null) return;
        var st = el.RenderTransform as ScaleTransform;
        if (st == null)
        {
            st = new ScaleTransform(1, 1);
            el.RenderTransform = st;
            el.RenderTransformOrigin = new Point(0.5, 0.5);
        }
        el.MouseEnter += (s, e) => AnimateScale(st, to, ms);
        el.MouseLeave += (s, e) => AnimateScale(st, 1.0, ms);
    }

    private static void AnimateScale(ScaleTransform st, double to, double ms)
    {
        var ease = new CubicEase { EasingMode = EasingMode.EaseOut };
        var dur = TimeSpan.FromMilliseconds(ms);
        st.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(to, dur) { EasingFunction = ease });
        st.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(to, dur) { EasingFunction = ease });
    }

    public static TextBlock Text(string text, double size = 13, Brush fg = null, bool bold = false, bool wrap = false)
        => new()
        {
            Text = L.T(text ?? ""),
            FontSize = Fs(size),
            Foreground = fg ?? BrText,
            FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
            TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
            VerticalAlignment = VerticalAlignment.Center,
        };

    /// <summary>圆角按钮（主按钮 = 水色渐变；普通按钮 = 面板底描边）。</summary>
    public static Button Btn(string text, bool primary, Action onClick, bool small = false)
    {
        var b = new Button
        {
            Content = L.T(text),
            FontSize = Fs(small ? 12 : 13),
            FontWeight = FontWeights.SemiBold,
            Padding = small ? new Thickness(10, 4, 10, 4) : new Thickness(14, 7, 14, 7),
            Cursor = Cursors.Hand,
            BorderThickness = new Thickness(1),
            Foreground = primary ? Brushes.White : BrText,
            Background = primary ? BrGrad : BrPanel,
            BorderBrush = primary ? Brushes.Transparent : BrBorderStrong,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var bd = new FrameworkElementFactory(typeof(Border), "bd");
        bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(small ? 8 : 11));
        bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Button.BackgroundProperty));
        bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Button.BorderBrushProperty));
        bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Button.BorderThicknessProperty));
        bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Button.PaddingProperty));
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        bd.AppendChild(cp);
        var tpl = new ControlTemplate(typeof(Button)) { VisualTree = bd };

        var hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
        hover.Setters.Add(new Setter(Border.BackgroundProperty, (Brush)(primary ? BrGrad : BrHover), "bd"));
        if (!primary) hover.Setters.Add(new Setter(Border.BorderBrushProperty, BrPrimary, "bd"));
        var pressed = new Trigger { Property = ButtonBase.IsPressedProperty, Value = true };
        pressed.Setters.Add(new Setter(UIElement.OpacityProperty, 0.82, "bd"));
        var disabled = new Trigger { Property = UIElement.IsEnabledProperty, Value = false };
        disabled.Setters.Add(new Setter(UIElement.OpacityProperty, 0.45, "bd"));
        tpl.Triggers.Add(hover);
        tpl.Triggers.Add(pressed);
        tpl.Triggers.Add(disabled);
        b.Template = tpl;
        b.Click += (s, e) => onClick?.Invoke();
        return b;
    }
}
