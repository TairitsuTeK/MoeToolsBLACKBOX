# 萌站播放器 · MoeMediaPlayer

> 与「萌站工坊 MoeSiteStudio」同一套水色系界面风格与架构的简洁本地媒体播放器。 🎵

- **界面**：纯 C# 代码构建的 WPF 原生控件（水色系渐变背景、圆角卡片、柔和阴影、现代化无边框标题栏与 Win11 原生窗口动画），不使用 XAML / 网页界面。
- **更小更紧凑**：
  - 默认采用「紧凑」排版预设：窗口默认 `960 × 620`（最小 `760 × 480`），精简卡片留白、播放列表宽度与小尺寸控件，并隐藏次要说明文字；
  - 设置页可切换 **紧凑 / 标准 / 宽松** 三种排版预设（分别对应不同窗口尺寸、留白、列表宽度与整体字号）；
  - FFmpeg 改为共享版运行库并压缩为 `ffmpeg-runtime.zip`（约 85 MB），首次启动自动解压到本机用户目录，取代原先两个 170 MB 级的静态可执行文件；发布目录由约 410 MB 缩减到约 150 MB。
- **播放控制栏（按照 `2.png` 设计）**：
  - 固定深色圆角控制面板（`#232736`）：上方一行是「当前时间 `0:00:00` + 细长圆角进度条（灰色圆形滑块）+ 总时长」，下方是居中的「随机 / 上一项 / 圆形播放键 / 下一项 / 单曲循环」以及右侧「音量（悬停弹出音量条）/ 悬浮窗 / 更多」（控制栏不再显示文件名与媒体参数，曲目名仍在播放列表 / 悬浮窗中显示）；
  - 播放顺序改由控制栏左侧的随机按钮与右侧的单曲循环按钮一键切换（不再在设置页中重复提供）；播放倍速滑条与「同步提高音调」复选框收纳在右下角「…」弹出面板中（同时包含停止播放 / 播放样式 / 打开文件 / 设置）。
- **悬浮窗播放（音量右侧的 PiP 图标按钮）**：
  - 点击后隐藏主窗口并显示置顶迷你悬浮播放窗：显示当前歌曲标题 / 元数据、当前时间 + 可拖动进度条 + 总时长、随机 / 上一项 / 圆形播放键 / 下一项 / 单曲循环；
  - 悬浮窗可拖动移动；顶部「展开」按钮（或双击标题区 / 关闭按钮 / Alt+F4）可展开回主窗口并恢复原来的窗口位置与最大化状态。
- **播放区域样式（右键播放界面或通过「…」→「播放样式…」选择）**：
  - **歌曲封面**：优先读取音频标签内嵌封面（ID3v2 APIC、FLAC PICTURE、MP4 covr、OGG/Opus METADATA_BLOCK_PICTURE），其次同目录同名图片与通用封面图（cover / folder / front / album 等，忽略隐藏 / 系统文件）；切换歌曲会立即清除上一首封面，没有封面时显示默认播放器封面（水色渐变 + 唱片纹路 + 音符徽标 +「暂无封面」）；
  - **水色唱片**：渐变唱片封面样式；
  - **现代音频可视化（极光声环）**：深色玻璃质感面板中央是环形渐变频谱柱（沿圆周径向排布，外端明亮青白 → 青蓝 → 内端靛紫渐变，向外主柱 + 向内淡色镜像短柱，带峰值帽与柱尖光点）、连接柱顶的环形能量轮廓线、中心呼吸光球与脉冲细环，以及两条水平实时声波曲线（保持横向波形，不随柱状图变环形）（不显示进度条，统一渐变无已播放 / 未播放明暗区分）；通过 WASAPI Loopback 实时捕获系统播放输出的 PCM 并做 Hann 窗 + 基 2 FFT，64 段对数频段（40Hz–16kHz）能量实时驱动频谱柱，并按 √f 做频率倾斜补偿（约 +3dB/倍频程）均衡低频与高频的柱高起伏，再加入逐频段自适应电平（AGC）与对比混合，使柱状图大幅快速摆动；光晕随低音脉动，背景声波曲线由实时频谱包络驱动并高速流动；静音 / 无声时快速回落；仅在可见且正在播放时以约 50fps（约 20ms 频谱更新）刷新，暂停 / 切换样式后自动停止定时器并释放音频捕获；无法捕获系统音频时自动回退为模拟律动；
  - **经典频谱（Winamp 风格）**：黑底 + 绿 / 黄 / 红分段频谱柱 + 白色峰值帽，与「现代音频可视化」共用同一实时频谱分析器（同样支持模拟回退），仅在可见且正在播放时刷新，暂停 / 切换样式后自动停止定时器；
  - 视频播放时也可选择上述可视化样式：引擎会以 `-vn -nodisp` 仅解码音频（节省视频解码开销），并可在右键菜单中切回「视频画面」。
