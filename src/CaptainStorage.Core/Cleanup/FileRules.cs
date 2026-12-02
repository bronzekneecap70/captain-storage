using CaptainStorage.Core.Scanning;

namespace CaptainStorage.Core.Cleanup;

/// <summary>What the Captain thinks of a file.</summary>
public enum Verdict
{
    /// <summary>The program can make this file again, or it is a leftover. The user can still look first.</summary>
    Safe,
    /// <summary>The user's own file: the Captain cannot know if it is still needed.</summary>
    CheckFirst,
    /// <summary>Windows, a program or a game needs it. It cannot be ticked.</summary>
    Keep,
}

/// <summary>The verdict for one file and the reason in plain words (shown on hover).</summary>
public sealed record FileVerdict(Verdict Verdict, string Reason)
{
    public bool CanMove => Verdict != Verdict.Keep;
}

/// <summary>
/// The Windows folders the rules need. The app fills them from Windows; the tests use fixed paths.
/// An empty text means "not known on this PC".
/// </summary>
public sealed record KnownFolders(
    string Windows,
    string ProgramFiles,
    string ProgramFilesX86,
    string ProgramData,
    string UserProfile,
    string LocalAppData,
    string RoamingAppData,
    string Temp,
    string Downloads,
    string ThisProgram);

/// <summary>
/// Decides SAFE TO DELETE, CHECK FIRST or KEEP for a file. The rules only read the path, name, size,
/// attributes and date. They are careful: when the Captain is not sure, the answer is CHECK FIRST, and
/// anything that Windows, a program or a game needs is KEEP (it cannot be ticked).
/// </summary>
public sealed class FileRules(KnownFolders folders)
{
    private static readonly HashSet<string> WindowsRootFiles = new(StringComparer.OrdinalIgnoreCase)
    {
        "pagefile.sys", "hiberfil.sys", "swapfile.sys", "dumpstack.log", "dumpstack.log.tmp", "bootmgr", "bootnxt",
    };

