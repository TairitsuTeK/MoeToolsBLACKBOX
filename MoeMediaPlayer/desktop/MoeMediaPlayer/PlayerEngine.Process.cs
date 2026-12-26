using System.Diagnostics;
using System.IO;

namespace MoeMediaPlayer;

public sealed partial class PlayerEngine
{
    private void StartProcess(long startMs, bool paused)
    {
        KillProcess();
        int token = ++_startToken;
        _accMs = Math.Max(0, startMs);
        _paused = paused;
        _ffplayHwnd = IntPtr.Zero;
        bool audioOnly = _audioOnly || _visualOnly;

        var psi = new ProcessStartInfo
        {
            FileName = _ffplay,
            UseShellExecute = false,
            CreateNoWindow = true,
            WorkingDirectory = Path.GetDirectoryName(_ffplay) ?? "",
        };
        psi.ArgumentList.Add("-autoexit");
        psi.ArgumentList.Add("-hide_banner");
        psi.ArgumentList.Add("-loglevel");
        psi.ArgumentList.Add("error");
        psi.ArgumentList.Add("-nostats");
        psi.ArgumentList.Add("-volume");
        psi.ArgumentList.Add((_muted ? 0 : _volume).ToString());
        if (Math.Abs(_speed - 1.0) > 0.0005)
        {
            if (!audioOnly)
            {
                psi.ArgumentList.Add("-vf");
                psi.ArgumentList.Add(BuildVideoFilter(_speed));
            }
            if (_hasAudio)
            {
                psi.ArgumentList.Add("-af");
                psi.ArgumentList.Add(BuildAudioFilter(_speed, _pitchWithSpeed, _sampleRate));
            }
        }
        if (startMs > 0)
        {
            psi.ArgumentList.Add("-ss");
            psi.ArgumentList.Add((startMs / 1000.0).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture));
        }
        if (audioOnly)
        {
            psi.ArgumentList.Add("-nodisp");
            if (!_audioOnly) psi.ArgumentList.Add("-vn");
        }
        else
        {
            var (w, h) = HostClientSize();
            psi.ArgumentList.Add("-window_title");
            psi.ArgumentList.Add("MoeMediaPlayerSurface");
            psi.ArgumentList.Add("-noborder");
            psi.ArgumentList.Add("-left");
            psi.ArgumentList.Add("-3200");
            psi.ArgumentList.Add("-top");
            psi.ArgumentList.Add("-3200");
            psi.ArgumentList.Add("-x");
            psi.ArgumentList.Add(Math.Max(320, w).ToString());
            psi.ArgumentList.Add("-y");
            psi.ArgumentList.Add(Math.Max(180, h).ToString());
        }
        psi.ArgumentList.Add("-i");
        psi.ArgumentList.Add(_path);

        Process proc;
        try
        {
            proc = Process.Start(psi);
        }
        catch (Exception ex)
        {
            Diag.Log("ffplay start failed: " + ex.Message);
            _hasStarted = false;
            PlaybackEnded?.Invoke();
            return;
        }
        if (proc == null) return;
        _process = proc;
        try
        {
            proc.EnableRaisingEvents = true;
            proc.Exited += (s, e) =>
            {
                if (!ReferenceEquals(_process, proc)) return;
                _process = null;
                _hasStarted = false;
                Diag.Log("ffplay exited");
                PlaybackEnded?.Invoke();
            };
        }
        catch { }

        if (!paused)
        {
            _sw.Restart();
            _paused = false;
        }
        else
        {
            _sw.Reset();
            _paused = true;
        }

        if (audioOnly)
        {
            if (paused) SuspendProcess(proc);
            return;
        }

        // 视频窗口在后台线程等待并嵌入，避免同步等待 ffplay 窗口（最多 3.5 秒）卡住界面线程
        Task.Run(() =>
        {
            var hwnd = WaitForWindow(proc, token, 3500);
            if (hwnd != IntPtr.Zero && token == _startToken && ReferenceEquals(_process, proc))
            {
                if (EmbedWindow(hwnd))
                {
                    _ffplayHwnd = hwnd;
                    FitToHost();
                }
                else
                {
                    Diag.Log("ffplay window embed failed");
                }
            }
            // 启动时处于暂停状态、或在窗口就绪前就按了暂停：等窗口嵌入后再挂起进程
            if (token == _startToken && ReferenceEquals(_process, proc) && _paused)
            {
                SuspendProcess(proc);
                _sw.Reset();
            }
        });
    }

    private void KillProcess()
    {
        var proc = _process;
        _process = null;
        _ffplayHwnd = IntPtr.Zero;
        if (proc == null) return;
        try
        {
            if (!proc.HasExited) proc.Kill(true);
        }
        catch { }
        try { proc.Dispose(); } catch { }
    }
}
