using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;

namespace MoeToolsBLACKBOX;

public partial class MainWindow : Window
{
    private const string DefaultHint = "提示：单击选择工具可查看工具说明，双击可启动工具。";
    private const double SidebarWidth = 200;

    private static readonly (string id, string label)[] Categories =
    {
        ("all", "全部工具"),
        ("site", "网站工具"),
        ("media", "媒体工具"),
    };

    private List<ToolEntry> _tools = new();
    private readonly Dictionary<string, Border> _categoryItems = new();
    private readonly Dictionary<string, (Border tile, TextBlock label)> _tiles = new();
    private string _category = "all";
    private string _selectedToolId;
    private TextBlock _hintText;
    private WrapPanel _gridHost;
    private StackPanel _categoryList;
    private long _lastLaunchTick;

    public MainWindow()
    {
        Title = Program.AppTitle;
        Width = 820;
        Height = 460;
        WindowStyle = WindowStyle.None;
        AllowsTransparency = false;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Ui.BrBg;
        FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
        FontSize = Ui.Fs(13);
        // 清晰文字渲染：布局取整到设备像素 + Display 字体格式化模式 + ClearType
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
        RenderOptions.SetClearTypeHint(this, ClearTypeHint.Enabled);
        try { Icon = BitmapFrame.Create(new Uri("pack://application:,,,/Assets/app.ico", UriKind.Absolute)); } catch { }
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 0,
            ResizeBorderThickness = new Thickness(0),
            GlassFrameThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            UseAeroCaptionButtons = false,
        });
        _tools = ToolCatalog.Create();
        BuildUi();
        SourceInitialized += (s, e) => Win11.Apply(this, true, resizable: false);
    }

    /// <summary>构建界面：左侧分类栏（标题 / 分类 / 版本号）+ 右侧提示栏与工具图标网格（布局参考图吧工具箱）。</summary>
    private void BuildUi()
    {
        Background = Ui.BrBg;
        _categoryItems.Clear();
        _tiles.Clear();

        var shell = new Grid();
        shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(SidebarWidth) });
        shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        // 与 MoeSiteStudio / MoeMediaPlayer 一致的水色渐变（BLACKBOX 深色主题），铺满整个窗口
        var grad = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        grad.GradientStops.Add(new GradientStop(Ui.BrBg.Color, 0));
        grad.GradientStops.Add(new GradientStop(Ui.BgGradMid, 0.45));
        grad.GradientStops.Add(new GradientStop(Ui.BgGradEnd, 1));
        var bg = new Border { Background = grad };
        Grid.SetColumnSpan(bg, 2);
        shell.Children.Add(bg);

        shell.Children.Add(BuildSidebar());
        var main = BuildMain();
        Grid.SetColumn(main, 1);
        shell.Children.Add(main);
        Content = shell;

        BuildCategoryItems();
        BuildToolGrid();
        SetHint(DefaultHint);
    }

    private void SelectCategory(string id)
    {
        if (_category == id) return;
        _category = id;
        _selectedToolId = null;
        BuildCategoryItems();
        BuildToolGrid();
        SetHint(DefaultHint);
    }

    /// <summary>单击选中工具：高亮磁贴并在顶部提示栏显示工具说明。</summary>
    private void SelectTool(ToolEntry tool)
    {
        _selectedToolId = tool.Id;
        PaintTiles();
        SetHint(tool.Description);
    }

    /// <summary>点击空白处取消选中，恢复默认提示。</summary>
    private void ResetSelection()
    {
        if (_selectedToolId == null) return;
        _selectedToolId = null;
        PaintTiles();
        SetHint(DefaultHint);
    }

    private void PaintTiles()
    {
        foreach (var pair in _tiles)
        {
            bool sel = _selectedToolId == pair.Key;
            pair.Value.tile.Background = sel ? Ui.BrPanelSoft : Brushes.Transparent;
            pair.Value.tile.BorderBrush = sel ? Ui.BrPrimary : Brushes.Transparent;
            pair.Value.label.Foreground = sel ? Ui.BrPrimaryStrong : Ui.BrText;
            pair.Value.label.FontWeight = sel ? FontWeights.SemiBold : FontWeights.Normal;
        }
    }

    private void PaintCategories()
    {
        foreach (var pair in _categoryItems)
        {
            bool sel = _category == pair.Key;
            pair.Value.Background = sel ? Ui.BrPanelSoft : Brushes.Transparent;
            if (pair.Value.Child is TextBlock tb)
            {
                tb.Foreground = sel ? Ui.BrText : Ui.BrMuted;
                tb.FontWeight = sel ? FontWeights.SemiBold : FontWeights.Normal;
            }
        }
    }

    private void SetHint(string text)
    {
        if (_hintText != null) _hintText.Text = L.T(text ?? "");
    }
}
