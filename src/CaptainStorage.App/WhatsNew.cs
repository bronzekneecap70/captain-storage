using System.IO;
using System.Windows;
using CaptainStorage.App.Services;
using CaptainStorage.Core;

namespace CaptainStorage.App;

/// <summary>
/// The "What's New" pop-up (family rule 24): after each update, one time, a short list of what changed.
/// Not at the very first start on a PC (then everything is new) and not in test runs (screenshots).
/// It is a normal window that does not block the main window, so the user can still move it.
/// </summary>
public static class WhatsNew
{
    /// <summary>The notes for each version, newest first. One short line per change.</summary>
    private static readonly (string Version, string[] Lines)[] Notes =
    {
        ("1.1.2", new[]
        {
            "Now built on .NET 10, Microsoft's current long-term version, so it gets Windows security fixes again (support for .NET 8 ended in November 2026).",
        }),
        ("1.1.1", new[]
        {
            "Undo Last Move now also finds files bigger than 2 GB in the Recycle Bin.",
            "Duplicate Files: a copy you move on another page leaves the list, so one copy always stays.",
            "Old Downloads keeps your ticks while the list loads.",
            "Game Space: Look Again also works when no games were found, and a GOG add-on no longer shows in place of its game.",
            "After an update, the old version closes more reliably.",
            "This \"What's New\" window after each update.",
        }),
        ("1.1.0", new[]
        {
            "Game Space: your Steam, Epic and GOG games, biggest first, with when you last played them.",
            "Old Downloads no longer freezes the window when your Downloads folder is big.",
        }),
    };

    private static string SeenFile => Path.Combine(AppData.Folder, "last-version.txt");

    /// <summary>The pop-up for this version, for the layout screenshots only.</summary>
    internal static Window Preview(Window owner) =>
        CaptainDialog.Build(owner, Title, Text(Notes.Where(n => Versions.Compare(n.Version, AppData.Version) <= 0).Take(1).SelectMany(n => n.Lines)), null, null);

    private static string Title => $"What's New in Captain Storage {AppData.Version}";

    private static string Text(IEnumerable<string> lines) =>
        string.Join("\n", lines.Select(l => "• " + l)) + "\n\nThe full list is on the Captain Storage GitHub page (Releases).";

    /// <summary>Shows the pop-up when this is the first start of a new version, and remembers that it was shown.</summary>
    public static void ShowIfNew(Window owner)
    {
        var current = AppData.Version;
        string? before = null;
        try { if (File.Exists(SeenFile)) before = File.ReadAllText(SeenFile).Trim(); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return; }
        if (before == current) return;

        // A first start on this PC shows nothing. Older versions did not write the file, so other settings or
        // logs from before this start mean the program was used before.
        var firstStart = before is null && !ProgramUpdate.JustUpdated && !UsedBefore();
        try
        {
            Directory.CreateDirectory(AppData.Folder);
            File.WriteAllText(SeenFile, current);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return; }
        if (firstStart) return;

        var lines = Notes
            .Where(n => Versions.Compare(n.Version, current) <= 0 && (before is null || Versions.IsNewer(n.Version, before)))
            .SelectMany(n => n.Lines)
            .ToList();
        if (lines.Count == 0) return;
        Log.Info("whatsnew", $"Shown for {current}");
        CaptainDialog.Build(owner, Title, Text(lines), null, null).Show();
    }

    private static bool UsedBefore()
    {
        try
        {
            if (!Directory.Exists(AppData.Folder)) return false;
            var started = System.Diagnostics.Process.GetCurrentProcess().StartTime;
            return Directory.EnumerateFiles(AppData.Folder, "*", SearchOption.AllDirectories)
                .Any(f => File.GetLastWriteTime(f) < started);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or InvalidOperationException) { return true; }
    }
}
