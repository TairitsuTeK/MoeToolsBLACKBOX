using System.IO;
using System.Windows;
using Microsoft.Win32;

namespace MoeMediaPlayer;

public partial class MainWindow
{
    private sealed class MediaItem
    {
        public string Path = "";
        public string Name = "";
        public string Ext = "";
        public bool IsVideoGuess;
    }

    private static readonly HashSet<string> VideoExts = new(StringComparer.OrdinalIgnoreCase)
    {
        "mp4", "m4v", "mkv", "avi", "mov", "wmv", "flv", "webm", "mpg", "mpeg", "ts", "m2ts", "3gp", "ogv", "rmvb", "rm", "vob",
    };

    internal static string FormatTime(long ms)
    {
        if (ms < 0) ms = 0;
        var t = TimeSpan.FromMilliseconds(ms);
        // 与 2.png 的时间格式一致：0:00:00（始终包含小时位）
        return $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}";
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        Win11.Apply(this, true);
        if (_surface.HostHandle != IntPtr.Zero) _engine?.AttachHost(_surface.HostHandle);
        if (_engine == null || string.IsNullOrEmpty(_ffprobePath))
        {
            MediaDialogs.Warn(this, "没有找到 FFmpeg 组件（ffplay.exe / ffprobe.exe）。\n请确认程序目录下存在 ffmpeg\\bin\\ffplay.exe 与 ffprobe.exe，或设置环境变量 MOEMEDIA_FFMPEG 指向 FFmpeg 的 bin 目录。");
            return;
        }
        if (!string.IsNullOrWhiteSpace(_initialPath) && (File.Exists(_initialPath) || Directory.Exists(_initialPath)))
            AddPaths(new[] { _initialPath }, true);
    }

    private void OnDragOver(object sender, DragEventArgs e)
    {
        if (e.Data.GetDataPresent(DataFormats.FileDrop))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }
    }

    private void OnDrop(object sender, DragEventArgs e)
    {
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
        if (e.Data.GetData(DataFormats.FileDrop) is string[] paths) AddPaths(paths, true);
        e.Handled = true;
    }

    private void OpenFiles()
    {
        var dlg = new OpenFileDialog
        {
            Title = "打开媒体文件",
            Multiselect = true,
            Filter = "媒体文件|*.mp4;*.m4v;*.mkv;*.avi;*.mov;*.wmv;*.flv;*.webm;*.mpg;*.mpeg;*.ts;*.m2ts;*.3gp;*.ogv;*.rmvb;*.vob;*.mp3;*.wav;*.flac;*.aac;*.ogg;*.oga;*.m4a;*.wma;*.opus;*.ape;*.alac;*.aiff;*.ac3;*.dts;*.mka|视频文件|*.mp4;*.mkv;*.avi;*.mov;*.wmv;*.flv;*.webm;*.mpg;*.mpeg;*.ts;*.m4v;*.rmvb|音频文件|*.mp3;*.wav;*.flac;*.aac;*.ogg;*.m4a;*.wma;*.opus;*.ape;*.mka|所有文件|*.*",
        };
        if (dlg.ShowDialog(this) == true && dlg.FileNames.Length > 0) AddPaths(dlg.FileNames, true);
    }

    private void OpenFolder()
    {
        var dlg = new OpenFolderDialog { Title = "打开媒体文件夹" };
        if (dlg.ShowDialog(this) == true) AddPaths(new[] { dlg.FolderName }, true);
    }

    private void AddPaths(IEnumerable<string> paths, bool autoPlay)
    {
        int firstAdded = -1;
        int added = 0;
        foreach (var raw in paths)
        {
            if (string.IsNullOrWhiteSpace(raw)) continue;
            var path = raw.Trim().Trim('"');
            try
            {
                if (Directory.Exists(path))
                {
                    var res = Core.Call("media.listFolder", new { folder = path });
                    var items = J.Obj(res, "items") as System.Text.Json.Nodes.JsonArray;
                    if (items != null)
                    {
                        foreach (var node in items)
                        {
                            var p = J.S(node, "path");
                            if (string.IsNullOrEmpty(p)) continue;
                            if (AddSingle(p, J.S(node, "name"), J.S(node, "ext"), J.B(node, "isVideo", false)))
                            {
                                if (firstAdded < 0) firstAdded = _playlist.Count - 1;
                                added++;
                            }
                        }
                    }
                }
                else if (File.Exists(path))
                {
                    var ext = Path.GetExtension(path).TrimStart('.').ToLowerInvariant();
                    if (AddSingle(path, Path.GetFileName(path), ext, VideoExts.Contains(ext)))
                    {
                        if (firstAdded < 0) firstAdded = _playlist.Count - 1;
                        added++;
                    }
                }
            }
            catch (Exception ex)
            {
                Diag.Log("add path failed: " + ex.Message);
                MediaDialogs.Warn(this, "添加媒体失败：" + ex.Message);
            }
        }
        if (added == 0) return;
        RefreshPlaylist();
        if (autoPlay && firstAdded >= 0) PlayIndex(firstAdded);
    }

    private bool AddSingle(string path, string name, string ext, bool isVideo)
    {
        foreach (var it in _playlist)
            if (string.Equals(it.Path, path, StringComparison.OrdinalIgnoreCase)) return false;
        if (string.IsNullOrEmpty(name)) name = Path.GetFileName(path);
        if (string.IsNullOrEmpty(ext)) ext = Path.GetExtension(path).TrimStart('.');
        _playlist.Add(new MediaItem { Path = path, Name = name, Ext = ext.ToLowerInvariant(), IsVideoGuess = isVideo });
        _playlistVersion++;
        return true;
    }

    private void RemoveAt(int idx)
    {
        if (idx < 0 || idx >= _playlist.Count) return;
        bool wasCurrent = idx == _currentIndex;
        _playlist.RemoveAt(idx);
        _playlistVersion++;
        if (wasCurrent)
        {
            _engine?.Stop();
            _currentIndex = -1;
            ResetPlayerView();
        }
        else if (idx < _currentIndex) _currentIndex--;
        RefreshPlaylist();
    }

    private void ClearPlaylist()
    {
        _engine?.Stop();
        _playlist.Clear();
        _playlistVersion++;
        _currentIndex = -1;
        ResetPlayerView();
        RefreshPlaylist();
    }
}
