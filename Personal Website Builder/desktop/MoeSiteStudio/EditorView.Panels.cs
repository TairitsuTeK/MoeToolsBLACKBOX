using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace MoeSiteStudio;

public partial class EditorView
{
    private Border BuildTopBar()
    {
        var grid = new Grid { Margin = new Thickness(14, 9, 14, 9) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Border Sep() => new()
        {
            Width = 1, Height = 20, Background = Ui.BrBorder, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center,
        };

        // 左侧：经典菜单栏（文件 / 编辑 / 视图 / 关于）+ 项目标识
        var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(BuildMenuBar());
        left.Children.Add(Sep());
        var dot = new Border
        {
            Width = 28, Height = 28, CornerRadius = new CornerRadius(9), Background = Ui.BrGrad, Margin = new Thickness(0, 0, 7, 0),
            Child = new TextBlock { Text = "✦", Foreground = Brushes.White, FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        left.Children.Add(dot);
        _nameBox = Ui.Input(_noProject ? "" : J.S(_project, "name"), t =>
        {
            if (_suppressName || _noProject) return;
            _project["name"] = t;
            MarkDirty();
        });
        _nameBox.Width = 178;
        _nameBox.FontWeight = FontWeights.SemiBold;
        _nameBox.ToolTip = "项目名称";
        if (_noProject)
        {
            _nameBox.Text = "尚未打开项目";
            _nameBox.IsEnabled = false;
            _nameBox.ToolTip = "尚未打开项目";
        }
        left.Children.Add(_nameBox);
        grid.Children.Add(left);

        // 中间：页面标签（可横向滚动）
        var mid = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0) };
        _pageTabsPanel = new StackPanel { Orientation = Orientation.Horizontal };
        mid.Children.Add(_pageTabsPanel);
        _addPageBtn = Ui.Btn("＋ 页面", false, AddPage, small: true);
        _addPageBtn.Margin = new Thickness(4, 0, 0, 0);
        _addPageBtn.ToolTip = "新建一个页面（会自动出现在顶部导航里）";
        if (_noProject) _addPageBtn.IsEnabled = false;
        mid.Children.Add(_addPageBtn);
        var midScroll = new ScrollViewer
        {
            Content = mid, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto, VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalAlignment = VerticalAlignment.Center, Focusable = false, ClipToBounds = true,
        };
        Grid.SetColumn(midScroll, 1);
        grid.Children.Add(midScroll);

        // 右侧：状态 + 操作按钮（统一尺寸，分组更清晰）
        var right = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        _saveState = Ui.Text("", 11.5, Ui.BrOk, bold: true);
        _saveState.VerticalAlignment = VerticalAlignment.Center;
        _saveState.Margin = new Thickness(0, 0, 8, 0);
        right.Children.Add(_saveState);
        _issuesBtn = Ui.Btn("", false, ShowIssues, small: true);
        _issuesBtn.Margin = new Thickness(0, 0, 2, 0);
        _issuesText = Ui.Text("✓ 检查通过", 11.5, Ui.BrOk, bold: true);
        _issuesBtn.Content = _issuesText;
        _issuesBtn.ToolTip = L.T("查看校验结果");
        if (_noProject) _issuesBtn.IsEnabled = false;
        right.Children.Add(_issuesBtn);
        right.Children.Add(Sep());
        var settingsBtn = Ui.Btn("⚙ 设置", false, () => SettingsDialog.Show(_win), small: true);
        settingsBtn.Margin = new Thickness(0, 0, 6, 0);
        settingsBtn.ToolTip = L.T("编辑器设置：深浅色模式、界面字号、代码编辑器字号");
        right.Children.Add(settingsBtn);
        _saveBtn = Ui.Btn("💾 保存", false, () => SaveNow(), small: true);
        _saveBtn.Margin = new Thickness(0, 0, 6, 0);
        if (_noProject) _saveBtn.IsEnabled = false;
        right.Children.Add(_saveBtn);
        var codeBtn = Ui.Btn("📝 页面代码", false, () => OpenPageCodeTab(), small: true);
        codeBtn.Margin = new Thickness(0, 0, 6, 0);
        codeBtn.ToolTip = L.T("查看并编辑当前页面完整的 HTML / CSS / JS 代码（可保存为本页覆盖，或恢复默认生成）");
        if (_noProject) codeBtn.IsEnabled = false;
        right.Children.Add(codeBtn);
        var exportBtn = Ui.Btn("📦 导出网站", true, () => new ExportDialog(this, _win, _dir).ShowDialog(), small: true);
        if (_noProject) exportBtn.IsEnabled = false;
        right.Children.Add(exportBtn);
        Grid.SetColumn(right, 2);
        grid.Children.Add(right);

        // 顶栏使用与页面一致的背景且不要底部分隔线，和窗口标题栏 / 内容区融合
        return new Border { Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(0), Child = grid };
    }

    private void RefreshPageTabs()
    {
        if (_pageTabsPanel == null) return;
        _pageTabsPanel.Children.Clear();
        var pages = Pages;
        if (pages == null) return;
        foreach (var pn in pages)
        {
            if (pn is not JsonObject p) continue;
            var pid = J.S(p, "id");
            var title = J.S(p, "title", "未命名页面");
            var active = pid == _pageId;
            var tabBtn = Ui.Btn((J.B(p, "isHome", false) ? "🏠 " : "📄 ") + title, active, () => SwitchPage(pid), small: true);
            tabBtn.Margin = new Thickness(0, 0, 4, 0);
            tabBtn.ToolTip = L.T("左键切换页面 · 右键重命名 / 删除");
            tabBtn.ContextMenu = BuildPageContextMenu(p);
            if (_noProject)
            {
                tabBtn.IsEnabled = false;
                tabBtn.ContextMenu = null;
            }
            if (active)
            {
                tabBtn.Background = Ui.BrGrad;
                tabBtn.Foreground = Brushes.White;
                tabBtn.BorderBrush = Brushes.Transparent;
            }
            _pageTabsPanel.Children.Add(tabBtn);
            if (active && !J.B(p, "isHome", false))
            {
                var del = Ui.Btn("✕", false, () => DeletePage(p), small: true);
                del.Margin = new Thickness(0, 0, 6, 0);
                del.ToolTip = "删除当前页面";
                _pageTabsPanel.Children.Add(del);
            }
        }
    }

    /// <summary>页面标签的右键菜单：重命名（以及非首页的删除）。</summary>
    private ContextMenu BuildPageContextMenu(JsonObject page)
    {
        var menu = new ContextMenu();
        var codeItem = new MenuItem { Header = L.T("📝 查看 / 编辑页面代码") };
        var pageId = J.S(page, "id");
        codeItem.Click += (s, e) =>
        {
            if (pageId != _pageId) SwitchPage(pageId);
            OpenPageCodeTab();
        };
        menu.Items.Add(codeItem);
        var rename = new MenuItem { Header = L.T("✎ 重命名页面") };
        rename.Click += (s, e) => RenamePage(page);
        menu.Items.Add(rename);
        if (!J.B(page, "isHome", false))
        {
            var del = new MenuItem { Header = L.T("🗑 删除页面") };
            del.Click += (s, e) => DeletePage(page);
            menu.Items.Add(del);
        }
        return menu;
    }

    private static string Slugify(string title)
    {
        var sb = new System.Text.StringBuilder();
        foreach (var ch in (title ?? "").ToLowerInvariant())
        {
            if ((ch >= 'a' && ch <= 'z') || (ch >= '0' && ch <= '9')) sb.Append(ch);
            else if ((ch == ' ' || ch == '-' || ch == '_') && sb.Length > 0 && sb[sb.Length - 1] != '-') sb.Append('-');
        }
        var s = sb.ToString().Trim('-');
        if (s.Length == 0) s = "p" + Guid.NewGuid().ToString("N").Substring(0, 5);
        if (s == "index") s = "home-" + Guid.NewGuid().ToString("N").Substring(0, 4);
        if (s.Length > 32) s = s.Substring(0, 32).Trim('-');
        return s;
    }

    private string UniqueSlug(string slug)
    {
        var used = new HashSet<string>();
        var pages = Pages;
        if (pages != null)
            foreach (var pn in pages)
                if (pn is JsonObject p) used.Add(J.S(p, "slug"));
        var baseSlug = slug;
        var i = 2;
        while (used.Contains(slug)) slug = baseSlug + "-" + i++;
        return slug;
    }

    private void AddPage()
    {
        if (_noProject) return;
        var title = Dlg.Prompt(_win, "新建页面", "页面标题（例如：关于我 / 我的作品）", "新页面");
        if (string.IsNullOrEmpty(title)) return;
        var pages = Pages;
        if (pages == null) return;
        var newId = "pg_" + Guid.NewGuid().ToString("N").Substring(0, 8);
        var page = new JsonObject
        {
            ["id"] = newId, ["title"] = title, ["slug"] = UniqueSlug(Slugify(title)),
            ["isHome"] = false, ["blocks"] = new JsonArray(),
        };
        pages.Add(page);
        MarkDirty();
        RefreshPageTabs();
        SwitchPage(newId);
        _win.Toast($"已新建页面「{title}」");
    }

    private void RenamePage(JsonObject page)
    {
        var title = Dlg.Prompt(_win, "重命名页面", "新的页面标题", J.S(page, "title"));
        if (string.IsNullOrEmpty(title)) return;
        page["title"] = title;
        MarkDirty();
        RefreshPageTabs();
        _previewTimer.Stop();
        _previewTimer.Start();
    }

    private void DeletePage(JsonObject page)
    {
        var pages = Pages;
        if (pages == null || pages.Count <= 1) return;
        if (!Dlg.Confirm(_win, "删除页面", $"确定删除页面「{J.S(page, "title")}」吗？页面里的内容会一起删除。")) return;
        pages.Remove(page);
        MarkDirty();
        RefreshPageTabs();
        var first = pages.Count > 0 ? pages[0] as JsonObject : null;
        SwitchPage(J.S(first, "id"));
        _win.Toast("页面已删除");
    }

    /// <summary>关闭当前项目：确认保存后回到「尚未打开项目」的灰色编辑页；可通过「文件 → 新建 / 打开项目」重新开始。</summary>
    public void CloseProject()
    {
        if (_noProject) return;
        var r = _dirty
            ? Dlg.AskUnsaved(_win, "还有未保存的修改", "关闭当前项目前要先保存吗？", "保存并关闭", "不保存关闭", "继续编辑")
            : UnsavedChoice.Discard;
        if (r == UnsavedChoice.Cancel) return;
        if (r == UnsavedChoice.Save && !SaveNow()) return;
        _closed = true;
        _previewStarted = false;
        _previewTimer?.Stop();
        _silentTimer?.Stop();
        try { Core.Call("preview.stop", null); } catch { }
        _win.ShowEmptyEditor();
    }

    private Grid BuildBody()
    {
        var body = new Grid { Margin = new Thickness(12) };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(296) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(318) });
        _bodyRoot = body;
        // 尚未打开项目时：整个编辑区（组件库、结构列表、右侧设置）禁用，按钮呈灰色不可点击
        if (_noProject) body.IsEnabled = false;

