using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MoeToolsBLACKBOX;

/// <summary>现代样式：圆角提示框等通用控件模板（纯 C# 构建，无 XAML）。</summary>
public static partial class Ui
{
    public static ResourceDictionary BuildStyles()
    {
        var res = new ResourceDictionary();
        res[typeof(ToolTip)] = MakeToolTipStyle();
        return res;
    }

    internal static Style MakeToolTipStyle()
    {
        var st = new Style(typeof(ToolTip));
        st.Setters.Add(new Setter(Control.BackgroundProperty, BrPanel));
        st.Setters.Add(new Setter(Control.ForegroundProperty, BrText));
        st.Setters.Add(new Setter(Control.BorderBrushProperty, BrBorderStrong));
        st.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(1)));
        st.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(9, 5, 9, 5)));
        st.Setters.Add(new Setter(Control.FontSizeProperty, Fs(12)));

        var bd = new FrameworkElementFactory(typeof(Border), "bd");
        bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(8));
        bd.SetValue(Border.SnapsToDevicePixelsProperty, true);
        bd.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(Control.BackgroundProperty));
        bd.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(Control.BorderBrushProperty));
        bd.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(Control.BorderThicknessProperty));
        bd.SetValue(Border.PaddingProperty, new TemplateBindingExtension(Control.PaddingProperty));
        var cp = new FrameworkElementFactory(typeof(ContentPresenter));
        cp.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        cp.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        bd.AppendChild(cp);
        st.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate(typeof(ToolTip)) { VisualTree = bd }));
        return st;
    }
}