- **设置页面（⚙ 设置 / `Ctrl+,`）**：
  - **颜色主题**：☀ 浅色模式 / 🌙 深色模式实时切换（重建主题画刷与界面，不丢失当前播放列表与播放进度）；
  - **样式排版预设**：紧凑 / 标准 / 宽松；
  - 设置仅保存在本机 `%LOCALAPPDATA%\MoeMediaPlayer\prefs.json`。
- **架构**：`.NET 10 WPF 前端 + Rust 核心 DLL（media_core.dll） + 随程序发布的 FFmpeg 共享运行库（ffplay / ffprobe）`。
  - Rust 核心通过 C ABI `media_call(method, payload)` 提供媒体探测、文件夹扫描与格式能力信息（探测结果全部由 ffprobe 解析为统一 JSON）。
  - 前端通过 FFI 调用 `media.probe` / `media.listFolder` / `media.formats` / `media.ping`。
  - 播放解码交给 FFmpeg 的 `ffplay`，因此**几乎所有常见与冷门音视频格式**都能播放（见下方支持列表）。
- **播放能力**：
  - 视频：MP4 / M4V / MKV / AVI / MOV / WMV / FLV / WEBM / MPG / MPEG / TS / M2TS / 3GP / OGV / RMVB / RM / VOB
  - 音频：MP3 / WAV / FLAC / AAC / OGG / OGA / M4A / WMA / OPUS / APE / ALAC / AIFF / AC3 / DTS / MKA / AMR
  - 视频通过把 ffplay 的原生窗口嵌入 WPF 的 `MediaSurface`（HwndHost）显示，支持任意比例画面缩放；等待并嵌入 ffplay 窗口的过程在后台线程完成，启动播放时不再阻塞界面；
  - 音频模式支持歌曲封面 / 水色唱片 / 现代音频可视化 / 经典频谱四种播放样式；支持播放 / 暂停、停止、上一项 / 下一项、进度拖动、音量与静音；支持悬浮窗（迷你播放器）模式，悬浮窗内可播放控制、拖动进度并展开回主窗口；
  - **播放顺序**：
    - `列表顺序`：播完自动播放下一项，到列表末尾停止；
    - `随机播放`：随机选取下一首（避免与当前曲目重复），上一项可回到随机历史中的上一首；
    - `单曲循环`：当前曲目播完后从头重播；
    - 手动点击上一项 / 下一项时，随机模式按随机历史 / 随机取曲，其余模式按列表顺序切换。
  - **播放倍速**：位于右下角「…」弹出面板中，使用滑动条调节，范围 `0.5× – 2.0×`、分度值 `0.1×`（音频与视频同步变速，进度条按倍速推进），右上角实时显示当前倍速与状态说明；下方可勾选「**同步提高音调**」——不勾选时保持原音调（`atempo`），勾选后音调随倍速同步升降（加速升高、减速降低，`asetrate + aresample`）；
  - 支持打开文件（可多选）、打开文件夹（自动扫描音视频）、拖拽文件 / 文件夹到窗口、命令行传入文件或文件夹路径、播放列表（点击切换 / 移除 / 清空 / 自动连播下一项）；
  - 快捷键：`空格` 播放/暂停、`← / →` 快退 / 快进 5 秒、`↑ / ↓` 音量、`M` 静音、`Ctrl+O` 打开文件、`Ctrl+,` 打开设置。
