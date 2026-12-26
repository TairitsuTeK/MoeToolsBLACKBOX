using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;

namespace MoeMediaPlayer;

public partial class MainWindow : Window
{
    private const string AppTitle = "萌站播放器 · MoeMediaPlayer";
    private readonly string _ffplayPath;
    private readonly string _ffprobePath;
    private readonly PlayerEngine _engine;
    private MediaSurface _surface = new();
    private readonly DispatcherTimer _timer;
    private readonly string _initialPath;
    private LayoutMetrics _layout = Layouts.CompactMetrics;
    private string _playMode = PlayModes.Sequence;
    private string _visualStyle = VisualStyles.Cover;
    private readonly List<int> _shuffleHistory = new();
    private readonly Random _rng = new();
    private string _displayState = "empty";
    private bool _mediaIsVideo;
    private bool _videoOverridden;

    private readonly List<MediaItem> _playlist = new();
    private int _currentIndex = -1;
    private long _durationMs;
    private bool _seeking;
    private int _volume = 80;
    private bool _muted;
    private long _playToken;
    private long _coverToken;
    private string _coverPath;

    // 探测结果缓存与播放列表增量刷新（降低资源占用、提高响应速度）
    private readonly Dictionary<string, ProbeInfo> _probeCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<PlaylistRowRef> _listRows = new();
    private int _playlistVersion;
    private int _renderedPlaylistVersion = -1;

    private string _currentTitle = "还没有播放内容";
    private string _currentMeta = "打开一个视频或音频文件，支持 FFmpeg 全格式解码";
    private Border _emptyPanel;
    private Border _audioPanel;
    private TextBlock _audioTitle;
    private TextBlock _audioMeta;
    private MoeSeekBar _seekBar;
    private TextBlock _curTime;
    private TextBlock _durTime;
    private Button _playBtn;
    private Button _muteBtn;
    private Button _shuffleBtn;
    private Button _repeatBtn;
    private Button _styleBtn;
    private Slider _volumeSlider;
    private Popup _volumePopup;
    private Border _volumePopupBorder;
    private DispatcherTimer _volumeHideTimer;
    private Popup _morePopup;
    private long _moreLastClosedTick;
    private Grid _coverView;
    private Grid _discView;
    private Border _coverImage;
    private Border _coverFallback;
    private AudioVisualizerView _vizView;
    private WinampView _winampView;
    private StackPanel _listPanel;
    private TextBlock _listCount;
    private TextBlock _listEmpty;

    public MainWindow(string initialPath)
    {
        _initialPath = initialPath;
        _layout = Layouts.Get(Prefs.Layout);
        _playMode = PlayModes.Normalize(Prefs.PlayMode);
        _visualStyle = VisualStyles.Normalize(Prefs.VisualStyle);
        Title = AppTitle;
        MinWidth = _layout.MinWidth;
        MinHeight = _layout.MinHeight;
        // 按当前屏幕像素与 DPI 自适应，小屏幕 / 高 DPI 也能完整显示播放控制与播放列表
        FitWindowToScreen();
        WindowStyle = WindowStyle.None;
        AllowsTransparency = false;
        ResizeMode = ResizeMode.CanResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Background = Ui.BrBg;
        FontFamily = new FontFamily("Microsoft YaHei UI, Segoe UI");
        FontSize = Ui.Fs(13.5);

        // 解决界面字体模糊：布局取整到设备像素 + Display 字体格式化模式 + ClearType
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        TextOptions.SetTextRenderingMode(this, TextRenderingMode.ClearType);
        RenderOptions.SetClearTypeHint(this, ClearTypeHint.Enabled);
        try { Icon = BitmapFrame.Create(new Uri("pack://application:,,,/Assets/app.ico", UriKind.Absolute)); } catch { }
        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 0,
            ResizeBorderThickness = new Thickness(6),
            GlassFrameThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
            UseAeroCaptionButtons = false,
        });
        _ffplayPath = FfmpegLocator.Find("ffplay");
        _ffprobePath = FfmpegLocator.Find("ffprobe");
        if (!string.IsNullOrEmpty(_ffplayPath))
        {
            _engine = new PlayerEngine(_ffplayPath);
            _engine.PlaybackEnded += OnPlaybackEnded;
        }
        BuildShell();
        InitializePlaylist();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };
        _timer.Tick += (s, e) => TickPlayback();
        AllowDrop = true;
        DragOver += OnDragOver;
        Drop += OnDrop;
        PreviewKeyDown += OnKeyDown;
        Loaded += OnLoaded;
        Closing += (s, e) =>
        {
            _miniPlayer?.ForceClose();
            _engine?.Stop();
        };
        SourceInitialized += (s, e) =>
        {
            Win11.Apply(this, true);
            HookMaximize();
        };
    }

    private void BuildShell()
    {
        var shell = new Grid();
        shell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(_layout.TitleBarHeight) });
        shell.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        // 与 MoeSiteStudio 首页一致的水色渐变，铺满整个窗口（标题栏与内容无缝融合），并随深浅色主题变化
        var grad = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
        grad.GradientStops.Add(new GradientStop(Ui.BrBg.Color, 0));
        grad.GradientStops.Add(new GradientStop(Ui.BgGradMid, 0.45));
        grad.GradientStops.Add(new GradientStop(Ui.BgGradEnd, 1));
        shell.Children.Add(new Border { Background = grad });
        shell.Children.Add(BuildTitleBar());
        var root = BuildContent();
        Grid.SetRow(root, 1);
        shell.Children.Add(root);
        Content = shell;
    }
}