    // Folder names (anywhere in the path) that belong to Windows, a recovery copy or the Recycle Bin.
    private static readonly HashSet<string> SystemFolderNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "$recycle.bin", "system volume information", "recovery", "$windows.~bt", "$windows.~ws", "windows.old",
        "$winreagent", "config.msi", "msocache",
    };

    // Game library folders: a game is removed with its launcher, never file by file.
    private static readonly string[][] GameFolders =
    {
        new[] { "steamapps" }, new[] { "steamlibrary" }, new[] { "epic games" }, new[] { "xboxgames" },
        new[] { "riot games" }, new[] { "battle.net" }, new[] { "gog galaxy", "games" }, new[] { "ubisoft game launcher" },
        new[] { "ea games" }, new[] { "origin games" }, new[] { "windowsapps" },
    };

    private static readonly HashSet<string> Installers = new(StringComparer.OrdinalIgnoreCase)
        { ".msi", ".msix", ".msixbundle", ".appx", ".appxbundle" };

    private static readonly HashSet<string> Videos = new(StringComparer.OrdinalIgnoreCase)
        { ".mp4", ".mkv", ".mov", ".avi", ".wmv", ".webm", ".m4v", ".flv", ".ts", ".m2ts" };

    private static readonly HashSet<string> Archives = new(StringComparer.OrdinalIgnoreCase)
        { ".zip", ".7z", ".rar", ".tar", ".gz", ".xz", ".bz2", ".zst" };

    private static readonly HashSet<string> DiskImages = new(StringComparer.OrdinalIgnoreCase)
        { ".iso", ".img", ".dmg", ".bin", ".cue" };

    private static readonly HashSet<string> VirtualDisks = new(StringComparer.OrdinalIgnoreCase)
        { ".vhd", ".vhdx", ".vmdk", ".vdi", ".qcow2", ".avhdx" };

    private static readonly HashSet<string> CrashDumps = new(StringComparer.OrdinalIgnoreCase) { ".dmp", ".mdmp", ".hdmp" };

    public FileVerdict Judge(FoundFile file) => Judge(file.Path, file.Attributes);

    public FileVerdict Judge(string path, FileAttributes attributes)
    {
        var name = PathText.NameOf(path);
        var ext = PathText.Extension(path);
        var parts = PathText.Parts(path);

        // ---- KEEP: Windows, programs, games and this program ----
        if (Under(path, folders.ThisProgram) || PathText.Same(path, folders.ThisProgram))
            return Keep("This is Captain Storage itself.");
        if (parts.Length == 2 && WindowsRootFiles.Contains(name))
            return Keep("Windows uses this file for memory or sleep. Windows makes it and removes it itself.");
        if (parts.Any(SystemFolderNames.Contains))
            return Keep("This belongs to Windows (a recovery copy, an update or the Recycle Bin). Only Windows should remove it.");
        if (Under(path, folders.Windows))
            return Keep("This is part of Windows. Windows needs it to work.");
        if (Under(path, folders.ProgramFiles) || Under(path, folders.ProgramFilesX86))
            return IsGame(parts)
                ? Keep("This is part of a game. To free its space, uninstall the game: see the Game Space tab.")
                : Keep("This is part of an installed program. To free its space, uninstall the program in Windows Settings > Apps.");
        if (IsGame(parts))
            return Keep("This is part of a game. To free its space, uninstall the game: see the Game Space tab.");
        if (Under(path, folders.ProgramData))
            return Keep("A program keeps its own data here. Removing it can break the program.");
        if ((attributes & FileAttributes.System) != 0)
            return Keep("Windows marks this as a system file. The Captain does not touch system files.");

        // ---- SAFE: leftovers that nobody needs again ----
        if (Under(path, folders.Temp))
            return Safe("A temporary file. Programs make these for a short time and do not need them later. A file that is in use stays where it is.");
        if (CrashDumps.Contains(ext))
            return Safe("A crash report (memory dump). It is only for finding the cause of an old crash.");
        if (Installers.Contains(ext) && Under(path, folders.Downloads))
            return Safe("An installer that you downloaded. The program is already installed or not needed. You can download it again.");

        // ---- KEEP: program data in the user folder (not temporary files) ----
        if (Under(path, folders.LocalAppData) || Under(path, folders.RoamingAppData))
            return Keep("A program keeps its own data here (settings, saves or caches). Removing it can break the program.");

        // ---- CHECK FIRST: the user's own files ----
        if (ext == ".exe" && Under(path, folders.Downloads))
            return Check("A program file that you downloaded. It is an installer or a program that runs without installing. Check first.");
        if (Installers.Contains(ext))
            return Check("An installer. Check that you do not need it any more.");
        if (Videos.Contains(ext))
            return Check("A video. Check that you do not need it, or that you have a copy somewhere else.");
        if (Archives.Contains(ext))
            return Check("A packed archive. Check that you do not need the files in it, or that you unpacked them.");
        if (DiskImages.Contains(ext))
            return Check("A disk image (a copy of a whole disc). Check that you do not need it.");
        if (VirtualDisks.Contains(ext))
            return Check("A virtual machine disk. Removing it removes everything in that virtual PC.");
        if (ext is ".bak" or ".old")
            return Check("A backup copy. Check that you have a newer backup.");
        return Check("Your own file. Only you know if you still need it.");
    }

    private static bool Under(string path, string folder) => folder.Length > 0 && PathText.IsUnder(path, folder);

    private static bool IsGame(string[] parts) =>
        GameFolders.Any(g => g.Length == 1
            ? parts.Contains(g[0])
            : Enumerable.Range(0, parts.Length - 1).Any(i => parts[i] == g[0] && parts[i + 1] == g[1]));

    private static FileVerdict Keep(string why) => new(Verdict.Keep, why);
    private static FileVerdict Safe(string why) => new(Verdict.Safe, why);
    private static FileVerdict Check(string why) => new(Verdict.CheckFirst, why);
}
