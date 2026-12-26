using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace MoeMediaPlayer;

/// <summary>
/// 按项目根目录 2.png 设计的深色播放控制栏配色与控件工厂：
/// 背景 #232736、圆形播放键（#2C303F 填充 + #3D404E 圆环）、细长灰色进度轨（#595C68）与灰色圆形滑块。
/// 该控制栏固定深色，不随应用深浅色主题改变。
/// </summary>
public static partial class PlaybackBar
{
    public static readonly SolidColorBrush Bg = Freeze(0x23, 0x27, 0x36);
    public static readonly SolidColorBrush BgSoft = Freeze(0x2C, 0x30, 0x40);
    public static readonly SolidColorBrush Edge = Freeze(0x33, 0x38, 0x4B);
    public static readonly SolidColorBrush Divider = Freeze(0x30, 0x35, 0x47);
    public static readonly SolidColorBrush Text = Freeze(0xEC, 0xED, 0xF2);
    public static readonly SolidColorBrush Icon = Freeze(0xD9, 0xDB, 0xE4);
    public static readonly SolidColorBrush IconDim = Freeze(0xC6, 0xCA, 0xD4);
    public static readonly SolidColorBrush Muted = Freeze(0x9B, 0xA0, 0xB3);
    public static readonly SolidColorBrush Faint = Freeze(0x6E, 0x73, 0x86);
    public static readonly SolidColorBrush Rail = Freeze(0x59, 0x5C, 0x68);
    public static readonly SolidColorBrush RailDim = Freeze(0x3B, 0x40, 0x52);
    public static readonly SolidColorBrush RailPlayed = Freeze(0x84, 0x89, 0x9B);
    public static readonly SolidColorBrush KnobRing = Freeze(0x45, 0x49, 0x52);
    public static readonly SolidColorBrush Knob = Freeze(0x62, 0x62, 0x62);
    public static readonly SolidColorBrush KnobHover = Freeze(0x78, 0x7D, 0x8C);
    public static readonly SolidColorBrush KnobLight = Freeze(0xC4, 0xC7, 0xD4);
    public static readonly SolidColorBrush PlayFill = Freeze(0x2C, 0x30, 0x3F);
    public static readonly SolidColorBrush PlayRing = Freeze(0x3D, 0x40, 0x4E);
    public static readonly SolidColorBrush PlayHover = Freeze(0x35, 0x3A, 0x4B);
    public static readonly SolidColorBrush PlayPressed = Freeze(0x26, 0x2A, 0x37);
    public static readonly SolidColorBrush Accent = Freeze(0x7F, 0xD6, 0xF0);
    public static readonly SolidColorBrush Hover = Freeze(0x32, 0x37, 0x48);
    public static readonly SolidColorBrush Pressed = Freeze(0x2A, 0x2E, 0x3D);
    public static readonly SolidColorBrush BadgeBg = Freeze(0x2E, 0x33, 0x45);
    public static readonly SolidColorBrush BadgeText = Freeze(0x8A, 0xDC, 0xF2);

    public const string IconFont = "Segoe Fluent Icons, Segoe MDL2 Assets";

    // Segoe Fluent Icons / Segoe MDL2 Assets 字形（单色矢量图标，避免彩色 Emoji 发虚）
    public const string GlyphShuffle = "\uE8B1";
    public const string GlyphPrev = "\uE892";
    public const string GlyphPlay = "\uE768";
    public const string GlyphPause = "\uE769";
    public const string GlyphNext = "\uE893";
    public const string GlyphRepeat = "\uE8EE";
    public const string GlyphRepeatOne = "\uE8ED";
    public const string GlyphVolume = "\uE767";
    public const string GlyphMute = "\uE74F";
    public const string GlyphMore = "\uE712";

    private static SolidColorBrush Freeze(byte r, byte g, byte b)
    {
        var br = new SolidColorBrush(Color.FromRgb(r, g, b));
        br.Freeze();
        return br;
    }

