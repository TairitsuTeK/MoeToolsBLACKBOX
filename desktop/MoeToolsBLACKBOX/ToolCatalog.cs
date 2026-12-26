using System.IO;

namespace MoeToolsBLACKBOX;

/// <summary>Moe 系列工具条目：名称、说明、分类、图标资源、候选相对路径与解析后的程序路径。</summary>
public sealed class ToolEntry
{
    public string Id { get; init; }
    public string Name { get; init; }
    public string EnglishName { get; init; }
    public string Description { get; init; }
    public string CategoryId { get; init; }
    public string IconResource { get; init; }
    public string ExeName { get; init; }
    public string[] CandidateRelativePaths { get; init; }
    public string CustomPath { get; set; }
    public string ResolvedPath { get; set; }
    public bool Found => !string.IsNullOrEmpty(ResolvedPath) && File.Exists(ResolvedPath);
}

/// <summary>Moe 工具目录：定位 tools 文件夹下的两个程序 exe（启动见 ToolCatalog.Launch.cs）。</summary>
public static partial class ToolCatalog
{
    public const string SiteStudioId = "MoeSiteStudio";
    public const string MediaPlayerId = "MoeMediaPlayer";

    /// <summary>当前 Moe 系列包含的全部工具（自定义路径来自本机设置）。</summary>
    public static List<ToolEntry> Create()
    {
        var list = new List<ToolEntry>
        {
            new ToolEntry
            {
                Id = SiteStudioId,
                Name = "萌站工坊",
                EnglishName = "MoeSiteStudio",
                Description = "萌站工坊 MoeSiteStudio：个人网站制造器（块编辑 / 代码编辑 / 一键导出）",
                CategoryId = "site",
                IconResource = "moe-site-studio.ico",
                ExeName = "MoeSiteStudio.exe",
                CustomPath = Prefs.SiteStudioPath,
                CandidateRelativePaths = new[] { @"tools\MoeSiteStudio.exe", @"release\tools\MoeSiteStudio.exe" },
            },
            new ToolEntry
            {
                Id = MediaPlayerId,
                Name = "萌站播放器",
                EnglishName = "MoeMediaPlayer",
                Description = "萌站播放器 MoeMediaPlayer：水色系本地媒体播放器（FFmpeg 全格式解码）",
                CategoryId = "media",
                IconResource = "moe-media-player.ico",
                ExeName = "MoeMediaPlayer.exe",
                CustomPath = Prefs.MediaPlayerPath,
                CandidateRelativePaths = new[] { @"tools\MoeMediaPlayer.exe", @"release\tools\MoeMediaPlayer.exe" },
            },
        };
        foreach (var t in list) t.ResolvedPath = Resolve(t);
        return list;
    }

    /// <summary>工具箱自身 exe 所在目录（单文件发布时 AppContext.BaseDirectory 可能指向解压目录，Environment.ProcessPath 才是真实 exe 路径）。</summary>
    private static string AppRoot()
    {
        try
        {
            var p = Environment.ProcessPath;
            if (!string.IsNullOrEmpty(p))
            {
                var d = Path.GetDirectoryName(p);
                if (!string.IsNullOrEmpty(d)) return d;
            }
        }
        catch { }
        return AppContext.BaseDirectory;
    }

    /// <summary>
    /// 解析工具的程序路径：优先用户自定义路径；否则从工具箱 exe 所在目录逐级向上，
    /// 查找工具箱子目录 tools 里的对应 exe（发布目录即 &lt;release&gt;\tools\...，开发运行时向上找到 &lt;root&gt;\release\tools\...）。
    /// </summary>
    public static string Resolve(ToolEntry tool)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(tool.CustomPath) && File.Exists(tool.CustomPath)) return Path.GetFullPath(tool.CustomPath);
            var dir = AppRoot();
            for (int depth = 0; depth <= 8; depth++)
            {
                if (string.IsNullOrEmpty(dir)) break;
                foreach (var rel in tool.CandidateRelativePaths)
                {
                    try
                    {
                        var p = Path.GetFullPath(Path.Combine(dir, rel));
                        if (File.Exists(p)) return p;
                    }
                    catch { }
                }
                var parent = Directory.GetParent(dir);
                if (parent == null) break;
                dir = parent.FullName;
            }
        }
        catch (Exception ex)
        {
            Diag.Log("resolve failed for " + tool.Id + ": " + ex.Message);
        }
        return null;
    }

    /// <summary>工具程序 exe 的预期位置：工具箱子目录 tools 下（用于定位对话框初始目录）。</summary>
    public static string DefaultHintPath(ToolEntry tool)
    {
        try { return Path.GetFullPath(Path.Combine(AppRoot(), "tools", tool.ExeName)); }
        catch { return @"tools\" + tool.ExeName; }
    }
}
