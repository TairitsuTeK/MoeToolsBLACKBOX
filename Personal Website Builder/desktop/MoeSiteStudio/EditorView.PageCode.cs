using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace MoeSiteStudio;

public partial class EditorView
{
    private const string PageCodeTabId = "__pagecode__";
    private static readonly string[] PageCodeLangs = { "html", "css", "js" };

    private Border _pageCodeHost;
    private TextBlock _pageCodeTitle;
    private TextBlock _pageCodeStatus;
    private Button _pageCodeResetBtn;
    private StackPanel _pageCodeLangHost;
    private ContentControl _pageCodeEditorHost;
    private CodeEditor _pageCodeEditor;
    private string _pageCodeLang = "html";
    private string _pageCodePageId = "";
    private JsonObject _pageCodeSnap;
    private readonly Dictionary<string, string> _pageCodeBuf = new();
    private readonly Dictionary<string, string> _pageCodeApplied = new();
    private readonly Dictionary<string, bool> _pageCodeDirty = new();
    private bool _pageCodeSuppress;
    private bool _pageCodeApplying;
    private HashSet<string> _pageCodeBaselineCssRules = new();
    private DispatcherTimer _pageCodeApplyTimer;
    private DispatcherTimer _pageCodeRefreshTimer;

    private bool HasUnsavedPageCode => _pageCodeDirty.Values.Any(v => v);

