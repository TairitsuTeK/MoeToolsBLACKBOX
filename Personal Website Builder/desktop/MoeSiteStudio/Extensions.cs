using System.Reflection;
using System.Runtime.Loader;

namespace MoeSiteStudio;

/// <summary>
/// 可选扩展接口：其他内容可以通过 DLL 扩展。
/// 把实现了该接口的 DLL 放到 exe 同目录的 extensions\ 或 %LOCALAPPDATA%\MoeSiteStudio\extensions\ 即可自动加载；
/// 一个扩展 DLL 里可以包含多个实现类（每个实现类需要有无参构造函数）。没有扩展时软件照常运行。
/// </summary>
public interface IMoeExtension
{
    /// <summary>扩展名称（用于日志与界面显示）。</summary>
    string Name { get; }

    /// <summary>扩展说明（可选）。</summary>
    string Description { get; }

    /// <summary>程序启动时调用一次；异常会被捕获并写入日志，不影响主程序。</summary>
    void Initialize();
}

/// <summary>
/// 可选扩展加载器：只负责发现并初始化 DLL 扩展，不强制依赖任何扩展。
/// </summary>
public static class ExtensionLoader
{
    private static bool _loaded;
    private static IReadOnlyList<IMoeExtension> _loadedList = Array.Empty<IMoeExtension>();

    public static IReadOnlyList<IMoeExtension> Loaded => _loadedList;

    public static void LoadAll()
    {
        if (_loaded) return;
        _loaded = true;
        var list = new List<IMoeExtension>();
        try
        {
            var dirs = new List<string>();
            var baseDir = AppContext.BaseDirectory;
            if (!string.IsNullOrEmpty(baseDir)) dirs.Add(Path.Combine(baseDir, "extensions"));
            dirs.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "MoeSiteStudio", "extensions"));
            foreach (var dir in dirs)
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var file in Directory.GetFiles(dir, "*.dll"))
                {
                    try
                    {
                        var assembly = AssemblyLoadContext.Default.LoadFromAssemblyPath(Path.GetFullPath(file));
                        Type[] types;
                        try { types = assembly.GetTypes(); }
                        catch (ReflectionTypeLoadException ex) { types = ex.Types.Where(t => t != null).ToArray()!; }
                        foreach (var type in types)
                        {
                            if (type == null || type.IsAbstract || type.IsInterface) continue;
                            if (!typeof(IMoeExtension).IsAssignableFrom(type)) continue;
                            if (type.GetConstructor(Type.EmptyTypes) == null) continue;
                            try
                            {
                                if (Activator.CreateInstance(type) is IMoeExtension ext)
                                {
                                    try { ext.Initialize(); }
                                    catch (Exception ex) { Diag.Log($"extension init failed: {type.FullName}: {ex.Message}"); }
                                    list.Add(ext);
                                    Diag.Log($"extension loaded: {ext.Name} ({file})");
                                }
                            }
                            catch (Exception ex)
                            {
                                Diag.Log($"extension create failed: {type.FullName}: {ex.Message}");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Diag.Log($"extension load failed: {file}: {ex.Message}");
                    }
                }
            }
        }
        catch (Exception ex)
        {
            Diag.Log("extension scan failed: " + ex.Message);
        }
        _loadedList = list;
    }
}
