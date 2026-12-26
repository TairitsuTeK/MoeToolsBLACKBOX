using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace MoeSiteStudio;

public partial class MainWindow : Window
{
    private const string AppTitle = "萌站工坊 · 个人网站制造器";
    private Grid _root;
    private readonly Border _toast;
    private readonly TextBlock _toastText;
    private readonly DispatcherTimer _toastTimer;
    private TextBlock _maxGlyph;
    private bool _allowClose;
    private bool _closePromptOpen;
    private bool _startupChooserShown;

    public static string RecentFile => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MoeSiteStudio", "recent.json");

    public static string DefaultProjectsRoot => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "MoeSiteProjects");

    public MainWindow()
    {
        Title = L.T(AppTitle);
        Width = 1380;
        Height = 840;
        MinWidth = 1120;
        MinHeight = 680;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.CanResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Ui.BrBg;
        // AllowsTransparency 必须为 false：这样窗口才是标准 DWM 窗口，Windows 11 的打开 / 关闭 / 最小化 / 最大化原生动画才能生效
        AllowsTransparency = false;
        FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI, sans-serif");
        FontSize = 13.5 * Ui.FontScale;
        try { Icon = BitmapFrame.Create(new Uri("pack://application:,,,/Assets/app.ico", UriKind.Absolute)); } catch { }
        // 不使用 WPF 的 WindowChrome：它在扩展玻璃帧后会关闭 DWM 绘制的 Windows 11 窗口阴影。
        // 改为在 WndProc 中自行处理 WM_NCCALCSIZE / WM_NCHITTEST（见 MainWindow.Util.cs），
        // 保留 WS_CAPTION / WS_THICKFRAME 等样式位（见 Win11.cs），由系统绘制圆角与外部阴影。

        BuildShell();

        _toastText = new TextBlock
        {
            Foreground = Brushes.White, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, FontSize = 13 * Ui.FontScale,
        };
        _toast = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(0xF2, 0x1F, 0x42, 0x52)),
            CornerRadius = new CornerRadius(14),
            Padding = new Thickness(18, 10, 18, 10),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 26),
            Visibility = Visibility.Collapsed,
            Child = _toastText,
            Effect = Ui.Shadow(18, 2, 0.25),
        };
        Panel.SetZIndex(_toast, 999);
        _toastTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(3.2) };
        _toastTimer.Tick += (s, e) =>
        {
            _toastTimer.Stop();
            _toast.Visibility = Visibility.Collapsed;
        };

        // 直接打开编辑页面（尚未打开项目时添加内容等按钮为灰色禁用）
        ShowEmptyEditor();
        PrepareOpenAnimation();
        Loaded += (s, e) =>
        {
            PlayOpenAnimation();
            // 启动后弹出简化的「选择模板 / 新建项目」窗口；若命令行已经打开了项目则跳过
            Dispatcher.BeginInvoke(new Action(ShowStartupChooserIfNeeded), DispatcherPriority.ApplicationIdle);
        };
        Closing += OnWindowClosing;
        SourceInitialized += (s, e) => HookMaximize();
        PreviewKeyDown += OnMainPreviewKeyDown;
    }

    /// <summary>重建窗口外壳（标题栏 + 内容区）：切换深浅色 / 字号时用新主题画刷重新构建。</summary>
    private void BuildShell()
    {
        var shell = new Grid();
        shell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(38) });
        shell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        shell.Children.Add(BuildTitleBar());
        _root = new Grid();
        Grid.SetRow(_root, 1);
        shell.Children.Add(_root);
        Content = shell;
    }
}
