using CaptainStorage.Core.Scanning;

namespace CaptainStorage.Core.Cleanup;

/// <summary>The kinds of leftovers that Quick Clean looks for.</summary>
public enum CleanKind { TempFiles, CrashDumps, OldInstallers }

/// <summary>One group of leftovers (for example all old temporary files) and the files in it.</summary>
public sealed record CleanGroup(CleanKind Kind, IReadOnlyList<FoundFile> Files)
{
    public long Size => Files.Sum(f => f.Size);

    public string Title => Kind switch
    {
        CleanKind.TempFiles => "Temporary Files",
        CleanKind.CrashDumps => "Crash Reports",
        _ => "Old Installers",
    };

    public string Line => Kind switch
    {
        CleanKind.TempFiles => $"Left over by programs, older than {QuickClean.TempAgeDays} days.",
        CleanKind.CrashDumps => "Memory copies saved when a program crashed.",
        _ => "Setup packages in your Downloads folder.",
    };

    public string Help => Kind switch
    {
        CleanKind.TempFiles =>
            "Programs put work files in your Temp folder and often forget them. Only files that nothing changed for " +
            $"{QuickClean.TempAgeDays} days are listed, so files in use now are left alone.",
        CleanKind.CrashDumps =>
            "When a program crashes, Windows can save a copy of its memory to help the maker find the bug. " +
            "You do not need them unless a support team asked you to send one.",
        _ =>
            "Installer packages (.msi, .msix, .appx) in your Downloads folder. The program is already installed or can be " +
            "downloaded again. Setup .exe files are not listed: an .exe can be a program that runs without installing.",
    };
}

/// <summary>
/// Finds leftovers that are safe to move to the Recycle Bin without a full drive scan: old temporary files,
/// crash reports and installer packages in Downloads. Read only. Links and cloud-only files are skipped.
/// </summary>
public static class QuickClean
{
    public const int TempAgeDays = 2;

    private const FileAttributes RecallOnOpen = (FileAttributes)0x40000;
    private const FileAttributes RecallOnDataAccess = (FileAttributes)0x400000;
    private const FileAttributes NotLocal = FileAttributes.Offline | RecallOnOpen | RecallOnDataAccess;

    private static readonly HashSet<string> InstallerTypes = new(StringComparer.OrdinalIgnoreCase)
        { ".msi", ".msix", ".msixbundle", ".appx", ".appxbundle" };

    private static readonly HashSet<string> DumpTypes = new(StringComparer.OrdinalIgnoreCase) { ".dmp", ".mdmp", ".hdmp" };

    public static IReadOnlyList<CleanGroup> Find(KnownFolders folders, DateTime now, CancellationToken cancel = default)
    {
        var groups = new List<CleanGroup>
        {
            new(CleanKind.TempFiles, Files(folders.Temp, recurse: true, cancel,
                f => now - f.LastWrite >= TimeSpan.FromDays(TempAgeDays) && !Same(f.Path, folders.ThisProgram)
                     && !InDotNetFolder(f.Path, folders.Temp))),
            new(CleanKind.CrashDumps, Files(Join(folders.LocalAppData, "CrashDumps"), recurse: false, cancel,
                f => DumpTypes.Contains(PathText.Extension(f.Path)))),
            new(CleanKind.OldInstallers, Files(folders.Downloads, recurse: false, cancel,
                f => InstallerTypes.Contains(PathText.Extension(f.Path)))),
        };
        return groups;
    }

    private static bool Same(string a, string b) => b.Length > 0 && PathText.Same(a, b);

    /// <summary>
    /// Temp\.net holds the unpacked parts of single-file .NET programs (this one too). A running program may still
    /// need them, so Quick Clean leaves that folder alone.
    /// </summary>
    private static bool InDotNetFolder(string path, string temp)
    {
        if (temp.Length == 0) return false;
        var dotNet = Path.Combine(temp, ".net") + Path.DirectorySeparatorChar;
        return path.StartsWith(dotNet, StringComparison.OrdinalIgnoreCase);
    }

    private static string Join(string folder, string name) => folder.Length == 0 ? "" : Path.Combine(folder, name);

    private static List<FoundFile> Files(string root, bool recurse, CancellationToken cancel, Func<FoundFile, bool> keep)
    {
        var found = new List<FoundFile>();
        if (root.Length == 0 || !Directory.Exists(root)) return found;
        var options = new EnumerationOptions
        {
            IgnoreInaccessible = true,
            RecurseSubdirectories = false,
            ReturnSpecialDirectories = false,
            AttributesToSkip = 0,
        };
        var folders = new Stack<DirectoryInfo>();
        folders.Push(new DirectoryInfo(root));
        while (folders.Count > 0)
        {
            cancel.ThrowIfCancellationRequested();
            var folder = folders.Pop();
            IEnumerable<FileSystemInfo> entries;
            try { entries = folder.EnumerateFileSystemInfos("*", options).ToList(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { continue; }
            foreach (var entry in entries)
            {
                // Junctions and symbolic links are never followed or moved.
                if ((entry.Attributes & FileAttributes.ReparsePoint) != 0) continue;
                if (entry is DirectoryInfo sub)
                {
                    if (recurse) folders.Push(sub);
                    continue;
                }
                if (entry is not FileInfo file || (file.Attributes & (NotLocal | FileAttributes.System)) != 0) continue;
                long size;
                try { size = file.Length; }
                catch (IOException) { continue; }
                var item = new FoundFile(file.FullName, size, file.LastWriteTime, file.Attributes);
                if (keep(item)) found.Add(item);
            }
        }
        found.Sort((a, b) => b.Size.CompareTo(a.Size));
        return found;
    }
}
