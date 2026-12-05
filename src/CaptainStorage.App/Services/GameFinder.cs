using System.Diagnostics;
using System.IO;
using CaptainStorage.Core.Games;
using Microsoft.Win32;

namespace CaptainStorage.App.Services;

/// <summary>
/// Finds the installed games for Game Space: Steam, Epic Games and GOG. Reads only the stores' own list files and
/// their registry keys. Changes nothing. Uninstalling is always done by the store itself, after the user's yes.
/// </summary>
public static class GameFinder
{
    public static List<InstalledGame> FindAll(CancellationToken cancel = default)
    {
        var games = new List<InstalledGame>();
        Try(() => games.AddRange(GameLibrary.FindSteam(SteamFolder(), cancel)), "Steam");
        Try(() => games.AddRange(GameLibrary.FindEpic(EpicManifests(), cancel)), "Epic");
        Try(() => games.AddRange(GameLibrary.FindGog(GogEntries(), cancel)), "GOG");
        Log.Info("games", $"Found {games.Count} games (Steam {games.Count(g => g.Store == GameStore.Steam)}, " +
                          $"Epic {games.Count(g => g.Store == GameStore.Epic)}, GOG {games.Count(g => g.Store == GameStore.Gog)})");
        return GameLibrary.Sort(games);
    }

    private static void Try(Action find, string store)
    {
        try { find(); }
        catch (OperationCanceledException) { throw; }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            Log.Warn("games", $"{store} list could not be read ({e.GetType().Name})");
        }
    }

    private static string SteamFolder()
    {
        var path = Read(Registry.CurrentUser, @"Software\Valve\Steam", "SteamPath")
                   ?? Read(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Valve\Steam", "InstallPath")
                   ?? Read(Registry.LocalMachine, @"SOFTWARE\Valve\Steam", "InstallPath")
                   ?? "";
        return path.Replace('/', '\\');
    }

    private static string EpicManifests()
    {
        var data = Read(Registry.CurrentUser, @"Software\Epic Games\EOS", "ModSdkMetadataDir");
        if (data is not null && Directory.Exists(data)) return data;
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),
            "Epic", "EpicGamesLauncher", "Data", "Manifests");
    }

    private static IEnumerable<(string Id, string Name, string Folder)> GogEntries()
    {
        var list = new List<(string, string, string)>();
        foreach (var root in new[] { @"SOFTWARE\WOW6432Node\GOG.com\Games", @"SOFTWARE\GOG.com\Games" })
        {
            using var games = Registry.LocalMachine.OpenSubKey(root);
            if (games is null) continue;
            foreach (var id in games.GetSubKeyNames())
            {
                using var game = games.OpenSubKey(id);
                if (game is null) continue;
                // A DLC has its own key with the folder of its game; it names the game in dependsOn.
                if (game.GetValue("dependsOn") is string parent && parent.Length > 0) continue;
                list.Add((id, game.GetValue("gameName") as string ?? "", game.GetValue("path") as string ?? ""));
            }
        }
        return list;
    }

    private static string? Read(RegistryKey hive, string key, string name)
    {
        try
        {
            using var k = hive.OpenSubKey(key);
            return k?.GetValue(name) is string s && s.Length > 0 ? s : null;
        }
        catch (Exception e) when (e is System.Security.SecurityException or UnauthorizedAccessException or IOException) { return null; }
    }

    /// <summary>
    /// Opens the store's own uninstall (Steam) or the page where the user uninstalls the game (Epic: the launcher;
    /// GOG: Windows Installed apps). False when that could not be opened (for example the store is not installed).
    /// </summary>
    public static bool OpenUninstall(InstalledGame game)
    {
        var target = game.Store switch
        {
            GameStore.Steam => $"steam://uninstall/{game.Id}",
            GameStore.Epic => "com.epicgames.launcher://store/library",
            _ => "ms-settings:appsfeatures",
        };
        try
        {
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true })?.Dispose();
            Log.Info("games", $"Opened the {game.Store} uninstall");
            return true;
        }
        catch (Exception e) when (e is System.ComponentModel.Win32Exception or InvalidOperationException or IOException)
        {
            Log.Warn("games", $"Could not open the {game.Store} uninstall ({e.GetType().Name})");
            return false;
        }
    }
}
