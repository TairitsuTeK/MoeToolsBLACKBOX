using System.Runtime.InteropServices;
using System.IO;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MoeMediaPlayer;

public class CoreException : Exception
{
    public string Code { get; }
    public CoreException(string code, string message) : base(message) { Code = code; }
}

/// <summary>Rust 核心（media_core.dll）FFI 封装：媒体探测、目录扫描与格式能力都由 Rust 完成（与 MoeSiteStudio 同架构）。</summary>
public static class Core
{
    [DllImport("media_core", CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr media_call(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string method,
        [MarshalAs(UnmanagedType.LPUTF8Str)] string payload);

    [DllImport("media_core", CallingConvention = CallingConvention.Cdecl)]
    private static extern void media_free(IntPtr ptr);

    public static readonly JsonSerializerOptions JsonOpts = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        WriteIndented = false,
    };

    public static JsonNode Call(string method, object payload)
    {
        var payloadJson = payload == null ? "{}" : JsonSerializer.Serialize(payload, JsonOpts);
        var ptr = media_call(method, payloadJson);
        string text;
        try
        {
            text = ptr == IntPtr.Zero ? "" : (Marshal.PtrToStringUTF8(ptr) ?? "");
        }
        finally
        {
            if (ptr != IntPtr.Zero) media_free(ptr);
        }
        JsonNode node;
        try
        {
            node = JsonNode.Parse(text);
        }
        catch
        {
            throw new CoreException("ffi", "核心返回了无法解析的数据");
        }
        if (node == null) throw new CoreException("ffi", "核心返回了空响应");
        var ok = node["ok"]?.GetValue<bool>() ?? false;
        if (!ok)
        {
            var err = node["error"];
            throw new CoreException(
                err?["code"]?.GetValue<string>() ?? "error",
                err?["message"]?.GetValue<string>() ?? "未知错误");
        }
        return node["data"];
    }
}

/// <summary>JsonNode 读写小工具。</summary>
public static class J
{
    public static string S(JsonNode n, string key, string def = "")
    {
        if (n is JsonObject o && o.TryGetPropertyValue(key, out var v) && v is JsonValue jv)
        {
            if (jv.TryGetValue<string>(out var s)) return s;
            if (jv.TryGetValue<bool>(out var b)) return b ? "true" : "false";
            if (jv.TryGetValue<double>(out var d)) return d.ToString("0.###");
            if (jv.TryGetValue<long>(out var l)) return l.ToString();
        }
        return def;
    }

    public static long L(JsonNode n, string key, long def = 0)
    {
        if (n is JsonObject o && o.TryGetPropertyValue(key, out var v) && v is JsonValue jv)
        {
            if (jv.TryGetValue<long>(out var l)) return l;
            if (jv.TryGetValue<double>(out var d)) return (long)d;
            if (jv.TryGetValue<int>(out var i)) return i;
        }
        return def;
    }

    public static bool B(JsonNode n, string key, bool def = false)
    {
        if (n is JsonObject o && o.TryGetPropertyValue(key, out var v) && v is JsonValue jv && jv.TryGetValue<bool>(out var b))
            return b;
        return def;
    }

    public static JsonNode Obj(JsonNode n, string key)
    {
        if (n is JsonObject o && o.TryGetPropertyValue(key, out var v)) return v;
        return null;
    }
}

/// <summary>轻量诊断日志：%LOCALAPPDATA%\MoeMediaPlayer\app.log。</summary>
public static class Diag
{
    private static readonly object Gate = new();
    public static string LogPath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MoeMediaPlayer", "app.log");
    public static void Log(string message)
    {
        try
        {
            lock (Gate)
            {
                var dir = Path.GetDirectoryName(LogPath);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                File.AppendAllText(LogPath, $"[{DateTime.Now:yyyy-MM-dd HH:mm:ss}] {message}{Environment.NewLine}");
            }
        }
        catch { }
    }
}

/// <summary>查找随程序发布的 FFmpeg 工具（ffplay / ffprobe），也支持开发环境常见位置。</summary>
public static class FfmpegLocator
{
    public static string Find(string name)
    {
        var exeName = name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name : name + ".exe";
        var candidates = new List<string>();
        void AddDir(string dir)
        {
            if (string.IsNullOrWhiteSpace(dir)) return;
            candidates.Add(Path.Combine(dir, exeName));
            candidates.Add(Path.Combine(dir, "bin", exeName));
        }
        var env = Environment.GetEnvironmentVariable("MOEMEDIA_FFMPEG");
        if (!string.IsNullOrWhiteSpace(env)) AddDir(env.Trim('"'));
        var baseDir = FfmpegRuntime.BaseDir;
        AddDir(Path.Combine(baseDir, "ffmpeg"));
        AddDir(baseDir);
        if (!string.Equals(baseDir, AppContext.BaseDirectory, StringComparison.OrdinalIgnoreCase))
        {
            AddDir(Path.Combine(AppContext.BaseDirectory, "ffmpeg"));
            AddDir(AppContext.BaseDirectory);
        }
        AddDir(FfmpegRuntime.Dir);
        AddDir(Path.GetFullPath(Path.Combine(baseDir, "..", "..", "..", "..", "..", "runtime", "ffmpeg")));
        AddDir(@"D:\Code\ffmpeg-master-latest-win64-gpl\bin");
        AddDir(@"C:\ffmpeg\bin");
        foreach (var p in (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator))
        {
            if (string.IsNullOrWhiteSpace(p)) continue;
            candidates.Add(Path.Combine(p.Trim().Trim('"'), exeName));
        }
        foreach (var c in candidates)
        {
            try
            {
                if (File.Exists(c)) return Path.GetFullPath(c);
            }
            catch { }
        }
        return null;
    }
}
