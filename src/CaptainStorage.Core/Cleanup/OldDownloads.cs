using CaptainStorage.Core.Scanning;

namespace CaptainStorage.Core.Cleanup;

/// <summary>
/// The files in the Downloads folder and its subfolders (many people sort downloads into folders), oldest first.
/// The date is the later of "created" (when the file was downloaded) and "last changed", so a file that was used
/// again is not called old. Read only. Links and cloud-only files are left out.
/// </summary>
public static class OldDownloads
{
    private const FileAttributes RecallOnOpen = (FileAttributes)0x40000;
    private const FileAttributes RecallOnDataAccess = (FileAttributes)0x400000;
    private const FileAttributes Skip = FileAttributes.Offline | RecallOnOpen | RecallOnDataAccess |
                                        FileAttributes.ReparsePoint | FileAttributes.System;

    /// <summary>Each file with its date in <see cref="FoundFile.LastWrite"/>, oldest first.</summary>
    /// <summary>At most this many files are listed (the oldest ones), so a huge Downloads folder stays quick.</summary>
    public const int MaxFiles = 5000;

    public static IReadOnlyList<FoundFile> Find(string downloads)
    {
        var found = new List<FoundFile>();
        if (string.IsNullOrEmpty(downloads) || !Directory.Exists(downloads)) return found;
        var options = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = false, AttributesToSkip = 0 };
        var folders = new Stack<DirectoryInfo>();
        folders.Push(new DirectoryInfo(downloads));
        while (folders.Count > 0)
        {
            var folder = folders.Pop();
            List<FileSystemInfo> entries;
            try { entries = folder.EnumerateFileSystemInfos("*", options).ToList(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { continue; }
            foreach (var entry in entries)
            {
                if ((entry.Attributes & Skip) != 0) continue;
                if (entry is DirectoryInfo sub) { folders.Push(sub); continue; }
                if (entry is not FileInfo file) continue;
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
        found.Sort((a, b) => a.LastWrite.CompareTo(b.LastWrite));
        return found.Count > MaxFiles ? found.Take(MaxFiles).ToList() : found;
    }

    /// <summary>"in Installers" for a file in a subfolder of Downloads, "" for a file right in Downloads.</summary>
    public static string Where(string path, string downloads)
    {
        var folder = PathText.FolderOf(path);
        if (!PathText.IsUnder(folder, downloads)) return "";
        var rest = folder.Replace('/', '\\')[(PathText.Trim(downloads).Length + 1)..];
        return "in " + rest;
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
