using System.Windows;
using System.Windows.Threading;

namespace MoeMediaPlayer;

public partial class MainWindow
{
    private sealed class ProbeInfo
    {
        public bool IsVideo;
        public long DurationMs;
        public string Meta = "";
        public string AudioMeta = "";
        public int SampleRate;
        public bool HasAudio;
    }

    private static ProbeInfo ParseProbe(System.Text.Json.Nodes.JsonNode meta, MediaItem item)
    {
        if (meta == null) return null;
        bool isVideo = J.B(meta, "isVideo", item.IsVideoGuess);
        long durationMs = J.L(meta, "durationMs", 0);
        var fmt = J.S(meta, "formatLongName");
        if (string.IsNullOrWhiteSpace(fmt)) fmt = J.S(meta, "formatName");
        var v = J.Obj(meta, "video");
        var a = J.Obj(meta, "audio");
        var parts = new List<string>();
        if (isVideo)
        {
            if (v != null && J.S(v, "label").Length > 0) parts.Add(J.S(v, "label"));
            if (a != null && J.S(a, "label").Length > 0) parts.Add("音频 " + J.S(a, "label"));
        }
        else
        {
            if (a != null && J.S(a, "label").Length > 0) parts.Add(J.S(a, "label"));
            if (fmt.Length > 0) parts.Add(fmt);
        }
        var metaText = parts.Count > 0 ? string.Join(" · ", parts) : "媒体文件";
        var audioLabel = a != null ? J.S(a, "label") : "";
        return new ProbeInfo
        {
            IsVideo = isVideo,
            DurationMs = durationMs,
            Meta = metaText,
            AudioMeta = string.IsNullOrEmpty(audioLabel) ? metaText : audioLabel + (fmt.Length > 0 ? " · " + fmt : ""),
            SampleRate = a != null ? (int)J.L(a, "sampleRate", 0) : 0,
            HasAudio = a != null,
        };
    }

    private async void PlayIndex(int idx, long startMs = 0, bool startPaused = false, bool? videoOverride = null)
    {
        if (idx < 0 || idx >= _playlist.Count) return;
        if (_engine == null || string.IsNullOrEmpty(_ffprobePath))
        {
            MediaDialogs.Warn(this, "没有找到 FFmpeg 组件（ffplay.exe / ffprobe.exe），无法播放媒体。");
            return;
        }
        var item = _playlist[idx];
        long token = ++_playToken;
        _currentIndex = idx;
        UpdatePlaylistSelection();
        _currentTitle = item.Name;
        _currentMeta = "正在探测媒体信息…";
        if (_audioTitle != null) _audioTitle.Text = item.Name;
        if (_audioMeta != null) _audioMeta.Text = "";
        if (_seekBar != null)
        {
            _seekBar.Maximum = 1;
            _seekBar.Value = 0;
        }
        if (_curTime != null) _curTime.Text = FormatTime(0);
        if (_durTime != null) _durTime.Text = FormatTime(0);
        _vizView?.SetTrack(item.Path);
        _winampView?.SetTrack(item.Path);
        _coverToken++;
        ClearCover();
        UpdateMiniPlayerState();
        try
        {
            if (!_probeCache.TryGetValue(item.Path, out var info))
            {
                var meta = await Task.Run(() => Core.Call("media.probe", new { path = item.Path, ffprobe = _ffprobePath }));
                info = ParseProbe(meta, item);
                if (info == null) throw new CoreException("probe", "无法获取媒体信息");
                _probeCache[item.Path] = info;
            }
            if (token != _playToken) return;

            bool guessChanged = item.IsVideoGuess != info.IsVideo;
            item.IsVideoGuess = info.IsVideo;
            _durationMs = info.DurationMs;
            _currentMeta = info.Meta;
            if (_audioMeta != null) _audioMeta.Text = info.AudioMeta;
            long resumeMs = Math.Clamp(startMs, 0, Math.Max(0, _durationMs));
            if (_seekBar != null)
            {
                _seekBar.Maximum = Math.Max(1, _durationMs);
                _seekBar.Value = Math.Min(_seekBar.Maximum, resumeMs);
            }
            if (_curTime != null) _curTime.Text = FormatTime(resumeMs);
            if (_durTime != null) _durTime.Text = FormatTime(_durationMs);

            _mediaIsVideo = info.IsVideo;
            _displayState = info.IsVideo ? "video" : "audio";
            _videoOverridden = info.IsVideo && (videoOverride ?? false);
            ApplyDisplayMode();
            LoadCoverForCurrent();

            _engine.Load(item.Path, _durationMs, info.IsVideo, info.SampleRate, info.HasAudio);
            if (_videoOverridden) _engine.SetVisualOnly(true);
            _engine.StartFrom(resumeMs);
            if (startPaused)
            {
                _engine.Pause();
                _timer.Stop();
            }
            else
            {
                _timer.Start();
            }
            UpdateTransportUi();
            UpdateVisualAnimations();
            if (guessChanged) UpdatePlaylistItemAppearance(idx);
        }
        catch (Exception ex)
        {
            if (token != _playToken) return;
            Diag.Log("probe failed: " + ex.Message);
            _currentMeta = "探测失败：" + ex.Message;
            MediaDialogs.Warn(this, "无法打开媒体：" + ex.Message);
        }
    }
}
