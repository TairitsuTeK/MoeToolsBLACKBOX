using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace MoeMediaPlayer;

/// <summary>深色播放栏滑动条使用的 Track（Track.Thumb 不是依赖属性，需要代码子类创建内部部件）。</summary>
public sealed class BarSliderTrack : Track
{
    public BarSliderTrack()
    {
        DecreaseRepeatButton = new RepeatButton { Focusable = false, Template = PlaybackBar.EmptyRepeatTemplate };
        IncreaseRepeatButton = new RepeatButton { Focusable = false, Template = PlaybackBar.EmptyRepeatTemplate };
        Thumb = new Thumb { Focusable = false, Template = PlaybackBar.DarkThumbTemplate };
    }
}

public static partial class PlaybackBar
{
    private static ControlTemplate _emptyRepeatTemplate;
    private static ControlTemplate _darkThumbTemplate;
    private static Style _iconStyle;
    private static Style _darkSliderStyle;
    private static Style _darkCheckStyle;
    private static Style _menuRowStyle;

    internal static ControlTemplate EmptyRepeatTemplate => _emptyRepeatTemplate ??= BuildEmptyRepeatTemplate();
    internal static ControlTemplate DarkThumbTemplate => _darkThumbTemplate ??= BuildDarkThumbTemplate();
    internal static Style IconStyle => _iconStyle ??= BuildIconStyle();
    private static Style DarkSliderStyle => _darkSliderStyle ??= BuildDarkSliderStyle();
    private static Style DarkCheckStyle => _darkCheckStyle ??= BuildDarkCheckStyle();
    private static Style MenuRowStyle => _menuRowStyle ??= BuildMenuRowStyle();

    private static ControlTemplate BuildEmptyRepeatTemplate()
    {
        var bd = Ui.F(typeof(Border));
        Ui.Sv(bd, Border.BackgroundProperty, Brushes.Transparent);
        return new ControlTemplate(typeof(RepeatButton)) { VisualTree = bd };
    }

