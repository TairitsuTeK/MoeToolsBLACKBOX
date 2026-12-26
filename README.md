# MoeTools BLACKBOX · 萌站工具箱

Moe 系列桌面软件合集（.NET 10 WPF + Rust 核心 + FFmpeg），本仓库包含三个项目：

| 目录 | 项目 | 说明 |
| --- | --- | --- |
| `desktop\MoeToolsBLACKBOX\` | **MoeTools BLACKBOX**（本工具箱） | 极简启动器：只显示软件图标，双击启动对应程序 |
| `MoeMediaPlayer\` | 萌站播放器 MoeMediaPlayer | 简洁水色系本地媒体播放器（FFmpeg 全格式解码、封面 / 唱片 / 极光声环 / 经典频谱） |
| `Personal Website Builder\` | 萌站工坊 MoeSiteStudio | 个人网站制造器（块编辑器、代码编辑、主题特效与一键导出） |

## 工具箱（MoeTools BLACKBOX）

- **界面布局**：参考图吧工具箱的经典布局 —— 左侧分类栏（顶部「MoeTools BLACKBOX」标题、分类列表：全部工具 / 网站工具 / 媒体工具、底部 `Version : 1.0.0`），右侧顶部提示栏（提示文字 + 最小化 / 关闭按钮）与工具图标网格（图标 + 名称）；窗口可拖动，无边框 + Win11 原生 DWM 圆角与动画。
- **风格**：不照搬示例风格，完全沿用 Moe 系列 BLACKBOX 深色水色系（同款渐变背景、水色系画刷 / 圆角高亮 / 悬停动画，纯 C# 代码构建 WPF 控件，无 XAML / 网页界面）。
- **交互**：
  - 单击图标磁贴 → 选中高亮，并在顶部提示栏显示该工具的说明（默认提示：`提示：单击选择工具可查看工具说明，双击可启动工具。`）；点击空白处取消选中；
  - 双击图标磁贴 → 启动对应软件（选中后按 `Enter` / `空格` 也可启动）；
  - 左侧分类列表可过滤显示：全部工具 / 网站工具（MoeSiteStudio）/ 媒体工具（MoeMediaPlayer）。
- **自动查找**：在工具箱 exe 同目录的 `tools\` 文件夹里查找对应 exe（发布布局：`release\MoeToolsBLACKBOX.exe` + `release\tools\MoeSiteStudio.exe`、`release\tools\MoeMediaPlayer.exe`）；开发运行时从 exe 目录逐级向上查找 `release\tools\`。
- **找不到程序时**：双击图标会弹出文件选择框定位对应 exe（必须是 `MoeSiteStudio.exe` / `MoeMediaPlayer.exe`），路径保存到 `%LOCALAPPDATA%\MoeToolsBLACKBOX\prefs.json`；诊断日志位于 `%LOCALAPPDATA%\MoeToolsBLACKBOX\app.log`。

## 发布目录结构

编译组装完成后，`release\` 目录（已被 `.gitignore` 忽略，不入库）内容如下：

```
MoeToolsBLACKBOX\
├─ release\
│  ├─ MoeToolsBLACKBOX.exe        # 工具箱（.NET 10 WPF 自包含单文件）
│  └─ tools\                      # 两个子项目程序（工具箱自动在此查找）
│     ├─ MoeSiteStudio.exe        # 萌站工坊
│     ├─ MoeMediaPlayer.exe       # 萌站播放器
│     ├─ media_core.dll           # 萌站播放器 Rust 媒体核心
│     ├─ ffmpeg-runtime.zip       # FFmpeg 共享版运行库（首次启动解压到本机用户目录）
│     └─ ffmpeg\LICENSE.txt       # FFmpeg GPL 许可证
├─ desktop\MoeToolsBLACKBOX\      # 工具箱源码（.NET 10 WPF）
├─ scripts\generate_app_icon.ps1  # 生成工具箱应用图标 Assets\app.ico
├─ MoeMediaPlayer\                # 萌站播放器（源码 + 构建脚本，构建见其 README.md）
└─ Personal Website Builder\      # 萌站工坊 MoeSiteStudio（构建见其 README.md）
```

## 构建工具箱

环境：.NET 10 SDK（Windows）、Windows 10/11 x64。

```powershell
cd desktop\MoeToolsBLACKBOX
dotnet run -c Release

# 发布单文件到仓库根目录 release\
dotnet publish -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true `
  -p:IncludeNativeLibrariesForSelfExtract=true -p:IncludeAllContentForSelfExtract=true `
  -p:EnableCompressionInSingleFile=true -p:DebugType=none -o ..\..\release
```

然后把两个子项目的发布产物复制到 `release\tools\`：

- `MoeMediaPlayer\release\` 中的 `MoeMediaPlayer.exe`、`media_core.dll`、`ffmpeg-runtime.zip`、`ffmpeg\LICENSE.txt`；
- `Personal Website Builder\release\` 中的 `MoeSiteStudio.exe`。

## 说明

- 工具箱本身只负责显示图标与启动程序，不修改其它软件；两个程序各自独立运行。
- 图标副本仅用于图标显示（来源于对应工程 `desktop\...\Assets\app.ico`）；重新生成工具箱图标：`powershell -ExecutionPolicy Bypass -File scripts\generate_app_icon.ps1`。
- `runtime\ffmpeg-runtime.zip`（约 85 MB）与各处 `release\` / `bin\` / `obj\` / `target\` 均已被 `.gitignore` 忽略。
