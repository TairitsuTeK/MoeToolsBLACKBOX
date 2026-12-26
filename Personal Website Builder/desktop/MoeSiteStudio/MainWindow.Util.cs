using System.Runtime.InteropServices;
using System.Text.Json.Nodes;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using Microsoft.Win32;

namespace MoeSiteStudio;

public partial class MainWindow
{
    [StructLayout(LayoutKind.Sequential)]
    private struct POINT { public int X; public int Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct MINMAXINFO
    {
        public POINT ptReserved;
        public POINT ptMaxSize;
        public POINT ptMaxPosition;
        public POINT ptMinTrackSize;
        public POINT ptMaxTrackSize;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct NCCALCSIZE_PARAMS
    {
        public RECT rgrc0;
        public RECT rgrc1;
        public RECT rgrc2;
        public IntPtr lppos;
    }

    private const int WM_GETMINMAXINFO = 0x0024;
    private const int WM_NCCALCSIZE = 0x0083;
    private const int WM_NCHITTEST = 0x0084;
    private const int WM_NCACTIVATE = 0x0086;

    private const int HTCLIENT = 1;
    private const int HTLEFT = 10;
    private const int HTRIGHT = 11;
    private const int HTTOP = 12;
    private const int HTTOPLEFT = 13;
    private const int HTTOPRIGHT = 14;
    private const int HTBOTTOM = 15;
    private const int HTBOTTOMLEFT = 16;
    private const int HTBOTTOMRIGHT = 17;

    /// <summary>窗口四边用于拖拽缩放的透明命中区域（DIP），与原先 WindowChrome.ResizeBorderThickness 一致。</summary>
    private const double ResizeBorder = 6;

    [DllImport("user32.dll")]
    private static extern IntPtr DefWindowProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern int GetSystemMetrics(int index);

    [DllImport("user32.dll")]
    private static extern bool IsZoomed(IntPtr hwnd);

    private const int SM_CXFRAME = 32;
    private const int SM_CYFRAME = 33;
    private const int SM_CXPADDEDBORDER = 92;

