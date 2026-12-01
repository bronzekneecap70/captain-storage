using System.IO;
using System.Reflection;

namespace CaptainStorage.App.Services;

/// <summary>The program's own folder (%LOCALAPPDATA%\CaptainStorage): settings and logs. Nothing else is written.</summary>
public static class AppData
{
    public static string Folder { get; } =
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "CaptainStorage");

    /// <summary>"0.1.0-beta" (the version in the project file, without build data).</summary>
    public static string Version { get; } = ReadVersion();

    private static string ReadVersion()
    {
        var info = Assembly.GetExecutingAssembly().GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion ?? "0.0.0";
        var plus = info.IndexOf('+');
        return plus < 0 ? info : info[..plus];
    }

    /// <summary>"Windows 11 (build 22631)" or "Windows 10 (build 19045)".</summary>
    public static string WindowsText
    {
        get
        {
            var v = Environment.OSVersion.Version;
            return $"Windows {(v.Major == 10 && v.Build >= 22000 ? "11" : v.Major.ToString())} (build {v.Build})";
        }
    }
}