        var left = new Grid();
        left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        left.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var lib = Ui.Panel(BuildLibrary(), 10, 16);
        lib.Margin = new Thickness(0, 0, 0, 10);
        left.Children.Add(lib);
        var list = Ui.Panel(BuildBlockList(), 10, 16);
        Grid.SetRow(list, 1);
        left.Children.Add(list);
        body.Children.Add(left);

        var center = BuildWorkspace();
        center.Margin = new Thickness(12, 0, 12, 0);
        Grid.SetColumn(center, 1);
        body.Children.Add(center);

        var right = BuildRightPanel();
        Grid.SetColumn(right, 2);
        body.Children.Add(right);
        return body;
    }

    private UIElement BuildLibrary()
    {
        var sp = new StackPanel();
        // 顶部标签页：组件库 / 效果库（点击切换）
        _libraryTabBar = new Grid { Margin = new Thickness(0, 0, 0, 7) };
        _libraryTabBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _libraryTabBar.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        sp.Children.Add(_libraryTabBar);
        _libraryHint = Ui.Text("", 10.5, Ui.BrMuted);
        _libraryHint.Margin = new Thickness(4, 0, 0, 6);
        _libraryHint.TextTrimming = TextTrimming.CharacterEllipsis;
        sp.Children.Add(_libraryHint);
        _libraryTilesHost = new StackPanel();
        var libScroll = new ScrollViewer
        {
            MaxHeight = 305, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = _libraryTilesHost, Padding = new Thickness(0, 0, 4, 0), Focusable = false,
        };
        sp.Children.Add(libScroll);
        RefreshLibrary();
        return sp;
    }

    private void RefreshLibrary()
    {
        if (_libraryTabBar == null || _libraryTilesHost == null) return;
        _libraryTabBar.Children.Clear();
        var compTab = Ui.Btn("🧩 组件库", _libraryTab != "effects", () => SwitchLibraryTab("components"), small: true);
        compTab.Margin = new Thickness(0, 0, 3, 0);
        compTab.HorizontalAlignment = HorizontalAlignment.Stretch;
        Grid.SetColumn(compTab, 0);
        _libraryTabBar.Children.Add(compTab);
        var fxTab = Ui.Btn("✨ 效果库", _libraryTab == "effects", () => SwitchLibraryTab("effects"), small: true);
        fxTab.Margin = new Thickness(3, 0, 0, 0);
        fxTab.HorizontalAlignment = HorizontalAlignment.Stretch;
        Grid.SetColumn(fxTab, 1);
        _libraryTabBar.Children.Add(fxTab);

        var wrap = new WrapPanel();
        if (_libraryTab == "effects")
        {
            _libraryHint.Text = L.T("点击特效生效 · 文字特效需拖到文字组件上 · 双击可修改");
            wrap.Children.Add(BuildCreateEffectTile());
            foreach (var eff in Effects)
                wrap.Children.Add(BuildLibraryTile("effect:" + eff.Id, eff.Label, eff.Hint, eff.Glyph, eff.Tone, eff.ToneBg, true));
            foreach (var preset in FxPresetStore.All)
                wrap.Children.Add(BuildCustomPresetTile(preset));
        }
        else
        {
            _libraryHint.Text = L.T("点击添加到页面 · 也可拖到结构列表或预览页");
            foreach (var meta in Metas)
                wrap.Children.Add(BuildLibraryTile(meta.Type, meta.Label, meta.Hint, meta.Glyph, meta.Tone, meta.ToneBg, false));
        }
        _libraryTilesHost.Children.Clear();
        _libraryTilesHost.Children.Add(wrap);
    }

    private void SwitchLibraryTab(string tab)
    {
        if (_libraryTab == tab) return;
        _libraryTab = tab;
        // 切换组件库 / 效果库时：组件库选中的组件在效果库下必须取消选中
        var current = BlockById(_blockId);
        if (current != null && !IsBlockAllowedInCurrentLibrary(current))
            SelectBlock(null, false);
        RefreshLibrary();
        RefreshBlockList();
        ApplyLibraryModeToPreview();
        UpdatePreviewTip();
        if (_rightMode == "block") RefreshBasicPanel();
    }

    /// <summary>当前模式是否允许操作这个区块：页面特效永远不走组件选中逻辑；效果库模式下所有组件也不可操作。</summary>
    private bool IsBlockAllowedInCurrentLibrary(JsonObject block)
    {
        if (block == null) return false;
        if (J.S(block, "type") == "effect") return false;
        return _libraryTab != "effects";
    }

    private bool IsBlockAllowedInCurrentLibrary(string blockId)
    {
        var block = BlockById(blockId);
        return block != null && IsBlockAllowedInCurrentLibrary(block);
    }

    /// <summary>只有组件才参与组件的选中 / 编辑 / 拖动 / 缩放 / 删除；效果库模式下所有组件操作都禁用。</summary>
    private JsonObject ComponentBlockForAction(string id)
    {
        if (_libraryTab == "effects") return null;
        var block = BlockById(id);
        if (block == null) return null;
        if (J.S(block, "type") == "effect") return null;
        return block;
    }

    /// <summary>把当前库模式同步给预览页面的编辑桥：效果库下组件完全不可操作，页面特效只通过双击修改。</summary>
    private void ApplyLibraryModeToPreview()
    {
        if (!_webviewReady || _webview?.CoreWebView2 == null) return;
        var mode = _libraryTab == "effects" ? "effects" : "components";
        try { _ = _webview.CoreWebView2.ExecuteScriptAsync($"window.__wbSetMode && window.__wbSetMode('{mode}')"); } catch { }
    }

    private void UpdateBlockListHeader()
    {
        if (_blockListTitle != null)
            _blockListTitle.Text = _libraryTab == "effects" ? "✨ 页面效果" : "📚 页面结构";
        if (_blockListHint != null)
            _blockListHint.Text = _libraryTab == "effects" ? "双击修改 · ↑↓ 排序 · ✕ 删除" : "拖拽排序 · 双击详细设置";
    }

    private Button BuildLibraryTile(string payload, string label, string hint, string glyph, string tone, string toneBg, bool isEffect)
    {
        var isTextFx = isEffect && IsTextEffectPayload(payload);
        var row = new Grid { VerticalAlignment = VerticalAlignment.Center };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.Children.Add(new Border
        {
            Width = 26, Height = 26, CornerRadius = new CornerRadius(8), Background = Ui.HexBrush(toneBg, Ui.BrSoftBg),
            Child = new TextBlock
            {
                Text = glyph, FontSize = glyph.Length > 2 ? 9.5 : 12.5, FontWeight = FontWeights.Bold,
                Foreground = Ui.HexBrush(tone, Ui.BrPrimaryStrong), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            },
        });
        var lab = Ui.Text(label, 12, Ui.BrText, bold: true);
        lab.Margin = new Thickness(6, 0, 0, 0);
        lab.TextTrimming = TextTrimming.CharacterEllipsis;
        Grid.SetColumn(lab, 1);
        row.Children.Add(lab);
        var type = payload;
        var tile = Ui.TileButton(row, () =>
        {
            if (_suppressTileClick) return;
            if (isTextFx)
            {
                _win.Toast($"「{L.T(label)}」是文字特效：请把它拖到页面里的标题 / 段落 / 引用 / 按钮组件上使用，不能单独添加");
                return;
            }
            AddBlock(type, InsertIndexAfterSelection());
        });
        tile.Width = 122;
        tile.Margin = new Thickness(2, 0, 2, 5);
        System.Windows.Automation.AutomationProperties.SetName(tile, L.T(label));
        tile.ToolTip = isTextFx
            ? (L.IsEn
                ? $"Text effect · {L.T(label)}: {L.T(hint)}\nDrag onto a text component (heading / paragraph / quote / button) in the preview to apply. It cannot be added standalone."
                : $"文字特效 · {label}：{hint}\n拖动到预览页面里的标题 / 段落 / 引用 / 按钮等文字组件上应用；不能单独添加到页面（再次拖入同一组件可移除）")
            : (L.IsEn
                ? (isEffect
                    ? $"Effect · {L.T(label)}: {L.T(hint)}\nClick to add after the selected block, or drag onto the structure list / page"
                    : $"{L.T(label)}: {L.T(hint)}\nClick to add after the selected block, or drag onto the structure list / page")
                : (isEffect
                    ? $"特效 · {label}：{hint}\n单击添加到选中区块之后，或按住拖到结构列表 / 页面上"
                    : $"{label}：{hint}\n单击添加到选中区块之后，或按住拖到结构列表 / 页面上"));
        // 记录按下位置与拖拽载荷；真正的拖拽由 EditorView 根部的 PreviewMouseMove 启动，
        // 普通单击由按钮的 Click 事件触发添加（这样即使鼠标快速移出方块也不会丢失事件）。
        tile.PreviewMouseLeftButtonDown += (s, e) =>
        {
            _dragStartPoint = e.GetPosition(this);
            _dragPayload = type;
            _dragTile = tile;
        };
        return tile;
    }

    private UIElement BuildBlockList()
    {
        var dock = new DockPanel();
        var head = new DockPanel { Margin = new Thickness(2, 0, 0, 6) };
        _blockListTitle = Ui.Text("📚 页面结构", 14.5, Ui.BrText, bold: true);
        DockPanel.SetDock(_blockListTitle, Dock.Left);
        head.Children.Add(_blockListTitle);
        _blockListHint = Ui.Text("拖拽排序 · 双击详细设置", 10.5, Ui.BrMuted);
        _blockListHint.Margin = new Thickness(8, 0, 0, 0);
        _blockListHint.TextTrimming = TextTrimming.CharacterEllipsis;
        head.Children.Add(_blockListHint);
        DockPanel.SetDock(head, Dock.Top);
        dock.Children.Add(head);
        UpdateBlockListHeader();

        _blockListPanel = new StackPanel { Background = Brushes.Transparent, MinHeight = 80 };
        _dropLine = new Border { Height = 3, CornerRadius = new CornerRadius(1.5), Background = Ui.BrPrimary, Margin = new Thickness(0, 2, 0, 2), Visibility = Visibility.Collapsed, IsHitTestVisible = false };
        _blockListScroll = new ScrollViewer
        {
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Content = _blockListPanel, AllowDrop = true, Background = Brushes.Transparent, Padding = new Thickness(0, 0, 4, 0),
        };
        _blockListPanel.AllowDrop = true;
        _blockListScroll.DragOver += OnBlockListDragOver;
        _blockListScroll.DragLeave += (s, e) => HideDropLine();
        _blockListScroll.Drop += OnBlockListDrop;
        _blockListPanel.DragOver += OnBlockListDragOver;
        _blockListPanel.DragLeave += (s, e) => HideDropLine();
        _blockListPanel.Drop += OnBlockListDrop;
        dock.Children.Add(_blockListScroll);
        return dock;
    }

    private void OnBlockListDragOver(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent("pwb/type") && !e.Data.GetDataPresent("pwb/index")) return;
        if (e.Data.GetDataPresent("pwb/type") && e.Data.GetData("pwb/type") is string tfx && IsTextEffectPayload(tfx))
        {
            e.Effects = DragDropEffects.None;
            e.Handled = true;
            HideDropLine();
            return;
        }
        e.Effects = e.Data.GetDataPresent("pwb/index") ? DragDropEffects.Move : DragDropEffects.Copy;
        e.Handled = true;
        ShowDropLine(DropRowIndexFor(e.GetPosition(_blockListPanel).Y));
    }

    private void OnBlockListDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent("pwb/type") && e.Data.GetData("pwb/type") is string tfx && IsTextEffectPayload(tfx))
        {
            e.Handled = true;
            HideDropLine();
            var fxId = tfx.StartsWith("effect:", StringComparison.Ordinal) ? tfx.Substring(7) : tfx;
            _win.Toast($"请把「{TextEffectLabel(fxId)}」拖到预览页面里的标题 / 段落 / 引用 / 按钮等文字组件上使用");
            return;
        }
        var idx = DropBlockIndexFor(e.GetPosition(_blockListPanel).Y);
        HideDropLine();
        e.Handled = true;
        if (e.Data.GetDataPresent("pwb/type"))
        {
            if (e.Data.GetData("pwb/type") is string type)
            {
                Diag.Log("drop blocklist: " + type + " idx=" + idx);
                AddBlock(type, idx);
            }
        }
        else if (e.Data.GetDataPresent("pwb/index"))
        {
            var raw = e.Data.GetData("pwb/index");
            if (raw is int from) MoveBlock(from, idx);
            else if (raw is string s && int.TryParse(s, out var parsed)) MoveBlock(parsed, idx);
        }
    }

    /// <summary>可见列表行之间的插入位置（用于绘制蓝色插入线）。</summary>
    private int DropRowIndexFor(double y)
    {
        for (int i = 0; i < _rowElements.Count; i++)
        {
            try
            {
                var row = _rowElements[i];
                var mid = row.TranslatePoint(new Point(0, row.ActualHeight / 2), _blockListPanel).Y;
                if (y < mid) return i;
            }
            catch { }
        }
        return _rowElements.Count;
    }

    /// <summary>可见列表插入位置换算成页面 blocks 的真实下标（列表始终只显示当前库对应的区块：组件库 = 组件，效果库 = 特效）。</summary>
    private int DropBlockIndexFor(double y)
    {
        int ri = DropRowIndexFor(y);
        var blocks = Blocks();
        if (blocks == null) return 0;
        if (_rowBlockIndices.Count == 0) return blocks.Count;
        if (ri >= _rowBlockIndices.Count) return Math.Min(blocks.Count, _rowBlockIndices[_rowBlockIndices.Count - 1] + 1);
        return _rowBlockIndices[Math.Clamp(ri, 0, _rowBlockIndices.Count - 1)];
    }

    private void ShowDropLine(int idx)
    {
        if (_dropLine == null) return;
        if (_dropLine.Parent == _blockListPanel) _blockListPanel.Children.Remove(_dropLine);
        _dropLine.Visibility = Visibility.Visible;
        var pos = Math.Clamp(idx, 0, _blockListPanel.Children.Count);
        _blockListPanel.Children.Insert(pos, _dropLine);
    }

    private void HideDropLine()
    {
        if (_dropLine == null) return;
        if (_dropLine.Parent == _blockListPanel) _blockListPanel.Children.Remove(_dropLine);
        _dropLine.Visibility = Visibility.Collapsed;
    }

    private void RefreshBlockList()
    {
        if (_blockListPanel == null) return;
        _blockListPanel.Children.Clear();
        _rowElements.Clear();
        _rowBlockIndices.Clear();
        _rowSummaries.Clear();
        _effectsOnlyList = _libraryTab == "effects";
        UpdateBlockListHeader();
        var blocks = Blocks();
        if (blocks == null || blocks.Count == 0)
        {
            if (_blockListTitle != null) _blockListTitle.Text = (_effectsOnlyList ? "✨ 页面效果" : "📚 页面结构") + " · 0";
            var empty = BuildEmptyBlockListHint();
            empty.TextAlignment = TextAlignment.Center;
            empty.Margin = new Thickness(8, 20, 8, 20);
            _blockListPanel.Children.Add(empty);
            return;
        }
        var visible = new List<(JsonObject Block, int Index)>();
        for (int i = 0; i < blocks.Count; i++)
        {
            if (blocks[i] is not JsonObject block) continue;
            var isEffectBlock = J.S(block, "type") == "effect";
            // 效果库只列出特效区块；组件库只列出组件（特效不出现在组件结构列表里）
            if (_effectsOnlyList ? !isEffectBlock : isEffectBlock) continue;
            visible.Add((block, i));
        }
        if (_blockListTitle != null) _blockListTitle.Text = (_effectsOnlyList ? "✨ 页面效果" : "📚 页面结构") + " · " + visible.Count;
        if (visible.Count == 0)
        {
            var empty = BuildEmptyBlockListHint();
            empty.TextAlignment = TextAlignment.Center;
            empty.Margin = new Thickness(8, 20, 8, 20);
            _blockListPanel.Children.Add(empty);
            return;
        }
        for (int i = 0; i < visible.Count; i++)
        {
            var row = _effectsOnlyList
                ? BuildEffectRow(visible[i].Block, i, visible.Count, visible[i].Index)
                : BuildBlockRow(visible[i].Block, i, visible.Count, visible[i].Index);
            _rowElements.Add(row);
            _rowBlockIndices.Add(visible[i].Index);
            _blockListPanel.Children.Add(row);
        }
        if (!_effectsOnlyList) PaintBlockListSelection();
    }

    private TextBlock BuildEmptyBlockListHint()
    {
        var text = _noProject
            ? "尚未打开项目\n在顶部菜单「文件 → 新建项目」选择模板，或「文件 → 打开项目」"
            : (_effectsOnlyList
                ? "还没有页面效果\n点击上方效果库里的特效即可添加（默认配置直接生效）"
                : "还没有区块\n点击左侧组件，或把组件拖到这里 ✨");
        var empty = Ui.Text(text, 12, Ui.BrMuted);
        empty.TextAlignment = TextAlignment.Center;
        empty.Margin = new Thickness(8, 20, 8, 20);
        return empty;
    }

    private Border BuildBlockRow(JsonObject block, int index, int count, int globalIndex)
    {
        var id = J.S(block, "id");
        var meta = MetaOf(J.S(block, "type"));
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var num = Ui.Text((index + 1).ToString(), 11, Ui.BrFaint, bold: true);
        num.HorizontalAlignment = HorizontalAlignment.Center;
        grid.Children.Add(num);

        var glyph = new Border
        {
            Width = 26, Height = 26, CornerRadius = new CornerRadius(8), Background = Ui.HexBrush(meta.ToneBg, Ui.BrSoftBg),
            Margin = new Thickness(0, 0, 7, 0), VerticalAlignment = VerticalAlignment.Center,
            Child = new TextBlock
            {
                Text = meta.Glyph, FontSize = meta.Glyph.Length > 2 ? 9.5 : 12.5, FontWeight = FontWeights.Bold,
                Foreground = Ui.HexBrush(meta.Tone, Ui.BrPrimaryStrong), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
            },
        };
        Grid.SetColumn(glyph, 1);
        grid.Children.Add(glyph);

        var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        info.Children.Add(Ui.Text(meta.Label, 12.5, Ui.BrText, bold: true));
        var sum = Ui.Text(Summarize(block), 10.5, Ui.BrMuted);
        sum.TextTrimming = TextTrimming.CharacterEllipsis;
        info.Children.Add(sum);
        _rowSummaries[id] = sum;
        Grid.SetColumn(info, 2);
        grid.Children.Add(info);

        var acts = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        Button Mini(string text, string tip, Action act)
        {
            var b = Ui.Btn(text, false, act, small: true);
            b.Padding = new Thickness(6, 2, 6, 2);
            b.MinWidth = 24;
            b.ToolTip = L.T(tip);
            b.Margin = new Thickness(2, 0, 0, 0);
            return b;
        }
        if (index > 0) acts.Children.Add(Mini("↑", "上移", () => MoveBlockBy(id, -1)));
        if (index < count - 1) acts.Children.Add(Mini("↓", "下移", () => MoveBlockBy(id, 1)));
        acts.Children.Add(Mini("⧉", "复制一份", () => DuplicateBlock(id)));
        acts.Children.Add(Mini("✕", "删除区块", () => DeleteBlock(id)));
        Grid.SetColumn(acts, 3);
        grid.Children.Add(acts);

        var rowIndex = globalIndex;
        var row = new Border
        {
            Background = Ui.BrPanelSoft, BorderBrush = Ui.BrBorder, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(11),
            Padding = new Thickness(5), Margin = new Thickness(0, 0, 0, 5), Child = grid, Cursor = Cursors.Hand, Tag = id, Focusable = true,
        };
        row.MouseLeftButtonDown += (s, e) =>
        {
            _dragStartPoint = e.GetPosition(this);
            try { row.Focus(); } catch { }
            if (e.ClickCount == 2)
            {
                _dragPayload = null;
                _dragRow = null;
                SelectBlock(id, false);
                OpenDetailTabFor(id);
                e.Handled = true;
                return;
            }
            _dragPayload = rowIndex;
            _dragRow = row;
            SelectBlock(id, false);
            e.Handled = true;
        };
        row.MouseEnter += (s, e) =>
        {
            if ((row.Tag as string) != _blockId) { row.BorderBrush = Ui.BrPrimary; row.Background = Ui.BrHover; }
        };
        row.MouseLeave += (s, e) =>
        {
            if ((row.Tag as string) != _blockId) { row.BorderBrush = Ui.BrBorder; row.Background = Ui.BrPanelSoft; }
        };
        return row;
    }

    private void PaintBlockListSelection()
    {
        if (_effectsOnlyList) return;
        foreach (var row in _rowElements)
        {
            var id = row.Tag as string;
            var on = id != null && id == _blockId;
            row.Background = on ? Ui.BrPrimarySoft : Ui.BrPanelSoft;
            row.BorderBrush = on ? Ui.BrPrimary : Ui.BrBorder;
        }
    }

    private void UpdateRowSummary(string id)
    {
        if (id == null || !_rowSummaries.TryGetValue(id, out var tb)) return;
        var block = BlockById(id);
        if (block == null || J.S(block, "type") == "effect") return;
        tb.Text = Summarize(block);
    }

    private int InsertIndexAfterSelection()
    {
        var blocks = Blocks();
        if (blocks == null) return 0;
        var idx = BlockIndex(_blockId);
        return idx < 0 ? blocks.Count : idx + 1;
    }

    private void AddBlock(string type, int index)
    {
        if (_noProject) return;
        if (IsTextEffectPayload(type))
        {
            var fxId = type.StartsWith("effect:", StringComparison.Ordinal) ? type.Substring(7) : type;
            _win.Toast($"「{TextEffectLabel(fxId)}」是文字特效：请拖到页面里的文字组件上应用，不能单独添加");
            return;
        }
        var blocks = Blocks();
        if (blocks == null) return;
        var block = NewBlock(type);
        var actualType = J.S(block, "type");
        var isEffect = actualType == "effect";
        var effectId = J.S(PropsOf(block), "effect");
        var label = isEffect
            ? (effectId == "custom" ? J.S(PropsOf(block), "fxName", "自定义特效") : EffectLabelOf(effectId))
            : MetaOf(actualType).Label;
        index = Math.Clamp(index, 0, blocks.Count);
        blocks.Insert(index, block);
        var newId = J.S(block, "id");
        _justAddedId = newId; // 下一次预览刷新时播放新加入的入场动画
        if (!isEffect)
        {
            _blockId = newId;
        }
        AfterStructureChange();
        if (isEffect)
        {
            _win.Toast(effectId == "custom"
                ? $"已添加页面特效「{label}」：默认配置已生效（整页背景粒子）· 双击可修改"
                : IsBuiltinParticleEffect(effectId)
                    ? $"已添加页面特效「{label}」：默认全屏生效 · 双击页面里的特效可修改"
                    : $"已添加页面特效「{label}」：默认配置已生效 · 双击页面里的特效可修改");
        }
        else
        {
            _win.Toast($"已添加「{label}」：单击文字可直接修改，双击在中间打开详细设置标签页");
        }
    }

    private void AfterStructureChange()
    {
        MarkDirty();
        RefreshBlockList();
        PruneDetailTabs();
        // 保持当前详细设置标签页的选中项（例如拖动排序 / 从预览缩放后不跳回第一个标签）
        RefreshDetailKeepTabIfOpen();
        RefreshBasicPanelSafe();
        _previewTimer.Stop();
        _previewTimer.Start();
    }

    private void MoveBlock(int from, int to)
    {
        var blocks = Blocks();
        if (blocks == null || from < 0 || from >= blocks.Count) return;
        if (to > from) to--;
        to = Math.Clamp(to, 0, blocks.Count - 1);
        if (to == from)
        {
            RefreshBlockList();
            return;
        }
        var node = blocks[from];
        blocks.RemoveAt(from);
        blocks.Insert(to, node);
        AfterStructureChange();
    }

    /// <summary>预览页直接拖动组件排序：finalIndex 是移除该组件后的最终插入下标（0..count-1）。</summary>
    private void MoveBlockTo(string id, int finalIndex)
    {
        var blocks = Blocks();
        if (blocks == null) return;
        var cur = BlockIndex(id);
        if (cur < 0) return;
        finalIndex = Math.Clamp(finalIndex, 0, blocks.Count - 1);
        if (finalIndex == cur)
        {
            RefreshBlockList();
            return;
        }
        var node = blocks[cur];
        blocks.RemoveAt(cur);
        blocks.Insert(finalIndex, node);
        _blockId = id;
        AfterStructureChange();
    }

    /// <summary>预览页拖动缩放：宽度写 boxMaxWidth（0 = 跟随容器），高度写 boxMinHeight（0 = 随内容自适应）。</summary>
    private void ApplyPreviewResize(string id, int maxWidth, int minHeight)
    {
        var block = BlockById(id);
        if (block == null) return;
        var props = PropsOf(block);
        var isButton = J.S(block, "type") == "button";
        if (maxWidth >= 0)
        {
            if (isButton)
            {
                if (maxWidth == 0) props.Remove("btnWidth");
                else props["btnWidth"] = Math.Clamp(maxWidth, 40, 1200);
            }
            else if (maxWidth == 0) props.Remove("boxMaxWidth");
            else props["boxMaxWidth"] = Math.Clamp(maxWidth, 200, 1600);
        }
        if (minHeight >= 0)
        {
            if (isButton)
            {
                if (minHeight == 0) props.Remove("btnHeight");
                else props["btnHeight"] = Math.Clamp(minHeight, 24, 400);
            }
            else if (minHeight == 0) props.Remove("boxMinHeight");
            else props["boxMinHeight"] = Math.Clamp(minHeight, 40, 2000);
        }
        MarkDirty();
        UpdateRowSummary(id);
        RefreshDetailKeepTabIfOpen();
        RefreshBasicPanelSafe();
        _previewTimer.Stop();
        _previewTimer.Start();
    }

    /// <summary>预览中直接拖动「不对齐」组件：写回 freeX / freeY（CSS transform translate）。</summary>
    private void ApplyPreviewFreeMove(string id, int x, int y)
    {
        var block = BlockById(id);
        if (block == null) return;
        var props = PropsOf(block);
        props["freeX"] = Math.Clamp(x, -2000, 2000);
        props["freeY"] = Math.Clamp(y, -2000, 2000);
        if (J.S(props, "align") != "free") props["align"] = "free";
        MarkDirty();
        UpdateRowSummary(id);
        RefreshDetailKeepTabIfOpen();
        RefreshBasicPanelSafe();
        _previewTimer.Stop();
        _previewTimer.Start();
    }

    private void MoveBlockBy(string id, int delta)
    {
        var blocks = Blocks();
        var idx = BlockIndex(id);
        if (blocks == null || idx < 0) return;
        // 列表只显示当前库对应的区块（效果库 = 特效，组件库 = 组件）：上移 / 下移在同一类区块之间交换位置
        var wantEffects = _libraryTab == "effects";
        var siblingIds = new List<string>();
        foreach (var b in blocks)
            if (b is JsonObject bo)
            {
                var isEffectBlock = J.S(bo, "type") == "effect";
                if (isEffectBlock == wantEffects) siblingIds.Add(J.S(bo, "id"));
            }
        int pos = siblingIds.IndexOf(id);
        int targetPos = pos + delta;
        if (pos < 0 || targetPos < 0 || targetPos >= siblingIds.Count) return;
        int targetIdx = BlockIndex(siblingIds[targetPos]);
        if (targetIdx < 0) return;
        var node = blocks[idx];
        blocks.RemoveAt(idx);
        if (targetIdx > idx) targetIdx--;
        int insertAt = delta > 0 ? targetIdx + 1 : targetIdx;
        insertAt = Math.Clamp(insertAt, 0, blocks.Count);
        blocks.Insert(insertAt, node);
        _blockId = id;
        AfterStructureChange();
    }

    private void DuplicateBlock(string id)
    {
        var blocks = Blocks();
        var idx = BlockIndex(id);
        if (blocks == null || idx < 0) return;
        var copy = blocks[idx].DeepClone() as JsonObject;
        if (copy == null) return;
        var newId = NewBlockId();
        copy["id"] = newId;
        blocks.Insert(idx + 1, copy);
        _blockId = newId;
        AfterStructureChange();
    }

    private void DeleteBlock(string id)
    {
        var blocks = Blocks();
        var idx = BlockIndex(id);
        if (blocks == null || idx < 0) return;
        blocks.RemoveAt(idx);
        if (_blockId == id)
            _blockId = blocks.Count == 0 ? "" : J.S(blocks[Math.Min(idx, blocks.Count - 1)] as JsonObject, "id");
        AfterStructureChange();
    }

    /// <summary>选中组件后按 Delete 键删除（正在输入文字 / 代码时不触发）。</summary>
    private void OnRootPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Delete) return;
        if (IsTypingTarget(Keyboard.FocusedElement as DependencyObject)) return;
        if (string.IsNullOrEmpty(_blockId) || BlockById(_blockId) == null) return;
        DeleteBlock(_blockId);
        e.Handled = true;
    }

    private static bool IsTypingTarget(DependencyObject d)
    {
        var cur = d;
        while (cur != null)
        {
            if (cur is TextBoxBase || cur is ComboBox || cur is CodeEditor) return true;
            var fullName = cur.GetType().FullName ?? "";
            if (fullName.StartsWith("ICSharpCode.AvalonEdit", StringComparison.Ordinal)) return true;
            DependencyObject parent = null;
            try { parent = VisualTreeHelper.GetParent(cur); } catch { }
            if (parent == null && cur is FrameworkElement fe)
            {
                try { parent = fe.Parent; } catch { }
            }
            if (parent == null)
            {
                try { parent = LogicalTreeHelper.GetParent(cur); } catch { }
            }
            cur = parent;
        }
        return false;
    }
}
