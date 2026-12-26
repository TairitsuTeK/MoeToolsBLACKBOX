using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MoeSiteStudio;

public partial class EditorView
{
    private void SwitchWorkspace(string id)
    {
        if (!string.IsNullOrEmpty(id) && id != PageCodeTabId && !_openTabs.Contains(id)) return;
        if (_activeTab == PageCodeTabId && id != PageCodeTabId) FlushPendingPageCode();
        _activeTab = id ?? "";
        ApplyWorkspaceVisibility();
        if (_activeTab == PageCodeTabId)
        {
            LoadPageCode(false);
        }
        else if (_activeTab.Length > 0)
        {
            _blockId = _activeTab;
            PaintBlockListSelection();
            RebuildDetailTabs();
            // 中间已经是完整详细设置页，右侧自动切到站点设置，避免与基础设置重复显示
            if (_rightMode != "site")
            {
                _rightMode = "site";
                ApplyRightMode();
            }
        }
        else
        {
            if (_webviewReady && _webview?.CoreWebView2 != null)
            {
                if (!string.IsNullOrEmpty(_blockId))
                {
                    var esc = _blockId.Replace("\\", "\\\\").Replace("'", "\\'");
                    _ = _webview.CoreWebView2.ExecuteScriptAsync($"window.__wbSelect && window.__wbSelect('{esc}')");
                }
                else
                {
                    _ = _webview.CoreWebView2.ExecuteScriptAsync("window.__wbSelect && window.__wbSelect(null)");
                }
            }
            if (!string.IsNullOrEmpty(_blockId) && _rightMode != "block")
            {
                _rightMode = "block";
                ApplyRightMode();
                RefreshBasicPanel();
            }
        }
        RefreshWorkspaceTabs();
    }

    private void ApplyWorkspaceVisibility()
    {
        var preview = _activeTab.Length == 0;
        var pageCode = _activeTab == PageCodeTabId;
        if (_previewPageHost != null) _previewPageHost.Visibility = preview ? Visibility.Visible : Visibility.Collapsed;
        if (_detailPageHost != null) _detailPageHost.Visibility = (!preview && !pageCode) ? Visibility.Visible : Visibility.Collapsed;
        if (_pageCodeHost != null) _pageCodeHost.Visibility = pageCode ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OpenDetailTabFor(string id)
    {
        var blk = BlockById(id);
        if (blk == null) return;
        // 页面特效不走组件详细设置：直接打开「修改特效」
        if (J.S(blk, "type") == "effect")
        {
            OpenEffectEdit(id);
            return;
        }
        if (!_openTabs.Contains(id)) _openTabs.Add(id);
        _blockId = id;
        PaintBlockListSelection();
        SwitchWorkspace(id);
    }

    private void CloseDetailTab(string id)
    {
        var idx = _openTabs.IndexOf(id);
        if (idx >= 0) _openTabs.RemoveAt(idx);
        if (_activeTab == id)
        {
            var next = _openTabs.Count == 0 ? "" : _openTabs[Math.Min(idx, _openTabs.Count - 1)];
            SwitchWorkspace(next);
        }
        else
        {
            RefreshWorkspaceTabs();
        }
    }

    /// <summary>删除区块 / 切换页面后清理已经失效的详细设置标签页。</summary>
    private void PruneDetailTabs()
    {
        _openTabs.RemoveAll(id => BlockById(id) == null);
        if (_activeTab.Length > 0 && _activeTab != PageCodeTabId && !_openTabs.Contains(_activeTab)) _activeTab = "";
        ApplyWorkspaceVisibility();
        RefreshWorkspaceTabs();
    }

    private void CloseAllDetailTabs()
    {
        _openTabs.Clear();
        _activeTab = "";
        ApplyWorkspaceVisibility();
        RefreshWorkspaceTabs();
    }
}
