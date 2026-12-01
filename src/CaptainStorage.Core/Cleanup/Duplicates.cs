using System.Security.Cryptography;
using CaptainStorage.Core.Scanning;

namespace CaptainStorage.Core.Cleanup;

/// <summary>Two or more files with exactly the same content. Copies are oldest first.</summary>
public sealed record DuplicateGroup(IReadOnlyList<FoundFile> Copies)
{
    public long Size => Copies[0].Size;

    /// <summary>The space that the extra copies use (all copies but one).</summary>
    public long Extra => Size * (Copies.Count - 1);
}

/// <summary>How far the duplicate search is: files listed, then files compared.</summary>
public sealed record DuplicateProgress(long FilesListed, int Compared, int ToCompare);

/// <summary>
/// Finds files with the same content in a folder and its subfolders. Read only. Only files of 1 MB and more are
/// compared (small copies free little space). Files are first grouped by size, then by a fingerprint of the first
/// 64 KB, and only then by a SHA-256 of the whole file, so most files are never read at all.
/// Links, cloud-only files and system files are skipped. A file that cannot be read is left out.
/// </summary>
public sealed class DuplicateFinder
{
    public const long MinSize = 1024 * 1024;
    public const int MaxGroups = 300;
    private const int HeadBytes = 64 * 1024;

    private const FileAttributes RecallOnOpen = (FileAttributes)0x40000;
    private const FileAttributes RecallOnDataAccess = (FileAttributes)0x400000;
    private const FileAttributes Skip = FileAttributes.Offline | RecallOnOpen | RecallOnDataAccess |
                                        FileAttributes.ReparsePoint | FileAttributes.System;

    private static readonly EnumerationOptions Options = new()
    {
        IgnoreInaccessible = true,
        RecurseSubdirectories = false,
        ReturnSpecialDirectories = false,
        AttributesToSkip = 0,
    };

    /// <param name="root">The folder to search.</param>
    /// <param name="skipFolder">True for a folder that must not be searched (for example program data).</param>
    public IReadOnlyList<DuplicateGroup> Find(string root, Func<string, bool>? skipFolder = null,
        IProgress<DuplicateProgress>? progress = null, CancellationToken cancel = default)
    {
        var bySize = new Dictionary<long, List<FoundFile>>();
        long listed = 0;
        var lastReport = DateTime.UtcNow;
        var folders = new Stack<DirectoryInfo>();
        if (Directory.Exists(root)) folders.Push(new DirectoryInfo(root));
        while (folders.Count > 0)
        {
            cancel.ThrowIfCancellationRequested();
            var folder = folders.Pop();
            List<FileSystemInfo> entries;
            try { entries = folder.EnumerateFileSystemInfos("*", Options).ToList(); }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException) { continue; }
            foreach (var entry in entries)
            {
                if ((entry.Attributes & Skip) != 0) continue;
                if (entry is DirectoryInfo sub)
                {
                    if (skipFolder?.Invoke(sub.FullName) != true) folders.Push(sub);
                    continue;
                }
                if (entry is not FileInfo file) continue;
                long size;
                try { size = file.Length; }
                catch (IOException) { continue; }
                listed++;
                if (size < MinSize) continue;
                if (!bySize.TryGetValue(size, out var list)) bySize[size] = list = new List<FoundFile>();
                list.Add(new FoundFile(file.FullName, size, file.LastWriteTime, file.Attributes));
            }
            if (progress is not null && DateTime.UtcNow - lastReport > TimeSpan.FromMilliseconds(150))
            {
                progress.Report(new DuplicateProgress(listed, 0, 0));
                lastReport = DateTime.UtcNow;
            }
        }

        var sameSize = bySize.Values.Where(l => l.Count > 1).ToList();
        var toCompare = sameSize.Sum(l => l.Count);
        var compared = 0;
        var groups = new List<DuplicateGroup>();
        foreach (var candidates in sameSize)
        {
            // Step 1: the first 64 KB. Step 2: the whole file, only when step 1 matched.
            foreach (var sameHead in GroupBy(candidates, f => Hash(f.Path, HeadBytes), cancel))
            {
                var whole = sameHead[0].Size <= HeadBytes ? new[] { sameHead } : GroupBy(sameHead, f => Hash(f.Path, long.MaxValue), cancel);
                foreach (var same in whole)
                    groups.Add(new DuplicateGroup(same.OrderBy(f => f.LastWrite).ThenBy(f => f.Path, StringComparer.OrdinalIgnoreCase).ToList()));
            }
            compared += candidates.Count;
            if (progress is not null && DateTime.UtcNow - lastReport > TimeSpan.FromMilliseconds(150))
            {
                progress.Report(new DuplicateProgress(listed, compared, toCompare));
                lastReport = DateTime.UtcNow;
            }
        }
        progress?.Report(new DuplicateProgress(listed, toCompare, toCompare));
        return groups.OrderByDescending(g => g.Extra).Take(MaxGroups).ToList();
    }

    /// <summary>Groups files by a key; files whose key cannot be read are dropped. Only groups of 2+ are returned.</summary>
    private static IEnumerable<List<FoundFile>> GroupBy(IEnumerable<FoundFile> files, Func<FoundFile, string?> key, CancellationToken cancel)
    {
        var map = new Dictionary<string, List<FoundFile>>();
        foreach (var f in files)
        {
            cancel.ThrowIfCancellationRequested();
            if (key(f) is not { } k) continue;
            if (!map.TryGetValue(k, out var list)) map[k] = list = new List<FoundFile>();
            list.Add(f);
        }
        return map.Values.Where(l => l.Count > 1);
    }

    /// <summary>SHA-256 of the first <paramref name="bytes"/> bytes, or null when the file cannot be read.</summary>
    private static string? Hash(string path, long bytes)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 1 << 16);
            using var sha = SHA256.Create();
            var buffer = new byte[1 << 16];
            long left = bytes;
            int read;
            while (left > 0 && (read = stream.Read(buffer, 0, (int)Math.Min(buffer.Length, left))) > 0)
            {
                sha.TransformBlock(buffer, 0, read, null, 0);
                left -= read;
            }
            sha.TransformFinalBlock(Array.Empty<byte>(), 0, 0);
            return Convert.ToHexString(sha.Hash!);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { return null; }
    }
}
