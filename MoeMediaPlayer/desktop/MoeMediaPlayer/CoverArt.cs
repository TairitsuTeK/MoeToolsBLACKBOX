using System.IO;
using System.Windows.Media.Imaging;

namespace MoeMediaPlayer;

/// <summary>
/// 歌曲封面读取：优先音频标签内嵌封面（ID3v2 APIC、FLAC PICTURE、MP4 covr、OGG/Opus METADATA_BLOCK_PICTURE），
/// 其次同目录同名图片（与音频文件同名的 jpg / png 等），最后同目录通用封面图（cover / folder / front / album 等，
/// 忽略隐藏 / 系统文件，避免误用其它播放器缓存生成的过期图片）。无需额外 FFmpeg 可执行文件。
/// 结果在内存中缓存（最多 24 项，按媒体文件与封面文件的大小 / 修改时间校验，文件被替换后自动重新读取），
/// 没有封面时返回 null（由界面显示默认播放器封面）。读取在后台线程调用，不阻塞界面线程。
/// </summary>
public static class CoverArt
{
    private sealed class CacheEntry
    {
        public BitmapSource Image;
        public long Stamp;
    }

    private static readonly object Gate = new();
    private static readonly Dictionary<string, CacheEntry> Cache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly Queue<string> Order = new();

    public static BitmapSource Load(string mediaPath)
    {
        if (string.IsNullOrWhiteSpace(mediaPath)) return null;

        string folderImage = FindFolderImage(mediaPath);
        long stamp = ComputeStamp(mediaPath, folderImage);
        lock (Gate)
        {
            if (Cache.TryGetValue(mediaPath, out var cached) && cached.Stamp == stamp) return cached.Image;
        }

        BitmapSource result = null;
        try
        {
            // 1) 歌曲自身的内嵌封面（每首歌独立，切换歌曲时不会沿用同目录的其它图片）
            byte[] bytes = null;
            try { bytes = LoadEmbedded(mediaPath); } catch { }
            // 2) 同目录图片（同名图片优先于通用封面图，通用图已过滤隐藏 / 系统文件）
            if (bytes == null && folderImage != null) bytes = ReadImageFile(folderImage);
            if (bytes != null) result = Decode(bytes);
        }
        catch { }

        lock (Gate)
        {
            Cache[mediaPath] = new CacheEntry { Image = result, Stamp = stamp };
            if (!Order.Contains(mediaPath)) Order.Enqueue(mediaPath);
            while (Order.Count > 24)
            {
                var old = Order.Dequeue();
                Cache.Remove(old);
            }
        }
        return result;
    }

    /// <summary>计算缓存校验戳：媒体文件与解析到的目录封面图的大小 / 修改时间变化后自动失效。</summary>
    private static long ComputeStamp(string mediaPath, string folderImage)
    {
        long stamp = 17;
        try
        {
            var fi = new FileInfo(mediaPath);
            if (fi.Exists) stamp = unchecked(stamp * 31 + fi.Length) * 31 + fi.LastWriteTimeUtc.Ticks;
        }
        catch { }
        if (folderImage != null)
        {
            try
            {
                var fi = new FileInfo(folderImage);
                if (fi.Exists) stamp = unchecked(stamp * 31 + fi.Length) * 31 + fi.LastWriteTimeUtc.Ticks;
            }
            catch { }
        }
        return stamp;
    }

    private static BitmapSource Decode(byte[] data)
    {
        if (data == null || data.Length < 16) return null;
        try
        {
            using var ms = new MemoryStream(data);
            var bmp = new BitmapImage();
            bmp.BeginInit();
            bmp.CacheOption = BitmapCacheOption.OnLoad;
            bmp.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            bmp.DecodePixelWidth = 480;
            bmp.StreamSource = ms;
            bmp.EndInit();
            bmp.Freeze();
            return bmp;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>查找同目录图片：同名图片（歌曲专属）优先，其次通用封面图（忽略隐藏 / 系统属性文件）。</summary>
    private static string FindFolderImage(string mediaPath)
    {
        try
        {
            var dir = Path.GetDirectoryName(mediaPath);
            if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return null;
            var baseName = Path.GetFileNameWithoutExtension(mediaPath);

            foreach (var ext in new[] { ".jpg", ".jpeg", ".png", ".webp", ".bmp" })
            {
                var c = Path.Combine(dir, baseName + ext);
                if (IsUsableImage(c, allowHidden: true)) return c;
            }
            foreach (var name in new[] { "cover", "folder", "front", "album", "albumart", "AlbumArt", "AlbumArtSmall" })
            {
                foreach (var ext in new[] { ".jpg", ".jpeg", ".png" })
                {
                    var c = Path.Combine(dir, name + ext);
                    if (IsUsableImage(c, allowHidden: false)) return c;
                }
            }
        }
        catch { }
        return null;
    }

    private static bool IsUsableImage(string path, bool allowHidden)
    {
        try
        {
            var fi = new FileInfo(path);
            if (!fi.Exists) return false;
            if (fi.Length <= 32 || fi.Length >= 12 * 1024 * 1024) return false;
            if (!allowHidden && (fi.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) return false;
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static byte[] ReadImageFile(string path)
    {
        try
        {
            var fi = new FileInfo(path);
            if (!fi.Exists || fi.Length <= 32 || fi.Length >= 12 * 1024 * 1024) return null;
            return File.ReadAllBytes(path);
        }
        catch
        {
            return null;
        }
    }

    private static byte[] LoadEmbedded(string path)
    {
        var ext = Path.GetExtension(path).ToLowerInvariant();
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 64 * 1024, FileOptions.SequentialScan);
        if (fs.Length < 16) return null;

        if (ext is ".mp3" or ".wav" or ".aiff" or ".aif")
            return CoverArtTags.ReadId3(fs);
        if (ext == ".flac")
            return CoverArtTags.ReadFlac(fs);
        if (ext is ".m4a" or ".mp4" or ".m4v" or ".mov" or ".aac" or ".alac")
            return CoverArtTags.ReadMp4(fs);
        if (ext is ".ogg" or ".oga" or ".opus")
            return CoverArtTags.ReadOggPicture(fs);

        // 未知扩展名：按文件头识别
        var head = new byte[12];
        fs.Position = 0;
        if (fs.Read(head, 0, head.Length) < head.Length) return null;
        if (head[0] == 'I' && head[1] == 'D' && head[2] == '3') return CoverArtTags.ReadId3(fs);
        if (head[0] == 'f' && head[1] == 'L' && head[2] == 'a' && head[3] == 'C') return CoverArtTags.ReadFlac(fs);
        if (head[4] == 'f' && head[5] == 't' && head[6] == 'y' && head[7] == 'p') return CoverArtTags.ReadMp4(fs);
        return null;
    }
}
