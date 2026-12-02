using System.Text.Json;
using CaptainStorage.Core.Scanning;

namespace CaptainStorage.Core.Games;

public enum GameStore { Steam, Epic, Gog }

/// <summary>One installed game. <see cref="LastPlayed"/> is null when the store does not save it.</summary>
public sealed record InstalledGame(
    string Name,
    GameStore Store,
    string Id,
    string Folder,
    long Size,
    DateTime? LastPlayed,
    bool NeverPlayed);

/// <summary>
/// Finds the installed games of Steam, Epic Games and GOG from the stores' own list files. Read only: it opens no game
/// file and changes nothing. Sizes come from the store's list when it has one, otherwise from the game folder.
/// </summary>
public static class GameLibrary
{
    /// <summary>Steam parts that are not games (shared runtimes and tools).</summary>
    private static readonly HashSet<string> SteamNotGames = new(StringComparer.Ordinal)
    {
        "228980",   // Steamworks Common Redistributables
        "1070560", "1391110", "1628350", "2180100",   // Steam Linux Runtime parts
    };

    /// <summary>The games in every Steam library. <paramref name="steamFolder"/> is the Steam program folder.</summary>
    public static List<InstalledGame> FindSteam(string steamFolder, CancellationToken cancel = default)
    {
        var games = new List<InstalledGame>();
        if (string.IsNullOrEmpty(steamFolder) || !Directory.Exists(steamFolder)) return games;
        var seen = new HashSet<string>(StringComparer.Ordinal);
        foreach (var library in SteamLibraries(steamFolder))
        {
            var apps = Path.Combine(library, "steamapps");
            IEnumerable<string> manifests;
            try { manifests = Directory.GetFiles(apps, "appmanifest_*.acf"); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { continue; }
            foreach (var manifest in manifests)
            {
                cancel.ThrowIfCancellationRequested();
                KeyValues? state;
                try { state = KeyValues.Parse(File.ReadAllText(manifest)); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { continue; }
                if (state is null) continue;
                var id = state.Value("appid");
                var name = state.Value("name");
                var dir = state.Value("installdir");
                if (id.Length == 0 || name.Length == 0 || dir.Length == 0 || SteamNotGames.Contains(id) || !seen.Add(id)) continue;
                var folder = Path.Combine(apps, "common", dir);
                long.TryParse(state.Value("SizeOnDisk"), out var size);
                if (size <= 0) size = FolderSize(folder, cancel);
                if (size <= 0) continue;   // not really installed (a download that never started)
                DateTime? played = null;
                var never = false;
                if (long.TryParse(state.Value("LastPlayed"), out var seconds))
                {
                    if (seconds > 0) played = DateTimeOffset.FromUnixTimeSeconds(seconds).LocalDateTime;
                    else never = true;
                }
                games.Add(new InstalledGame(name, GameStore.Steam, id, folder, size, played, never));
            }
        }
        return games;
    }

    /// <summary>The Steam library folders: the Steam folder itself plus the ones in libraryfolders.vdf.</summary>
    public static List<string> SteamLibraries(string steamFolder)
    {
        var libraries = new List<string> { steamFolder };
        var file = Path.Combine(steamFolder, "steamapps", "libraryfolders.vdf");
        KeyValues? root = null;
        try { if (File.Exists(file)) root = KeyValues.Parse(File.ReadAllText(file)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        if (root is not null)
        {
            foreach (var (_, entry) in root.Children)
            {
                // New format: "0" { "path" "D:\\SteamLibrary" ... }. Old format: "1" "D:\\SteamLibrary".
                var path = entry.Children.Count > 0 ? entry.Value("path") : entry.Text;
                if (path.Length > 0 && !libraries.Any(l => PathText.Same(l, path))) libraries.Add(path);
            }
        }
        return libraries.Where(Directory.Exists).ToList();
    }

    /// <summary>The Epic Games Launcher games, from its manifest folder (ProgramData\Epic\EpicGamesLauncher\Data\Manifests).</summary>
    public static List<InstalledGame> FindEpic(string manifestFolder, CancellationToken cancel = default)
    {
        var games = new List<InstalledGame>();
        if (string.IsNullOrEmpty(manifestFolder) || !Directory.Exists(manifestFolder)) return games;
        // One game per folder. An add-on (DLC) can have its own manifest with the folder of its game: the game wins.
        var byFolder = new Dictionary<string, (InstalledGame Game, bool IsAddOn)>(StringComparer.OrdinalIgnoreCase);
        string[] items;
        try { items = Directory.GetFiles(manifestFolder, "*.item"); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return games; }
        foreach (var item in items)
        {
            cancel.ThrowIfCancellationRequested();
            try
            {
                using var json = JsonDocument.Parse(File.ReadAllText(item));
                var root = json.RootElement;
                var name = Text(root, "DisplayName");
                var folder = Text(root, "InstallLocation");
                var id = Text(root, "AppName");
                if (name.Length == 0 || folder.Length == 0 || Bool(root, "bIsIncompleteInstall") || !Directory.Exists(folder)) continue;
                var main = Text(root, "MainGameAppName");
                var isAddOn = main.Length > 0 && !string.Equals(main, id, StringComparison.OrdinalIgnoreCase);
                var size = root.TryGetProperty("InstallSize", out var s) && s.TryGetInt64(out var n) ? n : 0;
                var key = PathText.Trim(folder);
                if (byFolder.TryGetValue(key, out var have) &&
                    (have.IsAddOn == isAddOn ? have.Game.Size >= size : !have.IsAddOn)) continue;
                byFolder[key] = (new InstalledGame(name, GameStore.Epic, id, folder, size, null, false), isAddOn);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException) { }
        }
        foreach (var (game, _) in byFolder.Values)
            games.Add(game.Size > 0 ? game : game with { Size = FolderSize(game.Folder, cancel) });
        return games;
    }

    /// <summary>GOG games (the program reads their names and folders from the Windows registry).</summary>
    public static List<InstalledGame> FindGog(IEnumerable<(string Id, string Name, string Folder)> entries, CancellationToken cancel = default)
    {
        var games = new List<InstalledGame>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, name, folder) in entries)
        {
            cancel.ThrowIfCancellationRequested();
            if (name.Length == 0 || folder.Length == 0 || !Directory.Exists(folder) || !seen.Add(PathText.Trim(folder))) continue;
            var size = FolderSize(folder, cancel);
            if (size > 0) games.Add(new InstalledGame(name, GameStore.Gog, id, folder, size, null, false));
        }
        return games;
    }

    /// <summary>All games, biggest first.</summary>
    public static List<InstalledGame> Sort(IEnumerable<InstalledGame> games) =>
        games.OrderByDescending(g => g.Size).ThenBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

    /// <summary>True when the game was not played for at least <paramref name="months"/> months (or never). Unknown is false.</summary>
    public static bool NotPlayedFor(InstalledGame game, int months, DateTime now) =>
        game.NeverPlayed || (game.LastPlayed is { } when && when <= now.AddMonths(-months));

    /// <summary>"Last played 3 months ago", "Never played" or "Last played: not saved by Epic".</summary>
    public static string PlayedText(InstalledGame game, DateTime now)
    {
        if (game.NeverPlayed) return "Never played";
        if (game.LastPlayed is { } when) return "Last played " + Ago(when, now);
        return game.Store switch
        {
            GameStore.Epic => "Last played: Epic does not save it",
            GameStore.Gog => "Last played: GOG does not save it",
            _ => "Last played: not known",
        };
    }

    private static string Ago(DateTime when, DateTime now)
    {
        var days = (now - when).TotalDays;
        if (days < 1) return "today";
        if (days < 2) return "yesterday";
        if (days < 31) return $"{(int)days} days ago";
        var months = (int)(days / 30.4);
        if (months < 12) return months == 1 ? "1 month ago" : $"{months} months ago";
        var years = (int)(days / 365.25);
        return years == 1 ? "1 year ago" : $"{years} years ago";
    }

    private static long FolderSize(string folder, CancellationToken cancel)
    {
        if (!Directory.Exists(folder)) return 0;
        long total = 0;
        var options = new EnumerationOptions
        {
            IgnoreInaccessible = true, RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint,
        };
        try
        {
            foreach (var file in new DirectoryInfo(folder).EnumerateFiles("*", options))
            {
                cancel.ThrowIfCancellationRequested();
                try { total += file.Length; } catch (IOException) { }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        return total;
    }

    private static string Text(JsonElement root, string name) =>
        root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";

    private static bool Bool(JsonElement root, string name) =>
        root.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
}

/// <summary>Valve's KeyValues text format (libraryfolders.vdf, appmanifest_*.acf). Keys compare without case.</summary>
public sealed class KeyValues
{
    public string Text { get; private init; } = "";
    public List<(string Key, KeyValues Value)> Children { get; } = new();

    public string Value(string key) =>
        Children.FirstOrDefault(c => string.Equals(c.Key, key, StringComparison.OrdinalIgnoreCase)).Value?.Text ?? "";

    /// <summary>The first block of the text (for example "AppState" { ... }), or null when the text is not KeyValues.</summary>
    public static KeyValues? Parse(string text)
    {
        var pos = 0;
        var key = Token(text, ref pos);
        if (key is null) return null;
        SkipSpace(text, ref pos);
        if (pos >= text.Length || text[pos] != '{') return null;
        pos++;
        return Block(text, ref pos);
    }

    private static KeyValues Block(string text, ref int pos)
    {
        var block = new KeyValues();
        while (true)
        {
            SkipSpace(text, ref pos);
            if (pos >= text.Length) return block;
            if (text[pos] == '}') { pos++; return block; }
            var key = Token(text, ref pos);
            if (key is null) return block;
            SkipSpace(text, ref pos);
            if (pos < text.Length && text[pos] == '{')
            {
                pos++;
                block.Children.Add((key, Block(text, ref pos)));
            }
            else
            {
                var value = Token(text, ref pos) ?? "";
                block.Children.Add((key, new KeyValues { Text = value }));
            }
        }
    }

    private static void SkipSpace(string text, ref int pos)
    {
        while (pos < text.Length)
        {
            if (char.IsWhiteSpace(text[pos])) pos++;
            else if (text[pos] == '/' && pos + 1 < text.Length && text[pos + 1] == '/')
                while (pos < text.Length && text[pos] != '\n') pos++;
            else break;
        }
    }

    /// <summary>A quoted string (with \\ and \" escapes) or a bare word. Null at the end of the text or at a brace.</summary>
    private static string? Token(string text, ref int pos)
    {
        SkipSpace(text, ref pos);
        if (pos >= text.Length || text[pos] is '{' or '}') return null;
        var sb = new System.Text.StringBuilder();
        if (text[pos] == '"')
        {
            pos++;
            while (pos < text.Length && text[pos] != '"')
            {
                if (text[pos] == '\\' && pos + 1 < text.Length)
                {
                    pos++;
                    sb.Append(text[pos] switch { 'n' => '\n', 't' => '\t', _ => text[pos] });
                }
                else sb.Append(text[pos]);
                pos++;
            }
            pos++;   // the closing quote
        }
        else
        {
            while (pos < text.Length && !char.IsWhiteSpace(text[pos]) && text[pos] is not ('{' or '}' or '"')) sb.Append(text[pos++]);
        }
        return sb.ToString();
    }
}