    public static Button IconButton(string glyph, string tip, Action onClick, double size = 32, double glyphSize = 16)
    {
        var tb = new TextBlock
        {
            Text = glyph, FontFamily = new FontFamily(IconFont), FontSize = glyphSize, Foreground = Icon,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        var b = new Button
        {
            Style = IconStyle, Width = size, Height = size, Content = tb, ToolTip = tip, Tag = tb,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        b.Click += (s, e) => onClick?.Invoke();
        AutomationProperties.SetName(b, tip);
        return b;
    }

    public static Button CustomIconButton(UIElement content, string tip, Action onClick, double size = 32)
    {
        var b = new Button
        {
            Style = IconStyle, Width = size, Height = size, Content = content, ToolTip = tip,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        b.Click += (s, e) => onClick?.Invoke();
        AutomationProperties.SetName(b, tip);
        return b;
    }

    /// <summary>2.png 风格的圆形播放 / 暂停按钮：深色圆面 + 较粗圆环。</summary>
    public static Button CircleButton(string glyph, string tip, Action onClick, double diameter = 52, double glyphSize = 20)
    {
        var tb = new TextBlock
        {
            Text = glyph, FontFamily = new FontFamily(IconFont), FontSize = glyphSize, Foreground = Text,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        var st = new Style(typeof(Button));
        st.Setters.Add(new Setter(UIElement.FocusableProperty, false));
        st.Setters.Add(new Setter(FrameworkElement.CursorProperty, Cursors.Hand));
        var bd = Ui.F(typeof(Border), "bd");
        Ui.Sv(bd, Border.CornerRadiusProperty, new CornerRadius(diameter / 2));
        Ui.Sv(bd, Border.BackgroundProperty, PlayFill);
        Ui.Sv(bd, Border.BorderBrushProperty, PlayRing);
        Ui.Sv(bd, Border.BorderThicknessProperty, new Thickness(Math.Max(4.5, diameter * 0.105)));
        var cp = Ui.F(typeof(ContentPresenter));
        Ui.Sv(cp, FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Center);
        Ui.Sv(cp, FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
        bd.AppendChild(cp);
        var tpl = new ControlTemplate(typeof(Button)) { VisualTree = bd };
        tpl.Triggers.Add(Ui.Tr(UIElement.IsMouseOverProperty, true, (Border.BackgroundProperty, PlayHover, "bd")));
        tpl.Triggers.Add(Ui.Tr(System.Windows.Controls.Primitives.ButtonBase.IsPressedProperty, true,
            (Border.BackgroundProperty, PlayPressed, "bd"), (UIElement.OpacityProperty, 0.88, "bd")));
        tpl.Triggers.Add(Ui.Tr(UIElement.IsEnabledProperty, false, (UIElement.OpacityProperty, 0.45, "bd")));
        st.Setters.Add(new Setter(Control.TemplateProperty, tpl));

        var b = new Button
        {
            Style = st, Width = diameter, Height = diameter, Content = tb, ToolTip = tip, Tag = tb,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        };
        b.Click += (s, e) => onClick?.Invoke();
        AutomationProperties.SetName(b, tip);
        return b;
    }

    public static void SetGlyph(Button b, string glyph)
    {
        if (b?.Tag is TextBlock tb && tb.Text != glyph) tb.Text = glyph;
    }

    public static void SetIconActive(Button b, bool active) => SetIconColor(b, active ? Accent : IconDim);

    public static void SetIconColor(Button b, Brush brush)
    {
        if (b?.Tag is TextBlock tb && !ReferenceEquals(tb.Foreground, brush)) tb.Foreground = brush;
    }

    public static Slider DarkSlider() => new()
    {
        Style = DarkSliderStyle,
        Height = 22,
        VerticalAlignment = VerticalAlignment.Center,
        IsMoveToPointEnabled = true,
    };

    public static CheckBox DarkCheck(string label) => new()
    {
        Content = L.T(label),
        Style = DarkCheckStyle,
        Foreground = Text,
        FontSize = Ui.Fs(12),
        VerticalAlignment = VerticalAlignment.Center,
        Cursor = Cursors.Hand,
    };

    /// <summary>深色「更多」弹出面板中的整行菜单按钮。</summary>
    public static Button MenuRowButton(string text, Action onClick)
    {
        var b = new Button
        {
            Content = L.T(text),
            Style = MenuRowStyle,
            Foreground = Text,
            FontSize = Ui.Fs(12.5),
            HorizontalContentAlignment = HorizontalAlignment.Left,
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };
        b.Click += (s, e) => onClick?.Invoke();
        return b;
    }
}