    private Border BuildPageCodePanel()
    {
        var root = new Border
        {
            Background = Ui.BrPanel, BorderBrush = Ui.BrBorder, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(14),
            Effect = Ui.Shadow(10, 2, 0.06),
        };
        var grid = new Grid();
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });

        var head = new DockPanel { Margin = new Thickness(16, 12, 12, 4), LastChildFill = true };
        var actions = new StackPanel { Orientation = Orientation.Horizontal };
        _pageCodeResetBtn = Ui.Btn("↺ 恢复默认生成", false, () => ResetPageCode(), small: true);
        _pageCodeResetBtn.Margin = new Thickness(0, 0, 6, 0);
        actions.Children.Add(_pageCodeResetBtn);
        var saveBtn = Ui.Btn("💾 立即同步", true, () => SavePageCode(), small: true);
        actions.Children.Add(saveBtn);
        DockPanel.SetDock(actions, Dock.Right);
        head.Children.Add(actions);

        var titles = new StackPanel();
        _pageCodeTitle = Ui.Text("📝 页面代码", 15, Ui.BrText, bold: true);
        titles.Children.Add(_pageCodeTitle);
        _pageCodeStatus = Ui.Text("", 11, Ui.BrMuted);
        _pageCodeStatus.Margin = new Thickness(0, 2, 0, 0);
        titles.Children.Add(_pageCodeStatus);
        head.Children.Add(titles);
        grid.Children.Add(head);

        var hint = Ui.Text("当前页面的前端实时代码：公共样式 / 脚本只包含当前页面组件需要的部分（页面含自定义 HTML / 任意 HTML 区块 / 改写过的组件内部 HTML 时输出完整公共文件）；改代码会实时同步到页面与图形界面，图形界面操作也会实时刷新代码。CSS / JS 的「站点自定义」「本页专属」区域可直接编辑，公共区域由程序自动生成。", 10.5, Ui.BrMuted);
        hint.TextWrapping = TextWrapping.Wrap;
        hint.Margin = new Thickness(16, 0, 16, 6);
        SetRow(hint, 1);
        grid.Children.Add(hint);

        _pageCodeLangHost = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(16, 0, 16, 4) };
        SetRow(_pageCodeLangHost, 2);
        grid.Children.Add(_pageCodeLangHost);

        _pageCodeEditorHost = new ContentControl { Margin = new Thickness(12, 2, 12, 8) };
        SetRow(_pageCodeEditorHost, 3);
        grid.Children.Add(_pageCodeEditorHost);
        root.Child = grid;

        _pageCodeApplyTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) };
        _pageCodeApplyTimer.Tick += (s, e) => { _pageCodeApplyTimer.Stop(); ApplyPendingPageCode(false); };
        _pageCodeRefreshTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
        _pageCodeRefreshTimer.Tick += (s, e) => { _pageCodeRefreshTimer.Stop(); RefreshPageCodeFromModelIfIdle(); };
        RefreshPageCodePills();
        return root;
    }

    private void OpenPageCodeTab()
    {
        _activeTab = PageCodeTabId;
        LoadPageCode(true);
        SwitchWorkspace(PageCodeTabId);
    }

    private string AppliedPageCode(string lang)
        => _pageCodeApplied.TryGetValue(lang, out var t) ? t : "";

    private void LoadPageCode(bool force)
    {
        if (_pageCodeHost == null || Page() == null) return;
        bool samePage = _pageCodePageId == _pageId && _pageCodeSnap != null;
        if (force || !samePage || !HasUnsavedPageCode)
        {
            try
            {
                var snap = Core.Call("page.code", new { project = _project, pageId = _pageId }) as JsonObject ?? new JsonObject();
                _pageCodeSnap = snap;
                _pageCodePageId = _pageId;
                _pageCodeBuf.Clear();
                _pageCodeApplied.Clear();
                _pageCodeDirty.Clear();
                foreach (var lang in PageCodeLangs)
                {
                    var txt = J.S(snap, lang);
                    _pageCodeBuf[lang] = txt;
                    _pageCodeApplied[lang] = txt;
                    _pageCodeDirty[lang] = false;
                }
                CachePageCodeBaselines();
            }
            catch (Exception ex)
            {
                if (_pageCodeStatus != null) _pageCodeStatus.Text = "加载页面代码失败：" + ex.Message;
                return;
            }
        }
        RefreshPageCodePills();
        RebuildPageCodeEditor();
        UpdatePageCodeStatus();
    }

    private void CachePageCodeBaselines()
    {
        _pageCodeBaselineCssRules = new HashSet<string>();
        if (_pageCodeSnap == null) return;
        var css = J.S(_pageCodeSnap, "css");
        if (PageCodeSync.SplitThreeSections(css, PageCodeSync.CssCommonMarker, PageCodeSync.CssSiteMarker, PageCodeSync.CssPageMarker, out var common, out _, out _))
        {
            foreach (var rule in PageCodeSync.SplitCssRules(common))
                _pageCodeBaselineCssRules.Add(PageCodeSync.NormalizeRule(rule));
        }
    }

    private void RefreshPageCodePills()
    {
        if (_pageCodeLangHost == null) return;
        _pageCodeLangHost.Children.Clear();
        var labels = new Dictionary<string, string> { ["html"] = "HTML 源码", ["css"] = "CSS 样式", ["js"] = "JS 脚本" };
        foreach (var lang in PageCodeLangs)
        {
            var l = lang;
            var active = _pageCodeLang == l;
            var over = PageCodeOverridden(l);
            var label = labels[l] + (over ? " · 已自定义" : "");
            var b = Ui.Btn(label, active, () => SwitchPageCodeLang(l), small: true);
            b.Margin = new Thickness(0, 0, 6, 0);
            _pageCodeLangHost.Children.Add(b);
        }
        if (_pageCodeResetBtn != null)
        {
            _pageCodeResetBtn.Content = _pageCodeLang switch
            {
                "html" => L.T("↺ 恢复默认生成"),
                "css" => L.T("↺ 清空本页 CSS"),
                _ => L.T("↺ 清空本页 JS"),
            };
        }
    }

    private bool PageCodeOverridden(string lang)
    {
        var page = Page();
        if (page == null) return false;
        return lang switch
        {
            "html" => !string.IsNullOrWhiteSpace(J.S(page, "customHtml")),
            "css" => !string.IsNullOrWhiteSpace(J.S(page, "customCss")),
            _ => !string.IsNullOrWhiteSpace(J.S(page, "customJs")),
        };
    }

    private void RebuildPageCodeEditor()
    {
        if (_pageCodeEditorHost == null) return;
        _pageCodeSuppress = true;
        try
        {
            var lang = _pageCodeLang switch
            {
                "css" => CodeEditor.CodeLang.Css,
                "js" => CodeEditor.CodeLang.Js,
                _ => CodeEditor.CodeLang.Html,
            };
            var text = _pageCodeBuf.TryGetValue(_pageCodeLang, out var t) ? t : "";
            _pageCodeEditor = new CodeEditor(lang, text, 520);
            _pageCodeEditor.TextChanged += OnPageCodeTextChanged;
            _pageCodeEditorHost.Content = _pageCodeEditor;
        }
        finally
        {
            _pageCodeSuppress = false;
        }
    }

    private void SwitchPageCodeLang(string lang)
    {
        if (lang == _pageCodeLang) return;
        FlushPendingPageCode();
        if (_pageCodeEditor != null) _pageCodeBuf[_pageCodeLang] = _pageCodeEditor.Text ?? "";
        _pageCodeLang = lang;
        // 切换到其它语言页签时重新取完整快照：保证 HTML / CSS / JS 三个页签与当前模型完全实时一致
        LoadPageCode(true);
    }

    private void OnPageCodeTextChanged(string text)
    {
        if (_pageCodeSuppress || _pageCodeEditor == null) return;
        var lang = _pageCodeLang;
        var cur = text ?? "";
        _pageCodeBuf[lang] = cur;
        var dirty = cur != AppliedPageCode(lang);
        _pageCodeDirty[lang] = dirty;
        UpdatePageCodeStatus();
        if (dirty)
        {
            _pageCodeApplyTimer?.Stop();
            _pageCodeApplyTimer?.Start();
        }
    }

    private void FlushPendingPageCode()
    {
        _pageCodeApplyTimer?.Stop();
        ApplyPendingPageCode(false);
    }

    private void ApplyPendingPageCode(bool toast)
    {
        _pageCodeApplyTimer?.Stop();
        if (_pageCodeEditor == null) return;
        if (_pageCodeDirty.TryGetValue(_pageCodeLang, out var dirty) && dirty)
        {
            var text = _pageCodeEditor.Text ?? "";
            _pageCodeBuf[_pageCodeLang] = text;
            ApplyPageCodeLang(_pageCodeLang, text, toast);
        }
        else if (toast)
        {
            _win.Toast("代码已是最新");
        }
    }

    private void SchedulePageCodeRefresh()
    {
        if (_pageCodeHost == null || _activeTab != PageCodeTabId) return;
        if (_pageCodeApplying || HasUnsavedPageCode) return;
        _pageCodeRefreshTimer?.Stop();
        _pageCodeRefreshTimer?.Start();
    }

    private void RefreshPageCodeFromModelIfIdle()
    {
        if (_pageCodeHost == null || _activeTab != PageCodeTabId) return;
        if (_pageCodeApplying || HasUnsavedPageCode) return;
        if (_pageCodeEditor != null && _pageCodeEditor.IsKeyboardFocusWithin) return;
        LoadPageCode(true);
    }

    private void ApplyPageCodeLang(string lang, string text, bool toast)
    {
        if (_pageCodeApplying) return;
        bool ok = false, changed = false;
        string note = "";
        _pageCodeApplying = true;
        try
        {
            if (lang == "html") ok = ApplyHtmlCode(text, out changed, out note);
            else if (lang == "css") ok = ApplyCssCode(text, out changed, out note);
            else ok = ApplyJsCode(text, out changed, out note);
            if (ok)
            {
                _pageCodeApplied[lang] = text;
                _pageCodeDirty[lang] = false;
                if (changed)
                {
                    MarkDirty();
                    RefreshBlockList();
                    if (_rightMode == "block") RefreshBasicPanel();
                    RefreshDetailKeepTabIfOpen();
                    _previewTimer?.Stop();
                    _previewTimer?.Start();
                }
            }
        }
        catch (Exception ex)
        {
            ok = false;
            note = "同步失败：" + ex.Message;
        }
        finally
        {
            _pageCodeApplying = false;
        }
        if (ok)
        {
            if (changed) UpdatePageCodeBaselineOnly(lang != "css");
            if (changed) RefreshPageCodePills();
            UpdatePageCodeStatus(note);
            if (toast) _win.Toast(string.IsNullOrEmpty(note) ? "已应用并实时同步到页面" : note);
        }
        else
        {
            UpdatePageCodeStatus(note);
            if (toast && !string.IsNullOrEmpty(note)) _win.Toast(note);
        }
    }

    private void UpdatePageCodeBaselineOnly(bool refreshCssRules = true)
    {
        try
        {
            var snap = Core.Call("page.code", new { project = _project, pageId = _pageId }) as JsonObject;
            if (snap == null) return;
            _pageCodeSnap = snap;
            _pageCodePageId = _pageId;
            if (refreshCssRules) CachePageCodeBaselines();
        }
        catch { }
    }

    private void UpdatePageCodeStatus(string note = "")
    {
        if (_pageCodeStatus == null) return;
        var prefix = _pageCodeLang switch
        {
            "css" => "当前页面 CSS = 本页用到的公共样式 + 站点自定义 CSS + 本页专属 CSS",
            "js" => "当前页面 JS = 本页用到的公共脚本 + 站点自定义 JS + 本页专属 JS",
            _ => "完整页面 HTML（与预览 / 导出完全一致）",
        };
        if (!string.IsNullOrEmpty(note))
        {
            _pageCodeStatus.Text = note;
            _pageCodeStatus.Foreground = Ui.BrPrimaryStrong;
            return;
        }
        var d = _pageCodeDirty.TryGetValue(_pageCodeLang, out var dirty) && dirty;
        _pageCodeStatus.Text = prefix + (d ? " · 正在实时同步…" : " · 已实时同步");
        _pageCodeStatus.Foreground = d ? Ui.BrPrimaryStrong : Ui.BrMuted;
    }

    private void SavePageCode()
    {
        if (_pageCodeEditor != null) _pageCodeBuf[_pageCodeLang] = _pageCodeEditor.Text ?? "";
        ApplyPendingPageCode(true);
    }

    private void ResetPageCode()
    {
        var page = Page();
        if (page == null) return;
        var lang = _pageCodeLang;
        var msg = lang == "html"
            ? "确定恢复当前页面的默认 HTML 生成吗？通过代码对组件内部 HTML 所做的自定义也会一并清除（组件内容恢复为图形界面里的设置）。"
            : lang == "css"
                ? "确定清空当前页面的专属 CSS 吗？（站点自定义 CSS 与公共样式不受影响）"
                : "确定清空当前页面的专属 JS 吗？（站点自定义 JS 与公共脚本不受影响）";
        if (!Dlg.Confirm(_win, "恢复默认生成", msg)) return;
        _pageCodeApplyTimer?.Stop();
        _pageCodeApplying = true;
        try
        {
            if (lang == "html")
            {
                page.Remove("customHtml");
                var blocks = Blocks();
                foreach (var blk in blocks.OfType<JsonObject>())
                {
                    if (blk["props"] is JsonObject props) props.Remove("rawInnerHtml");
                }
            }
            else if (lang == "css")
            {
                page.Remove("customCss");
            }
            else
            {
                page.Remove("customJs");
            }
            MarkDirty();
            RefreshBlockList();
            if (_rightMode == "block") RefreshBasicPanel();
            RefreshDetailKeepTabIfOpen();
            _previewTimer?.Stop();
            _previewTimer?.Start();
        }
        finally
        {
            _pageCodeApplying = false;
        }
        LoadPageCode(true);
        _win.Toast(lang == "html" ? "已恢复默认 HTML 生成" : lang == "css" ? "已清空本页 CSS" : "已清空本页 JS");
    }

    private bool ApplyHtmlCode(string text, out bool changed, out string note)
    {
        changed = false;
        note = "";
        var page = Page();
        if (page == null) return false;
        if (string.IsNullOrWhiteSpace(text)) { note = "HTML 代码为空，未同步"; return false; }
        bool hasDocEnd = text.Contains("</html>", StringComparison.OrdinalIgnoreCase) && text.Contains("<body", StringComparison.OrdinalIgnoreCase);
        if (!hasDocEnd)
        {
            note = "HTML 还未完整（缺少 <body> / </html>），输入完整后会自动实时同步…";
            return false;
        }
        var baseHtml = _pageCodeSnap != null ? J.S(_pageCodeSnap, "html") : "";
        // 兼容旧版整页覆盖模式
        if (!string.IsNullOrWhiteSpace(J.S(page, "customHtml")))
        {
            if (baseHtml == text) return true;
            page["customHtml"] = text;
            changed = true;
            note = "已更新整页自定义 HTML（图形界面新增组件不会自动进入自定义 HTML，可点「恢复默认生成」回到组件同步模式）";
            return true;
        }
        // 同步 HTML 里的自定义 style / script 标签
        SyncInlineTag(text, baseHtml, "style", "page-css", page, "customCss", ref changed);
        SyncInlineTag(text, baseHtml, "style", "custom-css", _settings, "customCss", ref changed);
        SyncInlineTag(text, baseHtml, "script", "page-js", page, "customJs", ref changed);
        SyncInlineTag(text, baseHtml, "script", "custom-js", _settings, "customJs", ref changed);

        var baseSections = PageCodeSync.ExtractSections(baseHtml).GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.First());
        var editList = PageCodeSync.ExtractSections(text);
        var editSections = editList.GroupBy(s => s.Id).ToDictionary(g => g.Key, g => g.First());
        if (editSections.Count == 0 && baseSections.Count > 0)
        {
            note = "未找到带 data-block-id 的组件区块，页面结构代码未同步";
            return false;
        }
        var blocks = Blocks();
        var removeIds = new List<string>();
        foreach (var blkNode in blocks.OfType<JsonObject>().ToList())
        {
            var id = J.S(blkNode, "id");
            if (!baseSections.TryGetValue(id, out var baseSec)) continue;
            if (!editSections.TryGetValue(id, out var editSec))
            {
                // 只有整个区块（连 data-block-id 节点）都被删除时才移除组件；输入中途未闭合时保留
                if (!text.Contains($"data-block-id=\"{id}\"", StringComparison.OrdinalIgnoreCase) &&
                    text.Contains("</main>", StringComparison.OrdinalIgnoreCase))
                    removeIds.Add(id);
                continue;
            }
            if (!string.Equals(baseSec.Inner.Trim(), editSec.Inner.Trim(), StringComparison.Ordinal))
            {
                var props = PropsOf(blkNode);
                var before = props.ToJsonString();
                PageCodeSync.SyncBlockInner(blkNode, editSec.Inner.Trim());
                if (props.ToJsonString() != before) changed = true;
            }
            var baseAlign = ExtractSectionAlign(baseSec.OpenTag);
            var editAlign = ExtractSectionAlign(editSec.OpenTag);
            if (!string.IsNullOrEmpty(editAlign) && editAlign != baseAlign)
            {
                var props = PropsOf(blkNode);
                if (J.S(props, "align") != editAlign)
                {
                    props["align"] = editAlign;
                    changed = true;
                }
            }
        }
        if (removeIds.Count > 0)
        {
            for (int i = blocks.Count - 1; i >= 0; i--)
            {
                if (blocks[i] is JsonObject b && removeIds.Contains(J.S(b, "id")))
                {
                    blocks.RemoveAt(i);
                    changed = true;
                }
            }
        }
        // 用户在 HTML 里新增的 section（带 data-block-id）：作为自定义 HTML 组件加入页面
        var existingIds = blocks.OfType<JsonObject>().Select(b => J.S(b, "id")).ToHashSet();
        foreach (var sec in editList)
        {
            if (string.IsNullOrWhiteSpace(sec.Id) || baseSections.ContainsKey(sec.Id) || existingIds.Contains(sec.Id)) continue;
            var nb = new JsonObject
            {
                ["id"] = sec.Id,
                ["type"] = "html",
                ["props"] = new JsonObject { ["html"] = sec.Inner.Trim() },
            };
            blocks.Add(nb);
            changed = true;
        }
        if (!changed && baseHtml != text)
        {
            note = "组件内容已同步；页头 / 页脚 / title 等页面外壳来自站点设计设置，不随 HTML 文本修改";
        }
        return true;
    }

    private static void SyncInlineTag(string text, string baseHtml, string tag, string id, JsonObject target, string prop, ref bool changed)
    {
        var baseline = PageCodeSync.ExtractTagContent(baseHtml, tag, id);
        var edited = PageCodeSync.ExtractTagContent(text, tag, id);
        if (edited == null)
        {
            if (baseline != null && target[prop] != null)
            {
                target.Remove(prop);
                changed = true;
            }
            return;
        }
        var content = edited.Trim();
        if (baseline != null && content == baseline.Trim()) return;
        if (baseline == null && content.Length == 0) return;
        if (J.S(target, prop) != content)
        {
            target[prop] = content;
            changed = true;
        }
    }

    private static string ExtractSectionAlign(string openTag)
    {
        var cls = PageCodeSync.Attr(openTag, "class");
        if (cls.Contains("align-center")) return "center";
        if (cls.Contains("align-right")) return "right";
        if (cls.Contains("align-left")) return "left";
        return "";
    }

    private bool ApplyCssCode(string text, out bool changed, out string note)
    {
        changed = false;
        note = "";
        var page = Page();
        if (page == null) return false;
        if (!PageCodeSync.SplitThreeSections(text, PageCodeSync.CssCommonMarker, PageCodeSync.CssSiteMarker, PageCodeSync.CssPageMarker, out var common, out var site, out var pageCustom))
        {
            note = "CSS 缺少 @moesite 标记注释（公共样式 / 站点自定义 / 本页专属），未同步。可点「恢复默认生成」重新加载完整代码。";
            return false;
        }
        // 公共样式区域被修改时，把新增 / 修改的规则追加到本页专属 CSS 作为覆盖
        var overrides = new List<string>();
        if (common.Length > 0)
        {
            var seen = new HashSet<string>();
            foreach (var rule in PageCodeSync.SplitCssRules(common))
            {
                var norm = PageCodeSync.NormalizeRule(rule);
                if (_pageCodeBaselineCssRules.Contains(norm)) continue;
                if (seen.Add(norm)) overrides.Add(rule);
            }
        }
        var combinedPage = pageCustom.Trim();
        if (overrides.Count > 0)
        {
            var append = "/* 来自页面代码 · 公共样式修改 */\n" + string.Join("\n", overrides);
            combinedPage = string.IsNullOrEmpty(combinedPage) ? append : combinedPage + "\n\n" + append;
        }
        var oldSite = J.S(_settings, "customCss");
        if (site != oldSite)
        {
            _settings["customCss"] = site;
            changed = true;
        }
        var oldPage = J.S(page, "customCss");
        if (combinedPage != oldPage)
        {
            page["customCss"] = combinedPage;
            changed = true;
        }
        if (overrides.Count > 0)
            note = "已把公共样式中的修改作为本页覆盖规则同步到页面专属 CSS";
        return true;
    }

    private bool ApplyJsCode(string text, out bool changed, out string note)
    {
        changed = false;
        note = "";
        var page = Page();
        if (page == null) return false;
        if (!PageCodeSync.SplitThreeSections(text, PageCodeSync.JsCommonMarker, PageCodeSync.JsSiteMarker, PageCodeSync.JsPageMarker, out var common, out var site, out var pageJs))
        {
            note = "JS 缺少 @moesite 标记注释（公共脚本 / 站点自定义 / 本页专属），未同步。可点「恢复默认生成」重新加载完整代码。";
            return false;
        }
        var baseJs = _pageCodeSnap != null ? J.S(_pageCodeSnap, "js") : "";
        string baseCommon = "";
        if (PageCodeSync.SplitThreeSections(baseJs, PageCodeSync.JsCommonMarker, PageCodeSync.JsSiteMarker, PageCodeSync.JsPageMarker, out var bc, out _, out _))
            baseCommon = bc.Trim();
        bool commonEdited = baseCommon.Length > 0 && common.Trim() != baseCommon;
        var oldSite = J.S(_settings, "customJs");
        if (site != oldSite)
        {
            _settings["customJs"] = site;
            changed = true;
        }
        var oldPage = J.S(page, "customJs");
        if (pageJs != oldPage)
        {
            page["customJs"] = pageJs;
            changed = true;
        }
        if (commonEdited)
            note = "公共脚本 site.js 由程序自动生成，请勿直接修改；请在下方「站点自定义 JS / 本页专属 JS」区域编辑（自定义区域已同步）";
        return true;
    }
}
