using System.Runtime.InteropServices;

namespace MoeMediaPlayer;

/// <summary>
/// 实时音频频谱分析：通过 WASAPI Loopback 捕获系统实际播放输出的 PCM（与 ffplay 播放的声音同步），
/// 在独立后台线程中做 Hann 加窗 + 基 2 FFT，把 40Hz–16kHz 按对数分为 64 个频段能量（0–1）。
/// 仅在可视化控件可见且播放时由控件 Acquire / Release，停止后释放音频设备与线程；
/// 若捕获不可用（没有音频输出设备等），TryRead 返回 false，控件自动回退到模拟律动。
/// </summary>
public sealed class AudioSpectrumAnalyzer
{
    public const int BandCount = 64;
    private const int FftSize = 2048;
    private const int RingSize = 16384;
    private const int RingMask = RingSize - 1;

    public static AudioSpectrumAnalyzer Shared { get; } = new();

    // ---------------- WASAPI COM 互操作 ----------------

    [ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")]
    private class MMDeviceEnumeratorComObject { }

    [ComImport, Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDeviceEnumerator
    {
        [PreserveSig] int EnumAudioEndpoints(int dataFlow, int stateMask, out IntPtr devices);
        [PreserveSig] int GetDefaultAudioEndpoint(int dataFlow, int role, out IMMDevice endpoint);
        [PreserveSig] int GetDevice([MarshalAs(UnmanagedType.LPWStr)] string id, out IMMDevice device);
        [PreserveSig] int RegisterEndpointNotificationCallback(IntPtr client);
        [PreserveSig] int UnregisterEndpointNotificationCallback(IntPtr client);
    }

    [ComImport, Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMMDevice
    {
        [PreserveSig] int Activate(ref Guid iid, int clsCtx, IntPtr activationParams, [MarshalAs(UnmanagedType.IUnknown)] out object iface);
        [PreserveSig] int OpenPropertyStore(int access, out IntPtr store);
        [PreserveSig] int GetId([MarshalAs(UnmanagedType.LPWStr)] out string id);
        [PreserveSig] int GetState(out int state);
    }

    [ComImport, Guid("1CB9AD4C-DBFA-4C32-B178-C2F568A703B2"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioClient
    {
        [PreserveSig] int Initialize(int shareMode, uint streamFlags, long bufferDuration, long periodicity, IntPtr format, IntPtr audioSessionGuid);
        [PreserveSig] int GetBufferSize(out uint frames);
        [PreserveSig] int GetStreamLatency(out long latency);
        [PreserveSig] int GetCurrentPadding(out uint padding);
        [PreserveSig] int IsFormatSupported(int shareMode, IntPtr format, out IntPtr closestMatch);
        [PreserveSig] int GetMixFormat(out IntPtr deviceFormat);
        [PreserveSig] int GetDevicePeriod(out long defaultPeriod, out long minimumPeriod);
        [PreserveSig] int Start();
        [PreserveSig] int Stop();
        [PreserveSig] int Reset();
        [PreserveSig] int SetEventHandle(IntPtr handle);
        [PreserveSig] int GetService(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object service);
    }

    [ComImport, Guid("C8ADBD64-E71E-48A0-A4DE-185C395CD317"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IAudioCaptureClient
    {
        [PreserveSig] int GetBuffer(out IntPtr data, out uint frames, out uint flags, out ulong devicePosition, out ulong qpcPosition);
        [PreserveSig] int ReleaseBuffer(uint frames);
        [PreserveSig] int GetNextPacketSize(out uint frames);
    }

    [DllImport("ole32.dll")]
    private static extern int CoInitializeEx(IntPtr reserved, int coInit);

    [DllImport("ole32.dll")]
    private static extern void CoUninitialize();

    // ---------------- 生命周期与对外接口 ----------------

    private readonly object _lifecycleGate = new();
    private readonly object _publishGate = new();
    private int _refs;
    private Thread _thread;
    private volatile bool _stopRequest;
    private volatile bool _running;

    // 发布快照（后台线程写入，UI 线程 TryRead 读取）
    private readonly float[] _published = new float[BandCount];
    private float _publishedEnergy;
    private float _publishedBass;

    // 以下分析状态仅由捕获线程访问
    private readonly float[] _ring = new float[RingSize];
    private int _ringWrite;
    private int _ringCount;
    private readonly float[] _window;
    private readonly double _windowSum;
    private readonly float[] _re = new float[FftSize];
    private readonly float[] _im = new float[FftSize];
    private readonly double[] _bands = new double[BandCount];
    private readonly int[] _bandLo = new int[BandCount];
    private readonly int[] _bandHi = new int[BandCount];
    private readonly double[] _bandGain = new double[BandCount];
    private readonly double[] _bandRef = new double[BandCount];
    private int _sampleRate = 48000;
    private double _ampScale;
    private double _energy;
    private double _bass;

    private AudioSpectrumAnalyzer()
    {
        _window = new float[FftSize];
        double sum = 0;
        for (int i = 0; i < FftSize; i++)
        {
            // Hann 窗
            double w = 0.5 - 0.5 * Math.Cos(2.0 * Math.PI * i / (FftSize - 1));
            _window[i] = (float)w;
            sum += w;
        }
        _windowSum = sum;
        _ampScale = 2.0 / sum; // 单边幅度归一化：幅度 = 2 * |X| / Σw（|X| 取频段 RMS）
    }

    /// <summary>开始使用频谱数据（引用计数）：首次调用时启动后台捕获线程。</summary>
    public void Acquire()
    {
        lock (_lifecycleGate)
        {
            _refs++;
            if (_refs != 1) return;
            _stopRequest = false;
            _running = false;
            var thread = new Thread(CaptureLoop) { IsBackground = true, Name = "MoeAudioSpectrum" };
            _thread = thread;
            thread.Start();
        }
    }

    /// <summary>释放频谱数据引用：引用归零时停止后台线程并释放音频设备。</summary>
    public void Release()
    {
        lock (_lifecycleGate)
        {
            if (_refs == 0) return;
            _refs--;
            if (_refs > 0) return;
            _stopRequest = true;
            var t = _thread;
            _thread = null;
            if (t != null && t.IsAlive && t != Thread.CurrentThread)
            {
                try { t.Join(1000); } catch { }
            }
        }
        _running = false;
    }

    /// <summary>读取最新频谱快照：bands 为 64 个 0–1 频段能量，energy 为整体能量，bass 为低频能量。捕获未就绪时返回 false。</summary>
    public bool TryRead(float[] bands, out float energy, out float bass)
    {
        energy = 0;
        bass = 0;
        if (bands == null || bands.Length < BandCount || !_running) return false;
        lock (_publishGate)
        {
            if (!_running) return false;
            for (int i = 0; i < BandCount; i++) bands[i] = _published[i];
            energy = _publishedEnergy;
            bass = _publishedBass;
        }
        return true;
    }

    private void Publish()
    {
        lock (_publishGate)
        {
            for (int i = 0; i < BandCount; i++) _published[i] = (float)Math.Clamp(_bands[i], 0, 1);
            _publishedEnergy = (float)Math.Clamp(_energy, 0, 1);
            _publishedBass = (float)Math.Clamp(_bass, 0, 1);
        }
    }

    // ---------------- 捕获线程 ----------------

    private void CaptureLoop()
    {
        int hrCom = CoInitializeEx(IntPtr.Zero, 0); // COINIT_MULTITHREADED
        bool comReady = hrCom >= 0;
        IMMDeviceEnumerator enumerator = null;
        IMMDevice device = null;
        IAudioClient client = null;
        IAudioCaptureClient capture = null;
        IntPtr format = IntPtr.Zero;
        try
        {
            enumerator = (IMMDeviceEnumerator)new MMDeviceEnumeratorComObject();
            int hr = enumerator.GetDefaultAudioEndpoint(0, 0, out device); // eRender, eConsole
            if (hr != 0 || device == null) throw new InvalidOperationException("GetDefaultAudioEndpoint 0x" + hr.ToString("X8"));

            var clientIid = typeof(IAudioClient).GUID;
            hr = device.Activate(ref clientIid, 23, IntPtr.Zero, out object clientObj); // CLSCTX_ALL = 0x17
            if (hr != 0 || clientObj is not IAudioClient audioClient) throw new InvalidOperationException("Activate IAudioClient 0x" + hr.ToString("X8"));
            client = audioClient;

            hr = client.GetMixFormat(out format);
            if (hr != 0 || format == IntPtr.Zero) throw new InvalidOperationException("GetMixFormat 0x" + hr.ToString("X8"));
            ParseFormat(format, out _sampleRate, out int channels, out int bits, out bool isFloat);
            BuildBands();

            // 共享模式 + 回环捕获（AUDCLNT_STREAMFLAGS_LOOPBACK = 0x00020000），100ms 缓冲
            hr = client.Initialize(0, 0x00020000, 1_000_000, 0, format, IntPtr.Zero);
            if (hr != 0) throw new InvalidOperationException("Initialize loopback 0x" + hr.ToString("X8"));

            var capIid = typeof(IAudioCaptureClient).GUID;
            hr = client.GetService(ref capIid, out object capObj);
            if (hr != 0 || capObj is not IAudioCaptureClient audioCapture) throw new InvalidOperationException("GetService IAudioCaptureClient 0x" + hr.ToString("X8"));
            capture = audioCapture;

            hr = client.Start();
            if (hr != 0) throw new InvalidOperationException("Start 0x" + hr.ToString("X8"));

            ResetAnalysis();
            _running = true;
            Diag.Log($"spectrum capture started: {_sampleRate}Hz {channels}ch {bits}bit float={isFloat}");

            int blockAlign = Math.Max(1, channels * (bits / 8));
            int chunkBytes = blockAlign * 1024;
            byte[] raw = new byte[chunkBytes];
            long lastAnalyze = Environment.TickCount64;
            long lastData = 0;

            while (!_stopRequest)
            {
                bool gotPacket = false;
                for (int guard = 0; guard < 200 && !_stopRequest; guard++)
                {
                    hr = capture.GetNextPacketSize(out uint next);
                    if (hr < 0) throw new InvalidOperationException("GetNextPacketSize 0x" + hr.ToString("X8"));
                    if (next == 0) break;
                    hr = capture.GetBuffer(out IntPtr data, out uint frames, out uint flags, out _, out _);
                    if (hr < 0) throw new InvalidOperationException("GetBuffer 0x" + hr.ToString("X8"));
                    if (frames > 0 && data != IntPtr.Zero)
                    {
                        if ((flags & 0x2) != 0) AppendSilence((int)frames); // AUDCLNT_BUFFERFLAGS_SILENT
                        else AppendFrames(data, (int)frames, channels, bits, isFloat, blockAlign, ref raw, chunkBytes);
                        lastData = Environment.TickCount64;
                    }
                    capture.ReleaseBuffer(frames);
                    gotPacket = true;
                }

                long now = Environment.TickCount64;
                // 超过 120ms 没有新数据（静音 / 输出停止）：清空分析窗口，频谱快速回落
                if (lastData != 0 && now - lastData > 120) _ringCount = 0;

                if (now - lastAnalyze >= 20)
                {
                    lastAnalyze = now;
                    AnalyzeFrame();
                    Publish();
                }
                if (!gotPacket && !_stopRequest) Thread.Sleep(8);
            }
        }
        catch (Exception ex)
        {
            Diag.Log("spectrum capture unavailable: " + ex.Message);
        }
        finally
        {
            _running = false;
            try { client?.Stop(); } catch { }
            if (format != IntPtr.Zero) { try { Marshal.FreeCoTaskMem(format); } catch { } }
            ReleaseCom(capture);
            ReleaseCom(client);
            ReleaseCom(device);
            ReleaseCom(enumerator);
            if (comReady) { try { CoUninitialize(); } catch { } }
            lock (_publishGate)
            {
                Array.Clear(_published, 0, _published.Length);
                _publishedEnergy = 0;
                _publishedBass = 0;
            }
        }
    }

    private static void ReleaseCom(object obj)
    {
        if (obj == null) return;
        try { Marshal.FinalReleaseComObject(obj); } catch { }
    }

    // ---------------- PCM 采集与解码 ----------------

    private void Push(float sample)
    {
        _ring[_ringWrite] = sample;
        _ringWrite = (_ringWrite + 1) & RingMask;
        if (_ringCount < RingSize) _ringCount++;
    }

    private void AppendSilence(int frames)
    {
        int n = Math.Min(frames, RingSize);
        for (int i = 0; i < n; i++) Push(0f);
    }

    private void AppendFrames(IntPtr data, int frames, int channels, int bits, bool isFloat, int blockAlign, ref byte[] raw, int chunkBytes)
    {
        int maxFramesPerChunk = Math.Max(1, chunkBytes / blockAlign);
        int offset = 0;
        while (offset < frames)
        {
            int chunk = Math.Min(frames - offset, maxFramesPerChunk);
            int bytes = chunk * blockAlign;
            if (raw.Length < bytes) raw = new byte[bytes];
            Marshal.Copy(IntPtr.Add(data, offset * blockAlign), raw, 0, bytes);
            DecodeChunk(raw, chunk, channels, bits, isFloat);
            offset += chunk;
        }
    }

    private void DecodeChunk(byte[] raw, int frames, int channels, int bits, bool isFloat)
    {
        if (isFloat && bits == 32)
        {
            for (int f = 0; f < frames; f++)
            {
                float sum = 0;
                int o = f * channels * 4;
                for (int c = 0; c < channels; c++, o += 4) sum += BitConverter.ToSingle(raw, o);
                Push(sum / channels);
            }
            return;
        }
        if (!isFloat && bits == 16)
        {
            for (int f = 0; f < frames; f++)
            {
                float sum = 0;
                int o = f * channels * 2;
                for (int c = 0; c < channels; c++, o += 2) sum += BitConverter.ToInt16(raw, o) / 32768f;
                Push(sum / channels);
            }
            return;
        }
        if (!isFloat && bits == 24)
        {
            for (int f = 0; f < frames; f++)
            {
                float sum = 0;
                int o = f * channels * 3;
                for (int c = 0; c < channels; c++, o += 3)
                {
                    int v = raw[o] | (raw[o + 1] << 8) | ((sbyte)raw[o + 2] << 16);
                    sum += v / 8388608f;
                }
                Push(sum / channels);
            }
            return;
        }
        if (!isFloat && bits == 32)
        {
            for (int f = 0; f < frames; f++)
            {
                float sum = 0;
                int o = f * channels * 4;
                for (int c = 0; c < channels; c++, o += 4) sum += BitConverter.ToInt32(raw, o) / 2147483648f;
                Push(sum / channels);
            }
            return;
        }
        // 不支持的位深：按静音填充
        AppendSilence(frames);
    }

    private static void ParseFormat(IntPtr fmt, out int sampleRate, out int channels, out int bits, out bool isFloat)
    {
        ushort tag = (ushort)Marshal.ReadInt16(fmt, 0);
        channels = Math.Max(1, (int)Marshal.ReadInt16(fmt, 2));
        sampleRate = Marshal.ReadInt32(fmt, 4);
        bits = (int)Marshal.ReadInt16(fmt, 14);
        if (sampleRate < 8000) sampleRate = 48000;
        if (bits <= 0) bits = 32;
        if (tag == 0xFFFE && Marshal.ReadInt16(fmt, 16) >= 22)
            tag = (ushort)Marshal.ReadInt32(fmt, 24); // WAVEFORMATEXTENSIBLE：SubFormat 前 2 字节即格式标记
        isFloat = tag == 3; // WAVE_FORMAT_IEEE_FLOAT
    }

    private void BuildBands()
    {
        double nyquist = _sampleRate * 0.5;
        double fMin = 40.0;
        double fMax = Math.Min(16000.0, nyquist * 0.95);
        if (fMax <= fMin * 2) fMax = Math.Max(fMin * 2, nyquist * 0.9);
        double ratio = fMax / fMin;
        for (int b = 0; b < BandCount; b++)
        {
            double f0 = fMin * Math.Pow(ratio, b / (double)BandCount);
            double f1 = fMin * Math.Pow(ratio, (b + 1) / (double)BandCount);
            int lo = (int)Math.Floor(f0 * FftSize / _sampleRate);
            int hi = (int)Math.Ceiling(f1 * FftSize / _sampleRate);
            lo = Math.Clamp(lo, 1, FftSize / 2 - 1);
            hi = Math.Clamp(hi, lo + 1, FftSize / 2);
            _bandLo[b] = lo;
            _bandHi[b] = hi;
            // 频率倾斜补偿：音乐能量集中在低频（近似粉红噪声），按 √f 提升高频（约 +3dB/倍频程），
            // 抵消低频天然偏强，让整排柱状图从左到右的起伏更均衡
            _bandGain[b] = Math.Sqrt(Math.Sqrt(f0 * f1) / fMin);
        }
    }

    private void ResetAnalysis()
    {
        _ringWrite = 0;
        _ringCount = 0;
        _energy = 0;
        _bass = 0;
        Array.Clear(_bands, 0, _bands.Length);
        Array.Clear(_bandRef, 0, _bandRef.Length);
    }

    // ---------------- 频谱分析（Hann 窗 + 基 2 FFT） ----------------

    private void AnalyzeFrame()
    {
        int n = FftSize;
        int count = Math.Min(_ringCount, n);
        Array.Clear(_re, 0, n);
        Array.Clear(_im, 0, n);
        if (count > 0)
        {
            int start = (_ringWrite - count) & RingMask;
            int dst = n - count;
            for (int i = 0; i < count; i++)
                _re[dst + i] = _ring[(start + i) & RingMask] * _window[dst + i];
            Fft();
        }

        double bassSum = 0, bassMax = 0, maxBand = 0, sum = 0;
        for (int b = 0; b < BandCount; b++)
        {
            int lo = _bandLo[b], hi = _bandHi[b];
            double power = 0;
            for (int k = lo; k < hi; k++)
            {
                double re = _re[k], im = _im[k];
                power += re * re + im * im;
            }
            double amp = Math.Sqrt(power / Math.Max(1, hi - lo)) * _ampScale * _bandGain[b];
            double db = 20.0 * Math.Log10(amp + 1e-9);
            double v = Math.Clamp((db + 56.0) / 46.0, 0.0, 1.0); // -56dB..-10dB 映射到 0..1
            // 轻微噪声门：静音 / 环境底噪时频谱柱保持静止，不留残影
            v = v < 0.08 ? 0.0 : (v - 0.08) / 0.92;

            // 自适应电平（AGC）+ 对比混合：跟踪各频段近期峰值并归一化，让每个频段都能大幅摆动；
            // 参考峰值约 0.9 秒衰减，避免持续强音把柱高长期钉死
            double refv = _bandRef[b] * 0.985;
            if (v > refv) refv = v;
            _bandRef[b] = refv;
            double norm = v <= 0 ? 0 : Math.Clamp(v / Math.Max(refv, 0.08), 0, 1);
            double expanded = Math.Clamp(0.80 * norm + 0.20 * v, 0, 1);

            double cur = _bands[b];
            cur += (expanded - cur) * (expanded > cur ? 0.92 : 0.58); // 极快响应：快起快落，紧跟鼓点 / 瞬态
            _bands[b] = cur;
            if (b < 12) // 低频段（约 40–123Hz）
            {
                bassSum += cur;
                if (cur > bassMax) bassMax = cur;
            }
            if (cur > maxBand) maxBand = cur;
            sum += cur;
        }
        // 低音 / 整体能量同时参考峰值与均值，纯音或窄带声音也能明显驱动光晕与声波
        _bass = Math.Clamp(0.6 * bassMax + 0.4 * (bassSum / 12.0), 0, 1);
        _energy = Math.Clamp(0.65 * maxBand + 0.35 * (sum / BandCount), 0, 1);
    }

    private void Fft()
    {
        int n = FftSize;
        // 位反转重排
        for (int i = 1, j = 0; i < n; i++)
        {
            int bit = n >> 1;
            for (; (j & bit) != 0; bit >>= 1) j ^= bit;
            j ^= bit;
            if (i < j)
            {
                (_re[i], _re[j]) = (_re[j], _re[i]);
                (_im[i], _im[j]) = (_im[j], _im[i]);
            }
        }
        // 蝶形迭代
        for (int len = 2; len <= n; len <<= 1)
        {
            double ang = -2.0 * Math.PI / len;
            float wRe = (float)Math.Cos(ang), wIm = (float)Math.Sin(ang);
            int half = len >> 1;
            for (int i = 0; i < n; i += len)
            {
                float curRe = 1f, curIm = 0f;
                for (int j = 0; j < half; j++)
                {
                    int u = i + j, v = u + half;
                    float tr = _re[v] * curRe - _im[v] * curIm;
                    float ti = _re[v] * curIm + _im[v] * curRe;
                    _re[v] = _re[u] - tr;
                    _im[v] = _im[u] - ti;
                    _re[u] += tr;
                    _im[u] += ti;
                    float nextRe = curRe * wRe - curIm * wIm;
                    curIm = curRe * wIm + curIm * wRe;
                    curRe = nextRe;
                }
            }
        }
    }
}