- **界面布局**：顶部标题栏与内容融合（无水色分隔线）；左上是品牌与「打开文件夹 / 打开文件 / ⚙ 设置」；中间是视频 / 音频展示区 + 2.png 风格深色播放控制栏（进度条 + 圆形播放键 / 随机 / 单曲循环 / 音量 / 悬浮窗 / 更多，倍速与同步提高音调位于「…」弹出面板）；右侧是播放列表；状态与错误提示、设置页面均使用同款圆角现代化弹窗（整窗实心卡片，无透明外围边框）。
- **清晰文字与原生窗口体验**：主窗口与弹窗启用设备像素布局取整、`TextFormattingMode=Display` 与 ClearType，并把字号统一取整；移除会降低清晰度与性能的 `DropShadowEffect` 与按钮缩放动画；`Win11.Apply` 在窗口显示前把无边框窗口还原为带 `WS_CAPTION` / `WS_THICKFRAME` / 最小化 / 最大化框的普通 Overlapped 窗口（非客户区仍由 `WindowChrome` 隐藏），从而启用 Windows 11 DWM 原生打开 / 关闭 / 最小化 / 最大化动画与圆角。
- **响应速度与资源占用**：媒体探测结果按路径缓存；播放列表切换仅更新选中态（不再整表重建）；封面解析异步进行并缓存（最多 24 张、宽度 480 解码，按文件时间戳校验、封面被替换后自动刷新）；进度条与音频可视化自绘；实时频谱在独立后台线程分析（2048 点 FFT，约 20ms 更新一次），频谱与可视化定时器仅在可见且播放时运行，暂停 / 切走样式立即释放音频捕获；暂停时停止播放进度定时器；移除全部界面阴影特效。

## 目录结构

```
MoeMediaPlayer/
├─ README.md
├─ .gitignore
├─ runtime/
│  ├─ ffmpeg-runtime.zip       # FFmpeg GPL 共享版运行库（bin/ 下的 ffplay、ffprobe 与 DLL）+ LICENSE，约 85MB
│  └─ ffmpeg-LICENSE.txt       # 随发布目录附带的 FFmpeg 许可证
├─ src-tauri/
│  ├─ Cargo.toml               # Rust workspace
│  └─ core/
│     ├─ Cargo.toml            # media-core（rlib + cdylib → media_core.dll）
│     └─ src/lib.rs            # FFI + media.probe / media.listFolder / media.formats / media.ping + 测试
└─ desktop/
   └─ MoeMediaPlayer/
      ├─ MoeMediaPlayer.csproj
      ├─ App.cs                # 启动、读取偏好、解压 FFmpeg 运行库、主题样式、全局异常
      ├─ Core.cs               # media_core.dll P/Invoke + FFmpeg 路径查找
      ├─ FfmpegRuntime.cs      # ffmpeg-runtime.zip 首次启动校验与解压到本机用户目录
      ├─ Prefs.cs              # 本机设置：深浅色 / 播放顺序 / 排版预设 / 播放样式（prefs.json）
      ├─ LayoutPresets.cs      # 紧凑 / 标准 / 宽松三种排版尺寸指标
      ├─ PlaybackModes.cs      # 列表顺序 / 随机播放 / 单曲循环
      ├─ SettingsDialog.cs     # 播放器设置页面（ModernWindow；仅主题与排版预设）
      ├─ MainWindow*.cs        # 窗口外壳 / 布局 / 2.png 风格播放控制栏 / 播放模式 / 倍速与音调 / 播放列表 / 设置与主题重建 / 引擎交互 / 可视化样式菜单 / 悬浮窗切换
      ├─ MainWindow.Floating.cs# 悬浮窗模式进入 / 展开回主窗口 / 状态同步
      ├─ MiniPlayerWindow*.cs  # 置顶迷你悬浮播放窗（信息 / 进度 / 控制 / 展开按钮）
      ├─ PlaybackBar*.cs       # 2.png 深色播放栏配色、图标按钮、圆形播放键、深色滑块 / 复选框模板
      ├─ MoeSeekBar.cs         # 自绘进度条（细轨道 + 灰色圆形滑块 + 拖动事件）
      ├─ VisualStyles.cs       # 播放样式常量与命名
      ├─ AudioVisualizerView.cs# 现代音频可视化样式（极光声环：环形渐变频谱 + 能量轮廓线 + 水平实时声波曲线 + 中心光球，含模拟回退）
      ├─ AudioSpectrumAnalyzer.cs # 实时频谱分析（WASAPI Loopback 捕获输出 PCM + Hann 窗基 2 FFT + √f 频率倾斜补偿 + 自适应电平 AGC → 64 段能量）
      ├─ WinampView.cs         # 经典 Winamp 风格频谱效果图
      ├─ CoverArt*.cs          # 歌曲封面读取（内嵌封面优先 + 同名 / 目录图片 + 时间戳校验缓存）
      ├─ PlayerEngine*.cs      # ffplay 进程管理、后台窗口嵌入、暂停/继续、seek、音量、倍速与变调滤镜、仅音频可视化模式
      ├─ MediaSurface.cs       # HwndHost 视频宿主
      ├─ MediaDialogs.cs       # 现代化提示弹窗
      ├─ ModernWindow.cs       # 统一无边框实心弹窗底座（无 AllowsTransparency，DWM 圆角 / 阴影 / 原生动画）
      ├─ Ui*.cs / L*.cs        # 与 MoeSiteStudio 一致的水色系控件工厂与多语言（复用同款主题）
      └─ Win11.cs              # Win11 DWM 圆角 / 深色 / 原生动画适配（WS_CAPTION + DWM transitions）
```

