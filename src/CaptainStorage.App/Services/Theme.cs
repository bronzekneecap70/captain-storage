using System.IO;
using System.Text.Json;
using System.Windows;
using System.Windows.Media;
using Microsoft.Win32;

namespace CaptainStorage.App.Services;

/// <summary>The user's theme choice. "Windows" follows the Windows light/dark setting for apps.</summary>
public enum ThemeChoice { Windows, Dark, Light }

/// <summary>
/// Light ("Calm seas") and dark ("Midnight voyage") colors. Every brush in App.xaml is used with DynamicResource,
/// so the program changes color at once. The choice is saved in the program's own folder (theme.json).
/// The program only READS the Windows setting; it never changes it.
/// </summary>
public static class Theme
{
    private static string SettingsFile => Path.Combine(AppData.Folder, "theme.json");

    private static readonly Dictionary<string, string> DarkColors = new()
    {
        ["BgBrush"] = "#0A1226", ["SidebarBrush"] = "#0E1832", ["CardBrush"] = "#132045", ["InputBrush"] = "#1A2A58",
        ["HoverBrush"] = "#213470", ["LineBrush"] = "#25386C", ["TextBrush"] = "#F0EADB", ["MutedBrush"] = "#9EA9C6",
        ["AccentBrush"] = "#C93049", ["AccentHoverBrush"] = "#DB4A62", ["OnAccentBrush"] = "#FFFFFF", ["BlueBrush"] = "#7FA6E8",
        ["BoneBrush"] = "#F0EADB", ["BarBrush"] = "#4A78D0", ["BarTrackBrush"] = "#1A2A58",
        ["OkBrush"] = "#7FCB9A", ["WarnBrush"] = "#E6C55A", ["BadBrush"] = "#F0707E",
        ["OkTagBrush"] = "#17352E", ["WarnTagBrush"] = "#3A3420", ["BadTagBrush"] = "#3E1D2C",
        ["WaveBrush"] = "#142350", ["BubbleBrush"] = "#F0EADB", ["InkBrush"] = "#0E1630", ["ParrotBrush"] = "#E4322C",
        ["OverlayBrush"] = "#E60A1226",
    };

    private static readonly Dictionary<string, string> LightColors = new()
    {
        ["BgBrush"] = "#ECEFF6", ["SidebarBrush"] = "#E1E6F0", ["CardBrush"] = "#FFFFFF", ["InputBrush"] = "#F3F5FA",
        ["HoverBrush"] = "#D9DFEC", ["LineBrush"] = "#C2CBDF", ["TextBrush"] = "#101D40", ["MutedBrush"] = "#4C5A7E",
        ["AccentBrush"] = "#A3253A", ["AccentHoverBrush"] = "#B8394E", ["OnAccentBrush"] = "#FFFFFF", ["BlueBrush"] = "#2B4C9A",
        ["BoneBrush"] = "#F0EADB", ["BarBrush"] = "#2B4C9A", ["BarTrackBrush"] = "#E1E6F0",
        ["OkBrush"] = "#2E7D4F", ["WarnBrush"] = "#8A6D08", ["BadBrush"] = "#A3253A",
        ["OkTagBrush"] = "#E3F1E8", ["WarnTagBrush"] = "#F5EDD2", ["BadTagBrush"] = "#F6E0E4",
        ["WaveBrush"] = "#DCE2EE", ["BubbleBrush"] = "#FFFFFF", ["InkBrush"] = "#101D40", ["ParrotBrush"] = "#C4271F",
        ["OverlayBrush"] = "#E6ECEFF6",
    };

    private static ThemeChoice _choice = Load();

    /// <summary>Raised on the UI thread after the colors change.</summary>
    public static event Action? Changed;

    public static ThemeChoice Choice => _choice;

    /// <summary>True when the program shows the light colors now.</summary>
    public static bool IsLight { get; private set; }

    /// <summary>Sets the colors for the saved choice and follows Windows when the choice is "Windows".</summary>
    public static void Start()
    {
        SystemEvents.UserPreferenceChanged += (_, e) =>
        {
            if (e.Category == UserPreferenceCategory.General && _choice == ThemeChoice.Windows)
                Application.Current?.Dispatcher.BeginInvoke(Apply);
        };
        Apply();
    }

    /// <summary>Next choice for the theme button: Same as Windows, then Dark, then Light.</summary>
    public static void Next() => Set(_choice switch
    {
        ThemeChoice.Windows => ThemeChoice.Dark,
        ThemeChoice.Dark => ThemeChoice.Light,
        _ => ThemeChoice.Windows,
    });

    public static void Set(ThemeChoice choice, bool save = true)
    {
        _choice = choice;
        if (save)
        {
            try
            {
                Directory.CreateDirectory(AppData.Folder);
                File.WriteAllText(SettingsFile, JsonSerializer.Serialize(new { theme = choice.ToString() }));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        Apply();
    }

    public static string ChoiceText => _choice switch
    {
        ThemeChoice.Light => "Light",
        ThemeChoice.Dark => "Dark",
        _ => "Same as Windows",
    };

    private static void Apply()
    {
        IsLight = _choice switch
        {
            ThemeChoice.Light => true,
            ThemeChoice.Dark => false,
            _ => WindowsUsesLightApps(),
        };
        var resources = Application.Current.Resources;
        foreach (var (key, hex) in IsLight ? LightColors : DarkColors)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
            brush.Freeze();
            resources[key] = brush;
        }
        Changed?.Invoke();
    }

    /// <summary>Reads (only reads) the Windows setting "Choose your default app mode". Missing = dark.</summary>
    public static bool WindowsUsesLightApps()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value != 0;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return false;
        }
    }

    /// <summary>The page background as a Windows color (COLORREF 0x00BBGGRR), for the title bar.</summary>
    public static (int Caption, int Text) TitleBarColors => IsLight
        ? (0x00F6EFEC, 0x00401D10)  // #ECEFF6 / #101D40
        : (0x0026120A, 0x00DBEAF0); // #0A1226 / #F0EADB

    private static ThemeChoice Load()
    {
        try
        {
            if (!File.Exists(SettingsFile)) return ThemeChoice.Windows;
            using var doc = JsonDocument.Parse(File.ReadAllText(SettingsFile));
            return doc.RootElement.TryGetProperty("theme", out var t) && Enum.TryParse<ThemeChoice>(t.GetString(), out var c)
                ? c : ThemeChoice.Windows;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return ThemeChoice.Windows; }
    }
}