    private void HookMaximize()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero) return;
        HwndSource.FromHwnd(hwnd)?.AddHook(WndProc);
        Win11.Apply(this, true);
    }

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_GETMINMAXINFO && WindowState != WindowState.Minimized)
        {
            var mmi = Marshal.PtrToStructure<MINMAXINFO>(lParam);
            mmi.ptMaxPosition.X = 0;
            mmi.ptMaxPosition.Y = 0;
            var wa = SystemParameters.WorkArea;
            var dpi = VisualTreeHelper.GetDpi(this);
            mmi.ptMaxSize.X = (int)Math.Round(wa.Width * dpi.DpiScaleX);
            mmi.ptMaxSize.Y = (int)Math.Round(wa.Height * dpi.DpiScaleY);
            Marshal.StructureToPtr(mmi, lParam, true);
            handled = true;
            return IntPtr.Zero;
        }

        if (msg == WM_NCCALCSIZE && wParam != IntPtr.Zero)
        {
            // 整个窗口矩形都是客户区（标题栏与四边全部由 WPF 自绘），
            // 不再让系统绘制非客户区；保留的 WS_CAPTION / WS_THICKFRAME 样式位让 DWM 继续
            // 绘制 Windows 11 原生阴影、圆角与最小化 / 最大化动画。
            if (WindowState == WindowState.Maximized || IsZoomed(hwnd))
            {
                // 最大化时系统会把窗口矩形扩到工作区外一圈不可见的缩放边框里，
                // 把客户区缩回工作区，保证内容不被屏幕边缘裁掉、也不遮挡任务栏。
                var p = Marshal.PtrToStructure<NCCALCSIZE_PARAMS>(lParam);
                int bx = GetSystemMetrics(SM_CXFRAME) + GetSystemMetrics(SM_CXPADDEDBORDER);
                int by = GetSystemMetrics(SM_CYFRAME) + GetSystemMetrics(SM_CXPADDEDBORDER);
                p.rgrc0.Left += bx;
                p.rgrc0.Top += by;
                p.rgrc0.Right -= bx;
                p.rgrc0.Bottom -= by;
                Marshal.StructureToPtr(p, lParam, false);
            }
            handled = true;
            return IntPtr.Zero;
        }

        if (msg == WM_NCHITTEST && ResizeMode != ResizeMode.NoResize)
        {
            // 自绘窗口没有系统边框，自己返回四边 / 四角的缩放命中区域
            handled = true;
            return new IntPtr(ResizeHitTest(lParam));
        }

        if (msg == WM_NCACTIVATE)
        {
            // 激活 / 取消激活时阻止 DefWindowProc 在非客户区重绘系统标题栏
            handled = true;
            return DefWindowProc(hwnd, msg, wParam, new IntPtr(-1));
        }

        return IntPtr.Zero;
    }

    /// <summary>WM_NCHITTEST：窗口边缘 6 DIP 内返回对应的缩放热区，其余交给 WPF 控件（HTCLIENT）。</summary>
    private int ResizeHitTest(IntPtr lParam)
    {
        if (WindowState == WindowState.Maximized) return HTCLIENT;
        long lp = lParam.ToInt64();
        var screen = new Point(unchecked((short)(lp & 0xFFFF)), unchecked((short)((lp >> 16) & 0xFFFF)));
        Point p;
        try { p = PointFromScreen(screen); } catch { return HTCLIENT; }
        double w = ActualWidth, h = ActualHeight;
        bool left = p.X < ResizeBorder;
        bool right = p.X >= w - ResizeBorder;
        bool top = p.Y < ResizeBorder;
        bool bottom = p.Y >= h - ResizeBorder;
        if (top && left) return HTTOPLEFT;
        if (top && right) return HTTOPRIGHT;
        if (bottom && left) return HTBOTTOMLEFT;
        if (bottom && right) return HTBOTTOMRIGHT;
        if (left) return HTLEFT;
        if (right) return HTRIGHT;
        if (top) return HTTOP;
        if (bottom) return HTBOTTOM;
        return HTCLIENT;
    }

    /// <summary>
    /// 应用设置变更（深浅色 / 界面字号 / 代码字号）：重建主题画刷、样式与整个窗口界面（保留编辑器中未保存的修改）。
    /// 注意：WPF 会在模板封存时冻结其中的画刷，因此主题切换不能原地改旧画刷颜色，必须整体重建。
    /// </summary>
    public void ApplyPrefs(bool rebuild = true)
    {
        var ed = _root?.Children.OfType<EditorView>().FirstOrDefault();
        (string Dir, System.Text.Json.Nodes.JsonObject Project, bool Dirty, string SavedAt, string PageId)? snap = null;
        if (ed != null)
        {
            snap = ed.Snapshot();
            ed.Deactivate();
        }
        // 先把旧内容（编辑器视图 / Toast）从旧根节点上取下，
        // 否则重建根节点后 Toast 仍属于旧父级，会抛「元素已经是另一个元素的逻辑子元素」。
        _root?.Children.Clear();
        Prefs.Apply();
        Title = L.T(AppTitle);
        Background = Ui.BrBg;
        FontSize = 13.5 * Ui.FontScale;
        if (_toastText != null) _toastText.FontSize = 13 * Ui.FontScale;
        if (!rebuild)
        {
            Win11.Apply(this, true);
            return;
        }
        if (Application.Current != null)
        {
            Application.Current.Resources.MergedDictionaries.Clear();
            Application.Current.Resources.MergedDictionaries.Add(Ui.BuildStyles());
        }
        BuildShell();
        Win11.Apply(this, true);
        if (snap != null)
        {
            var s = snap.Value;
            if (string.IsNullOrEmpty(s.Dir))
            {
                // 尚未打开项目：重建同样的空白编辑器（按钮保持灰色禁用）
                ShowEmptyEditor();
            }
            else
            {
                var view = new EditorView(this, s.Dir, s.Project, s.Dirty, s.SavedAt, s.PageId);
                _root.Children.Clear();
                _root.Children.Add(view);
                _root.Children.Add(_toast);
                Ui.FadeSlideIn(view, 0, 190);
            }
        }
        else
        {
            ShowEmptyEditor();
        }
    }

    private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        if (!_closeAnimDone && IsLoaded)
        {
            e.Cancel = true;
            if (_allowClose)
            {
                // 用户已确认退出（或窗口本身没有未保存内容）：播放关闭动画后再真正关闭
                if (!_closeAnimating) PlayCloseAnimation();
                return;
            }
            var editor = _root.Children.OfType<EditorView>().FirstOrDefault();
            if (editor != null && editor.IsDirty)
            {
                if (_closePromptOpen) return;
                _closePromptOpen = true;
                // 关闭事件中不能直接弹模态窗口，延迟到下一轮消息循环再显示
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    try
                    {
                        var r = Dlg.AskUnsaved(this, "还有未保存的修改", "当前项目还有未保存的修改，退出前要保存吗？",
                            "保存并退出", "直接退出", "继续编辑");
                        if (r == UnsavedChoice.Cancel) return;
                        if (r == UnsavedChoice.Save && !editor.SaveNow()) return;
                        _allowClose = true;
                        Close();
                    }
                    finally
                    {
                        _closePromptOpen = false;
                    }
                }), DispatcherPriority.Normal);
                return;
            }
            if (!_closeAnimating) PlayCloseAnimation();
            return;
        }
        try { Core.Call("preview.stop", null); } catch { }
    }

    public void Toast(string message)
    {
        _toastText.Text = message;
        _toast.Visibility = Visibility.Visible;
        _toastTimer.Stop();
        _toastTimer.Start();
    }

    public void ShowLanding()
    {
        _root.Children.Clear();
        var view = new LandingView(this);
        _root.Children.Add(view);
        _root.Children.Add(_toast);
        Ui.FadeSlideIn(view, 10, 200);
    }

    /// <summary>当前显示的编辑器（未打开项目时是灰色禁用状态的空白编辑器）。</summary>
    public EditorView CurrentEditor => _root?.Children.OfType<EditorView>().FirstOrDefault();

    /// <summary>直接打开编辑页面：尚未打开项目时编辑区可见但添加内容 / 保存 / 导出等按钮均为灰色不可点击。</summary>
    public void ShowEmptyEditor()
    {
        var prev = CurrentEditor;
        if (prev != null && prev.HasProject)
        {
            try { prev.Deactivate(); } catch { }
        }
        _root.Children.Clear();
        var view = EditorView.Empty(this);
        _root.Children.Add(view);
        _root.Children.Add(_toast);
        Ui.FadeSlideIn(view, 0, 160);
    }

    public void OpenEditor(string dir, JsonNode project)
    {
        _startupChooserShown = true;
        var prev = CurrentEditor;
        if (prev != null)
        {
            try { prev.Deactivate(); } catch { }
        }
        _root.Children.Clear();
        var view = new EditorView(this, dir, project);
        _root.Children.Add(view);
        _root.Children.Add(_toast);
        Ui.FadeSlideIn(view, 0, 180);
    }

    /// <summary>把项目记录到「最近打开」（Rust 核心持久化）。</summary>
    public void Remember(string dir, string name)
    {
        try
        {
            Core.Call("recent.add", new { file = RecentFile, path = dir, name = name ?? "" });
        }
        catch
        {
            // 最近列表写入失败不影响主流程
        }
    }

    // ------------------------------------------------------------------
    // 经典编辑器式流程：启动直接进入编辑页 + 简化的模板选择窗口 + 文件 / 编辑 / 视图 / 关于菜单
    // ------------------------------------------------------------------

    /// <summary>启动后若还没有打开项目（例如命令行没有传入有效项目），弹出简化的模板选择窗口。</summary>
    private void ShowStartupChooserIfNeeded()
    {
        if (_startupChooserShown) return;
        var ed = CurrentEditor;
        if (ed != null && ed.HasProject) return;
        _startupChooserShown = true;
        NewProjectFlow();
    }

    /// <summary>切换项目前确认未保存的修改：返回 false 表示用户选择继续编辑、取消切换。</summary>
    public bool ConfirmSwitchProject()
    {
        var ed = CurrentEditor;
        if (ed == null || !ed.HasProject || !ed.IsDirty) return true;
        var r = Dlg.AskUnsaved(this, "还有未保存的修改", "当前项目还有未保存的修改，要先保存吗？", "保存并继续", "不保存继续", "继续编辑");
        if (r == UnsavedChoice.Cancel) return false;
        if (r == UnsavedChoice.Save && !ed.SaveNow()) return false;
        return true;
    }

    /// <summary>「文件 → 新建项目」：弹出简化的模板 / 新建窗口；创建成功后打开新项目，取消则保持现状。</summary>
    public void NewProjectFlow()
    {
        if (!ConfirmSwitchProject()) return;
        var dlg = new NewProjectDialog(this, null);
        dlg.ShowDialog();
        if (!dlg.Accepted) return;
        if (dlg.RequestOpenExisting)
        {
            OpenProjectFlow();
            return;
        }
        if (dlg.ResultDir == null) return;
        Remember(dlg.ResultDir, J.S(dlg.ResultProject, "name"));
        OpenEditor(dlg.ResultDir, dlg.ResultProject);
        Toast("✓ 项目已创建，开始搭建吧");
    }

    /// <summary>「文件 → 打开项目」：选择包含 project.json 的项目文件夹并打开。</summary>
    public void OpenProjectFlow()
    {
        if (!ConfirmSwitchProject()) return;
        var dlg = new OpenFolderDialog { Title = L.T("选择项目文件夹（里面要有 project.json）") };
        if (dlg.ShowDialog(this) != true) return;
        OpenProjectPath(dlg.FolderName);
    }

    /// <summary>按路径打开已有项目（内部先读取校验，再进入编辑器）。</summary>
    public void OpenProjectPath(string path)
    {
        try
        {
            var data = Core.Call("project.open", new { path });
            var dir = J.S(data, "dir");
            var project = J.Obj(data, "project");
            if (project == null) return;
            Remember(dir, J.S(project, "name"));
            OpenEditor(dir, project);
        }
        catch (Exception ex)
        {
            Dlg.Warn(this, "打开项目失败：" + ex.Message);
        }
    }

    /// <summary>保存当前项目（快捷键 / 菜单）：未打开项目时忽略。</summary>
    public void SaveCurrentProject()
    {
        var ed = CurrentEditor;
        if (ed != null && ed.HasProject) ed.SaveProject();
    }

    /// <summary>导出当前项目（快捷键 / 菜单）：未打开项目时忽略。</summary>
    public void ExportCurrentProject()
    {
        var ed = CurrentEditor;
        if (ed != null && ed.HasProject) ed.ShowExportDialog();
    }

    /// <summary>Ctrl+N / Ctrl+O / Ctrl+S / Ctrl+E 快捷键（在窗口级别捕获，输入框内同样生效）。</summary>
    private void OnMainPreviewKeyDown(object sender, KeyEventArgs e)
    {
        if ((Keyboard.Modifiers & ModifierKeys.Control) != ModifierKeys.Control) return;
        switch (e.Key)
        {
            case Key.N: e.Handled = true; NewProjectFlow(); break;
            case Key.O: e.Handled = true; OpenProjectFlow(); break;
            case Key.S: e.Handled = true; SaveCurrentProject(); break;
            case Key.E: e.Handled = true; ExportCurrentProject(); break;
        }
    }
}