## 构建与运行

环境：.NET 10 SDK（Windows）、Rust stable（`x86_64-pc-windows-gnu` 或 gnu 目标）、Windows 10/11。

```powershell
# 1) 构建 Rust 核心（输出 src-tauri/target/release/media_core.dll）
cd src-tauri/core
cargo test
cargo build --release --lib

# 2) 构建 / 运行 WPF 前端（ffmpeg-runtime.zip 会复制到输出目录，首次启动自动解压运行库）
cd ../../desktop/MoeMediaPlayer
dotnet run -c Release

# 或发布单文件（media_core.dll、ffmpeg-runtime.zip、ffmpeg\LICENSE.txt 会复制到输出目录）
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true -p:IncludeAllContentForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=none -o ../../release
```

> FFmpeg 运行库说明：`runtime/ffmpeg-runtime.zip` 内含 FFmpeg 共享版的 `bin/ffplay.exe`、`bin/ffprobe.exe`、各 `*.dll` 与 `LICENSE.txt`。发布目录只需保留 `MoeMediaPlayer.exe`、`media_core.dll`、`ffmpeg-runtime.zip` 与 `ffmpeg\LICENSE.txt`；首次启动会把运行库解压到 `%LOCALAPPDATA%\MoeMediaPlayer\ffmpeg`，之后直接复用（解压耗时小于 1 秒，并写入诊断日志）。
>
> FFmpeg 路径查找顺序：环境变量 `MOEMEDIA_FFMPEG` → 程序目录 `ffmpeg\bin` / 程序目录 → `%LOCALAPPDATA%\MoeMediaPlayer\ffmpeg\bin`（自动解压目录） → 开发目录 `runtime\ffmpeg` → `D:\Code\ffmpeg-master-latest-win64-gpl\bin` → `C:\ffmpeg\bin` → `PATH`。

## 说明

- 媒体播放由 FFmpeg 完成，支持各种解码方式（软解 / 容器解析 / 音轨 / 多格式字幕等由 ffplay 自身处理）。
- 暂停 / 继续使用挂起 ffplay 进程实现；进度与音量通过带 `-ss` / `-volume` 参数重启 ffplay 精确生效。
- 播放倍速通过 ffplay 音频滤镜 `-af` 实现：不勾选「同步提高音调」时使用 `atempo=倍速`（保持原音调），勾选时使用 `asetrate=采样率*倍速,aresample=采样率`（音调随倍速同步升降）；视频文件同时使用 `-vf setpts=PTS/倍速` 使画面与音频保持同步。切换倍速会按当前媒体位置与暂停状态重启 ffplay，进度计时按倍速推进。
- 切换深浅色主题或排版预设时，会重建界面与样式并重新探测当前曲目、从原进度与暂停状态恢复 ffplay；播放列表保持不变。播放顺序切换即时生效。
- 播放器设置保存在 `%LOCALAPPDATA%\MoeMediaPlayer\prefs.json`（`dark`、`playMode`、`layout`、`visualStyle`）；FFmpeg 运行库位于 `%LOCALAPPDATA%\MoeMediaPlayer\ffmpeg`；诊断日志位于 `%LOCALAPPDATA%\MoeMediaPlayer\app.log`。
- FFmpeg 以 GPL 许可分发（见 `runtime/ffmpeg-LICENSE.txt` 与 `runtime/ffmpeg-runtime.zip` 内的 `LICENSE.txt`），本程序仅作为本地播放器调用其命令行工具。

