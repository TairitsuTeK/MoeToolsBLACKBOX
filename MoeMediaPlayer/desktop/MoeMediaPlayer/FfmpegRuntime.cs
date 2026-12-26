using System.Diagnostics;
using System.IO;
using System.IO.Compression;

namespace MoeMediaPlayer;

/// <summary>
/// FFmpeg 共享版运行库按需解压：发布包只携带压缩后的 ffmpeg-runtime.zip（约 85MB），
/// 首次启动时解压到 %LOCALAPPDATA%\MoeMediaPlayer\ffmpeg\bin，避免分发 300MB+ 的静态可执行文件。
/// </summary>
public static class FfmpegRuntime
{
    private const string RuntimeStamp = "ffmpeg-shared-gpl-v1";

    public static string Dir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MoeMediaPlayer", "ffmpeg");

    /// <summary>程序自身所在目录：单文件发布（IncludeAllContentForSelfExtract）时 AppContext.BaseDirectory 可能指向临时解包目录，因此优先使用 ProcessPath。</summary>
    public static string BaseDir
    {
        get
        {
            try
            {
                var exe = Environment.ProcessPath;
                if (!string.IsNullOrEmpty(exe))
                {
                    var dir = Path.GetDirectoryName(exe);
                    if (!string.IsNullOrEmpty(dir)) return dir;
                }
            }
            catch { }
            return AppContext.BaseDirectory;
        }
    }

    public static string ZipPath => Path.Combine(BaseDir, "ffmpeg-runtime.zip");

    public static void EnsureExtracted()
    {
        try
        {
            var zip = ZipPath;
            if (!File.Exists(zip)) return;
            var dir = Dir;
            var stamp = RuntimeStamp + ":" + new FileInfo(zip).Length;
            var marker = Path.Combine(dir, ".runtime-stamp");
            var ffplay = Path.Combine(dir, "bin", "ffplay.exe");
            var ffprobe = Path.Combine(dir, "bin", "ffprobe.exe");
            if (File.Exists(marker) && File.Exists(ffplay) && File.Exists(ffprobe) &&
                string.Equals(File.ReadAllText(marker).Trim(), stamp, StringComparison.Ordinal))
                return;

            var sw = Stopwatch.StartNew();
            var parent = Path.GetDirectoryName(dir) ?? Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            Directory.CreateDirectory(parent);
            var tmp = dir + ".tmp-" + Environment.ProcessId;
            if (Directory.Exists(tmp))
            {
                try { Directory.Delete(tmp, true); } catch { }
            }
            ZipFile.ExtractToDirectory(zip, tmp, true);
            if (Directory.Exists(dir))
            {
                try { Directory.Delete(dir, true); }
                catch (Exception ex) { Diag.Log("ffmpeg runtime old dir delete failed: " + ex.Message); }
            }
            Directory.Move(tmp, dir);
            File.WriteAllText(marker, stamp);
            Diag.Log($"ffmpeg runtime extracted in {sw.ElapsedMilliseconds}ms -> {dir}");
        }
        catch (Exception ex)
        {
            Diag.Log("ffmpeg runtime extract failed: " + ex.Message);
        }
    }
}
