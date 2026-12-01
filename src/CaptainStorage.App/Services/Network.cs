using System.IO;
using System.Net.NetworkInformation;
using System.Text.Json;
using System.Windows;

namespace CaptainStorage.App.Services;

/// <summary>
/// The Online/Offline switch. The first start is Offline. The program only goes online for one thing: to send a
/// bug report or a feature request that the user wrote, read and sent. When it is Offline, or when Windows has no
/// network, the program makes no connections at all.
/// </summary>
public static class Network
{
    private static string SettingsFile => Path.Combine(AppData.Folder, "network.json");
    private static bool _enabled = LoadEnabled();

    /// <summary>Raised on the UI thread when the switch or the connection changes.</summary>
    public static event Action? Changed;

    static Network()
    {
        NetworkChange.NetworkAvailabilityChanged += (_, _) =>
            Application.Current?.Dispatcher.BeginInvoke(() => Changed?.Invoke());
    }

    /// <summary>The user's switch: true is Online.</summary>
    public static bool Enabled => _enabled;

    /// <summary>Windows has a network connection.</summary>
    public static bool Connected
    {
        get
        {
            try { return NetworkInterface.GetIsNetworkAvailable(); }
            catch (NetworkInformationException) { return false; }
        }
    }

    public static bool CanUse => _enabled && Connected;

    /// <summary>Why the program cannot go online now, or null when it can.</summary>
    public static string? WhyOffline =>
        !_enabled ? "Captain Storage is set to Offline. Click Offline at the top left to go online."
        : !Connected ? "There is no internet connection."
        : null;

    public static void SetEnabled(bool on, bool save = true)
    {
        if (_enabled == on) return;
        _enabled = on;
        if (save)
        {
            try
            {
                Directory.CreateDirectory(AppData.Folder);
                File.WriteAllText(SettingsFile, JsonSerializer.Serialize(new { online = on }));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { }
        }
        Changed?.Invoke();
    }

    private static bool LoadEnabled()
    {
        try
        {
            if (!File.Exists(SettingsFile)) return false;
            using var doc = JsonDocument.Parse(File.ReadAllText(SettingsFile));
            return doc.RootElement.TryGetProperty("online", out var v) && v.ValueKind == JsonValueKind.True;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException) { return false; }
    }
}
