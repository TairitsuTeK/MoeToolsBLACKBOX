using System.Text.Json.Nodes;
using System.Windows;

namespace MoeSiteStudio;

/// <summary>
/// 组件预设主题（按钮 / 卡片 / 链接组）：现代化、Win8 Metro、Win7 Aero、WinXP Luna、Windows Classic、Liquid Glass。
/// 站点设置里可统一设置全局默认主题；单个组件可在「外观主题预设」里单独覆盖（跟随站点默认 / 指定其中一种）。
/// 对应的 CSS 定义位于 Rust 核心 site.css 的「组件预设主题」区块，预览与导出共用。
/// </summary>
public partial class EditorView
{
    public static readonly (string value, string label)[] UiThemeChoices =
    {
        ("modern", "✨ 现代化（默认）"),
        ("metro", "▦ Win8 Metro 风格"),
        ("aero", "❖ Win7 Aero 风格"),
        ("luna", "☁ WinXP Luna 风格"),
        ("classic", "▣ Windows Classic 风格"),
        ("liquidglass", "◇ Liquid Glass 玻璃拟态"),
    };

    private const string UiThemeHint =
        "现代化 = 默认圆角渐变；Win8 Metro = 扁平直角磁贴；Win7 Aero = 蓝玻璃高光；WinXP Luna = 经典蓝色圆润按钮；Windows Classic = 复古立体灰框；Liquid Glass = 半透明玻璃拟态。选好后预览与导出立即生效。";

    /// <summary>组件「外观主题预设」下拉框：默认「跟随站点默认」，可单独指定六种预设之一。</summary>
    private UIElement PresetThemeField(JsonObject p)
    {
        var opts = new List<(string, string)> { ("", "跟随站点默认") };
        opts.AddRange(UiThemeChoices);
        return Ui.Field("外观主题预设", Ui.Combo(J.S(p, "uiTheme"), opts.ToArray(), v => PatchProp("uiTheme", v ?? "")), UiThemeHint);
    }

    /// <summary>站点设置里的全局组件预设主题（作用于未单独指定主题的按钮 / 卡片 / 链接组）。</summary>
    private UIElement SiteComponentThemeField()
    {
        return Ui.Field("组件预设主题（按钮 / 卡片 / 链接组）",
            Ui.Combo(J.S(_settings, "componentTheme", "modern"), UiThemeChoices.ToArray(), v => PatchSetting("componentTheme", v)),
            "统一设置所有按钮、卡片、链接组的预设外观；单个组件也可以在「组件属性 → 外观主题预设」里单独覆盖。");
    }
}
