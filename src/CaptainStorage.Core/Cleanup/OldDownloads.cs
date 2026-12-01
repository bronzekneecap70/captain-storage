using CaptainStorage.Core.Scanning;

namespace CaptainStorage.Core.Cleanup;

/// <summary>
/// The files right in the Downloads folder, oldest first. The date is the later of "created" (when the file was
/// downloaded) and "last changed", so a file that was used again is not called old. Read only. Subfolders, links
/// and cloud-only files are left out.
/// </summary>
public static class OldDownloads
{
    private const FileAttributes RecallOnOpen = (FileAttributes)0x40000;
    private const FileAttributes RecallOnDataAccess = (FileAttributes)0x400000;
    private const FileAttributes Skip = FileAttributes.Offline | RecallOnOpen | RecallOnDataAccess |
                                        FileAttributes.ReparsePoint | FileAttributes.System;

    /// <summary>Each file with its date in <see cref="FoundFile.LastWrite"/>, oldest first.</summary>
    public static IReadOnlyList<FoundFile> Find(string downloads)
    {
        var found = new List<FoundFile>();
        if (string.IsNullOrEmpty(downloads) || !Directory.Exists(downloads)) return found;
        var options = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = false, AttributesToSkip = 0 };
        try
        {
            foreach (var file in new DirectoryInfo(downloads).EnumerateFiles("*", options))
            {
                if ((file.Attributes & Skip) != 0) continue;
                // desktop.ini is the folder's own look, not a download.
                if (string.Equals(file.Name, "desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                try
                {
                    var when = file.CreationTime > file.LastWriteTime ? file.CreationTime : file.LastWriteTime;
                    found.Add(new FoundFile(file.FullName, file.Length, when, file.Attributes));
                }
                catch (IOException) { }
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
        found.Sort((a, b) => a.LastWrite.CompareTo(b.LastWrite));
        return found;
    }

    /// <summary>"today", "yesterday", "5 days ago", "3 weeks ago", "4 months ago", "2 years ago".</summary>
    public static string Age(DateTime when, DateTime now)
    {
        var days = (int)Math.Floor((now.Date - when.Date).TotalDays);
        if (days <= 0) return "today";
        if (days == 1) return "yesterday";
        if (days < 14) return $"{days} days ago";
        if (days < 60) return $"{days / 7} weeks ago";
        if (days < 730) return $"{days / 30} months ago";
        return $"{days / 365} years ago";
    }
}