    private static ControlTemplate BuildDarkThumbTemplate()
    {
        var bd = Ui.F(typeof(Border), "knob");
        Ui.Sv(bd, FrameworkElement.WidthProperty, 13.0);
        Ui.Sv(bd, FrameworkElement.HeightProperty, 13.0);
        Ui.Sv(bd, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        Ui.Sv(bd, Border.CornerRadiusProperty, new CornerRadius(6.5));
        Ui.Sv(bd, Border.BackgroundProperty, KnobLight);
        var tpl = new ControlTemplate(typeof(Thumb)) { VisualTree = bd };
        tpl.Triggers.Add(Ui.Tr(UIElement.IsMouseOverProperty, true, (Border.BackgroundProperty, Accent, "knob")));
        tpl.Triggers.Add(Ui.Tr(Thumb.IsDraggingProperty, true, (Border.BackgroundProperty, Accent, "knob")));
        return tpl;
    }

    private static Style BuildIconStyle()
    {
        var st = new Style(typeof(Button));
        st.Setters.Add(new Setter(UIElement.FocusableProperty, false));
        st.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));
        st.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        st.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
        st.Setters.Add(new Setter(Control.PaddingProperty, new Thickness(0)));
        var bd = Ui.F(typeof(Border), "bd");
        Ui.Sv(bd, Border.CornerRadiusProperty, new CornerRadius(10));
        Ui.Sv(bd, Border.BackgroundProperty, Brushes.Transparent);
        var cp = Ui.F(typeof(ContentPresenter));
        Ui.Sv(cp, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        Ui.Sv(cp, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        bd.AppendChild(cp);
        var tpl = new ControlTemplate(typeof(Button)) { VisualTree = bd };
        tpl.Triggers.Add(Ui.Tr(UIElement.IsMouseOverProperty, true, (Border.BackgroundProperty, Hover, "bd")));
        tpl.Triggers.Add(Ui.Tr(ButtonBase.IsPressedProperty, true, (Border.BackgroundProperty, Pressed, "bd"), (UIElement.OpacityProperty, 0.85, "bd")));
        tpl.Triggers.Add(Ui.Tr(UIElement.IsEnabledProperty, false, (UIElement.OpacityProperty, 0.4, "bd")));
        st.Setters.Add(new Setter(Control.TemplateProperty, tpl));
        return st;
    }

    private static Style BuildDarkSliderStyle()
    {
        var st = new Style(typeof(Slider));
        st.Setters.Add(new Setter(FrameworkElement.HeightProperty, 22.0));
        st.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        st.Setters.Add(new Setter(UIElement.FocusableProperty, false));
        var root = Ui.F(typeof(Grid));
        Ui.Sv(root, Panel.BackgroundProperty, Brushes.Transparent);
        var rail = Ui.F(typeof(Border));
        Ui.Sv(rail, FrameworkElement.HeightProperty, 4.0);
        Ui.Sv(rail, Border.CornerRadiusProperty, new CornerRadius(2));
        Ui.Sv(rail, Border.BackgroundProperty, RailDim);
        Ui.Sv(rail, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        Ui.Sv(rail, FrameworkElement.MarginProperty, new Thickness(7, 0, 7, 0));
        Ui.Sv(rail, UIElement.IsHitTestVisibleProperty, false);
        root.AppendChild(rail);
        var track = Ui.F(typeof(BarSliderTrack), "PART_Track");
        Ui.Sv(track, FrameworkElement.MarginProperty, new Thickness(5, 0, 5, 0));
        Ui.Tb2(track, Track.MinimumProperty, RangeBase.MinimumProperty);
        Ui.Tb2(track, Track.MaximumProperty, RangeBase.MaximumProperty);
        Ui.Tb2(track, Track.ValueProperty, RangeBase.ValueProperty);
        Ui.Sv(track, Track.IsDirectionReversedProperty, false);
        root.AppendChild(track);
        st.Setters.Add(new Setter(Control.TemplateProperty, new ControlTemplate(typeof(Slider)) { VisualTree = root }));
        return st;
    }

    private static Style BuildDarkCheckStyle()
    {
        var st = new Style(typeof(CheckBox));
        st.Setters.Add(new Setter(Control.ForegroundProperty, Text));
        st.Setters.Add(new Setter(UIElement.FocusableProperty, false));
        st.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));
        var dock = Ui.F(typeof(DockPanel));
        var box = Ui.F(typeof(Border), "box");
        Ui.Sv(box, FrameworkElement.WidthProperty, 16.0);
        Ui.Sv(box, FrameworkElement.HeightProperty, 16.0);
        Ui.Sv(box, Border.CornerRadiusProperty, new CornerRadius(4.5));
        Ui.Sv(box, Border.BackgroundProperty, Brushes.Transparent);
        Ui.Sv(box, Border.BorderBrushProperty, Rail);
        Ui.Sv(box, Border.BorderThicknessProperty, new Thickness(1.5));
        Ui.Sv(box, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        Ui.Sv(box, DockPanel.DockProperty, Dock.Left);
        var mark = Ui.F(typeof(System.Windows.Shapes.Path), "mark");
        Ui.Sv(mark, System.Windows.Shapes.Path.DataProperty, Geometry.Parse("M 3 8 L 6.5 11.5 L 12.5 4.5"));
        Ui.Sv(mark, System.Windows.Shapes.Shape.StrokeProperty, Brushes.White);
        Ui.Sv(mark, System.Windows.Shapes.Shape.StrokeThicknessProperty, 2.0);
        Ui.Sv(mark, System.Windows.Shapes.Shape.StrokeStartLineCapProperty, PenLineCap.Round);
        Ui.Sv(mark, System.Windows.Shapes.Shape.StrokeEndLineCapProperty, PenLineCap.Round);
        Ui.Sv(mark, UIElement.VisibilityProperty, Visibility.Collapsed);
        Ui.Sv(mark, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        Ui.Sv(mark, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        box.AppendChild(mark);
        dock.AppendChild(box);
        var cp = Ui.F(typeof(ContentPresenter), "content");
        Ui.Sv(cp, FrameworkElement.MarginProperty, new Thickness(7, 0, 0, 0));
        Ui.Sv(cp, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        Ui.BindTo(cp, ContentPresenter.ContentProperty, "Content");
        Ui.BindTo(cp, ContentPresenter.ContentTemplateProperty, "ContentTemplate");
        dock.AppendChild(cp);
        var tpl = new ControlTemplate(typeof(CheckBox)) { VisualTree = dock };
        tpl.Triggers.Add(Ui.Tr(UIElement.IsMouseOverProperty, true, (Border.BorderBrushProperty, Accent, "box")));
        tpl.Triggers.Add(Ui.Tr(UIElement.IsEnabledProperty, false, (UIElement.OpacityProperty, 0.5, "")));
        tpl.Triggers.Add(Ui.Tr(ToggleButton.IsCheckedProperty, true,
            (Border.BackgroundProperty, Accent, "box"),
            (Border.BorderBrushProperty, Accent, "box"),
            (UIElement.VisibilityProperty, Visibility.Visible, "mark")));
        st.Setters.Add(new Setter(Control.TemplateProperty, tpl));
        return st;
    }

    private static Style BuildMenuRowStyle()
    {
        var st = new Style(typeof(Button));
        st.Setters.Add(new Setter(UIElement.FocusableProperty, false));
        st.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));
        st.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        st.Setters.Add(new Setter(Control.ForegroundProperty, Text));
        st.Setters.Add(new Setter(Control.BorderThicknessProperty, new Thickness(0)));
        st.Setters.Add(new Setter(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Stretch));
        var bd = Ui.F(typeof(Border), "bd");
        Ui.Sv(bd, Border.CornerRadiusProperty, new CornerRadius(8));
        Ui.Sv(bd, Border.BackgroundProperty, Brushes.Transparent);
        Ui.Sv(bd, Border.PaddingProperty, new Thickness(10, 7, 10, 7));
        var cp = Ui.F(typeof(ContentPresenter));
        Ui.Sv(cp, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Left);
        Ui.Sv(cp, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        bd.AppendChild(cp);
        var tpl = new ControlTemplate(typeof(Button)) { VisualTree = bd };
        tpl.Triggers.Add(Ui.Tr(UIElement.IsMouseOverProperty, true, (Border.BackgroundProperty, Hover, "bd")));
        tpl.Triggers.Add(Ui.Tr(ButtonBase.IsPressedProperty, true, (Border.BackgroundProperty, Pressed, "bd"), (UIElement.OpacityProperty, 0.85, "bd")));
        tpl.Triggers.Add(Ui.Tr(UIElement.IsEnabledProperty, false, (UIElement.OpacityProperty, 0.4, "bd")));
        st.Setters.Add(new Setter(Control.TemplateProperty, tpl));
        return st;
    }
}
