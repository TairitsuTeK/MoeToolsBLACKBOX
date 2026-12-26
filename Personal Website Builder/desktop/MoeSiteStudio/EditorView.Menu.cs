using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace MoeSiteStudio;

/// <summary>
/// 编辑器顶部经典菜单栏（文件 / 编辑 / 视图 / 关于）与对应操作。
/// 每次打开菜单时按当前状态即时生成：未打开项目时相关菜单项为灰色不可用；「文件 → 新建项目」会再次弹出模板选择窗口。
/// </summary>
public partial class EditorView
{
    private bool HasSelectedComponent => !_noProject && _libraryTab != "effects" && ComponentBlockForAction(_blockId) != null;

    /// <summary>供主窗口快捷键调用：保存当前项目（未打开项目时不执行）。</summary>
    public void SaveProject()
    {
        if (!_noProject) SaveNow();
    }

    /// <summary>供主窗口快捷键 / 菜单调用：打开导出窗口（未打开项目时不执行）。</summary>
    public void ShowExportDialog()
    {
        if (!_noProject) new ExportDialog(this, _win, _dir).ShowDialog();
    }

    private UIElement BuildMenuBar()
    {
        var bar = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        bar.Children.Add(MenuHeader("文件", BuildFileMenu));
        bar.Children.Add(MenuHeader("编辑", BuildEditMenu));
        bar.Children.Add(MenuHeader("视图", BuildViewMenu));
        bar.Children.Add(MenuHeader("关于", BuildAboutMenu));
        return bar;
    }

    private Border MenuHeader(string label, Func<List<object>> provider)
    {
        var tb = new TextBlock
        {
            Text = L.T(label), FontSize = 12.5 * Ui.FontScale, FontWeight = FontWeights.SemiBold, Foreground = Ui.BrText,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var border = new Border
        {
            Child = tb, Padding = new Thickness(10, 5, 10, 5), CornerRadius = new CornerRadius(8), Background = Brushes.Transparent,
            Cursor = Cursors.Hand, Margin = new Thickness(0, 0, 2, 0),
        };
        border.MouseEnter += (s, e) => { border.Background = Ui.BrHover; tb.Foreground = Ui.BrPrimaryStrong; };
        border.MouseLeave += (s, e) => { border.Background = Brushes.Transparent; tb.Foreground = Ui.BrText; };
        border.MouseLeftButtonDown += (s, e) =>
        {
            e.Handled = true;
            var menu = new ContextMenu
            {
                PlacementTarget = border, Placement = PlacementMode.Relative,
                HorizontalOffset = 0, VerticalOffset = border.ActualHeight + 4,
            };
            foreach (var item in provider()) menu.Items.Add(item);
            border.ContextMenu = menu;
            menu.IsOpen = true;
        };
        return border;
    }

    private static MenuItem MenuAction(string label, string shortcut, Action act, bool enabled = true)
    {
        var grid = new Grid { MinWidth = 216 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center });
        if (!string.IsNullOrEmpty(shortcut))
        {
            var sc = new TextBlock
            {
                Text = shortcut, Foreground = Ui.BrFaint, FontSize = 11 * Ui.FontScale,
                Margin = new Thickness(26, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(sc, 1);
            grid.Children.Add(sc);
        }
        var mi = new MenuItem { Header = grid, IsEnabled = enabled };
        mi.Click += (s, e) => act?.Invoke();
        return mi;
    }

    private static Separator MenuDivider() => new();

    private List<object> BuildFileMenu() => new()
    {
        MenuAction("新建项目…", "Ctrl+N", () => _win.NewProjectFlow()),
        MenuAction("打开项目…", "Ctrl+O", () => _win.OpenProjectFlow()),
        MenuDivider(),
        MenuAction("保存", "Ctrl+S", SaveProject, !_noProject),
        MenuAction("导出网站…", "Ctrl+E", ShowExportDialog, !_noProject),
        MenuDivider(),
        MenuAction("关闭当前项目", "", CloseProject, !_noProject),
        MenuAction("退出", "", () => _win.Close()),
    };

    private List<object> BuildEditMenu()
    {
        var hasSel = HasSelectedComponent;
        return new List<object>
        {
            MenuAction("新建页面…", "", AddPage, !_noProject),
            MenuAction("重命名当前页面…", "", () => { var pg = Page(); if (pg != null) RenamePage(pg); }, !_noProject),
            MenuDivider(),
            MenuAction("复制选中组件", "", () => { if (hasSel) DuplicateBlock(_blockId); }, hasSel),
            MenuAction("删除选中组件", "Delete", () => { if (hasSel) DeleteBlock(_blockId); }, hasSel),
            MenuDivider(),
            MenuAction("当前组件详细设置…", "", () => { if (hasSel) OpenDetailTabFor(_blockId); }, hasSel),
            MenuAction("页面代码…", "", OpenPageCodeTab, !_noProject),
        };
    }

    private List<object> BuildViewMenu() => new()
    {
        MenuAction("组件库", "", () => SwitchLibraryTab("components"), !_noProject),
        MenuAction("效果库", "", () => SwitchLibraryTab("effects"), !_noProject),
        MenuDivider(),
        MenuAction("预览页", "", () => SwitchWorkspace(""), !_noProject),
        MenuAction("页面代码", "", OpenPageCodeTab, !_noProject),
        MenuDivider(),
        MenuAction("组件属性面板", "", () => { _rightMode = "block"; ApplyRightMode(); RefreshBasicPanelSafe(); }, !_noProject),
        MenuAction("站点设置面板", "", () => { _rightMode = "site"; ApplyRightMode(); RefreshSitePanel(); }, !_noProject),
    };

    private List<object> BuildAboutMenu() => new()
    {
        MenuAction("关于萌站工坊…", "", () => AboutDialog.Show(_win)),
        MenuAction("使用说明与快捷键…", "", () => Dlg.Info(_win,
            "① 启动时会弹出简化的模板选择窗口：选一个模板、填好项目名称即可开始编辑。\n" +
            "② 关闭模板选择窗口后，编辑区的添加内容等按钮为灰色不可用；在「文件 → 新建项目」可再次打开模板选择窗口，「文件 → 打开项目」可打开已有项目。\n" +
            "③ 在「组件属性 / 详细设置」里可以给按钮、卡片、链接组切换预设主题（Metro / Aero / Luna / Classic / Liquid Glass），也可以在「站点设置 → 组件预设主题」里统一设置。\n" +
            "④ 快捷键：Ctrl+N 新建项目、Ctrl+O 打开项目、Ctrl+S 保存、Ctrl+E 导出网站。",
            "使用说明")),
    };
}
