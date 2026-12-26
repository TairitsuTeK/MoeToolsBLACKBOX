using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MoeSiteStudio;

public partial class EditorView
{
    /// <summary>「尚未打开项目」时右侧面板的引导卡片（此时编辑区整体禁用，卡片文字只作说明）。</summary>
    private Border BuildNoProjectHint(string title)
    {
        var card = new Border
        {
            Background = Ui.BrPanelSoft, BorderBrush = Ui.BrBorder, BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(12), Padding = new Thickness(12, 11, 12, 12), Margin = new Thickness(0, 6, 0, 0),
        };
        var sp = new StackPanel();
        sp.Children.Add(Ui.Text(title, 12.5, Ui.BrText, bold: true));
        var desc = Ui.Text(
            "在顶部菜单「文件 → 新建项目」选择一个模板开始搭建，\n或「文件 → 打开项目」打开已有项目。\n打开项目后，这里的设置才会生效。",
            11.5, Ui.BrMuted, wrap: true);
        desc.Margin = new Thickness(0, 6, 0, 0);
        sp.Children.Add(desc);
        card.Child = sp;
        return card;
    }

    /// <summary>右侧面板：顶部切换「组件基础 / 站点设置」；单击组件时优先显示基础设置。</summary>
    private Border BuildRightPanel()
    {
        var dock = new DockPanel();
        _rightTabHost = new StackPanel { Margin = new Thickness(12, 10, 12, 4) };
        DockPanel.SetDock(_rightTabHost, Dock.Top);
        dock.Children.Add(_rightTabHost);

        var host = new Grid();
        _basicHost = new StackPanel { Margin = new Thickness(14, 2, 10, 14) };
        _basicScroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = _basicHost, Padding = new Thickness(0, 0, 4, 0),
        };
        host.Children.Add(_basicScroll);
        _siteHost = new StackPanel { Margin = new Thickness(14, 2, 10, 14) };
        _siteScroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = _siteHost, Padding = new Thickness(0, 0, 4, 0), Visibility = Visibility.Collapsed,
        };
        host.Children.Add(_siteScroll);
        dock.Children.Add(host);

        return new Border
        {
            Background = Ui.BrPanel, BorderBrush = Ui.BrBorder, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(16),
            Child = dock, Effect = Ui.Shadow(),
        };
    }

    private void ApplyRightMode()
    {
        if (_rightTabHost == null) return;
        _rightTabHost.Children.Clear();
        _rightTabHost.Children.Add(Ui.Seg(_rightMode, new[] { ("block", "🧩 组件属性"), ("site", "⚙ 站点设置") }, v =>
        {
            _rightMode = v;
            ApplyRightMode();
        }));
        if (_basicScroll != null) _basicScroll.Visibility = _rightMode == "block" ? Visibility.Visible : Visibility.Collapsed;
        if (_siteScroll != null) _siteScroll.Visibility = _rightMode == "site" ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RefreshBasicPanelSafe()
    {
        if (_basicHost == null || _rightMode != "block") return;
        if (_basicHost.IsKeyboardFocusWithin) return;
        RefreshBasicPanel();
    }

    private void RefreshBasicPanel()
    {
        if (_basicHost == null) return;
        _basicHost.Children.Clear();
        if (_noProject)
        {
            _basicHost.Children.Add(BuildNoProjectHint("📂 尚未打开项目"));
            return;
        }
        var block = BlockById(_blockId);
        if (block == null)
        {
            var card = new Border
            {
                Background = Ui.BrPanelSoft, BorderBrush = Ui.BrBorder, BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12), Padding = new Thickness(12, 11, 12, 12), Margin = new Thickness(0, 6, 0, 0),
            };
            var sp = new StackPanel();
            sp.Children.Add(Ui.Text(_libraryTab == "effects" ? "✨ 当前在效果库" : "🧩 还没有选中组件", 12.5, Ui.BrText, bold: true));
            var desc = Ui.Text(_libraryTab == "effects"
                ? "点击左侧特效即可添加到页面并立即生效（默认配置）。\n「打字机文字 / 流光渐变文字」请拖到标题 / 段落 / 引用 / 按钮等文字组件上应用。\n要修改页面特效：在预览里双击虚线框内，或双击左侧「页面效果」中的条目。"
                : "① 从左侧「组件库」点击或拖入组件\n② 单击页面里的组件，在这里快速修改\n③ 双击组件可在中间打开完整详细设置", 11.5, Ui.BrMuted, wrap: true);
            desc.Margin = new Thickness(0, 6, 0, 0);
            sp.Children.Add(desc);
            card.Child = sp;
            _basicHost.Children.Add(card);
            return;
        }
        var type = J.S(block, "type");
        var meta = MetaOf(type);
        var p = PropsOf(block);
        var head = new DockPanel { Margin = new Thickness(0, 4, 0, 8) };
        var advanced = Ui.Btn("详细设置 ↗", true, () => OpenDetailTabFor(_blockId), small: true);
        advanced.Margin = new Thickness(6, 0, 0, 0);
        DockPanel.SetDock(advanced, Dock.Right);
        head.Children.Add(advanced);
        var title = Ui.Text($"🧩 {L.T(meta.Label)}", 14, Ui.BrText, bold: true);
        title.TextTrimming = TextTrimming.CharacterEllipsis;
        head.Children.Add(title);
        _basicHost.Children.Add(head);

        AddBasicFields(type, p);
        var textFx = J.S(p, "textEffect");
        if (IsTextEffect(textFx))
        {
            var row = new DockPanel { Margin = new Thickness(0, 6, 0, 8) };
            var remove = Ui.Btn("移除文字特效", false, () => ApplyTextEffect(_blockId, textFx), small: true);
            remove.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(remove, Dock.Right);
            row.Children.Add(remove);
            var info = Ui.Text("✨ 已应用文字特效：" + TextEffectLabel(textFx), 11.5, Ui.BrPrimaryStrong, bold: true);
            info.VerticalAlignment = VerticalAlignment.Center;
            info.TextTrimming = TextTrimming.CharacterEllipsis;
            row.Children.Add(info);
            _basicHost.Children.Add(row);
        }
    }
}
