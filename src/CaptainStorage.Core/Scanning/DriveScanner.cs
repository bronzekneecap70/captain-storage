using System.Diagnostics;

namespace CaptainStorage.Core.Scanning;

/// <summary>
/// Reads the sizes of all files under a folder (normally a drive root). Read only: it opens no file and changes
/// nothing. Folders that Windows locks for normal users are counted as locked and skipped. Links to other places
/// (junctions, symbolic links) are not followed, so nothing is counted two times. Cloud-only files (for example
/// OneDrive files that are not on this PC) use no space here and are not counted.
/// </summary>
public sealed class DriveScanner
{
    /// <summary>How many of the biggest files the result keeps.</summary>
    public int KeepFiles { get; init; } = 500;

    // Windows file attributes for files that are only in the cloud (not stored on this drive).
    private const FileAttributes RecallOnOpen = (FileAttributes)0x40000;
    private const FileAttributes RecallOnDataAccess = (FileAttributes)0x400000;

    private static readonly EnumerationOptions Options = new()
    {
        IgnoreInaccessible = false,      // the scan counts a locked folder itself
        RecurseSubdirectories = false,
        ReturnSpecialDirectories = false,
        AttributesToSkip = 0,            // hidden and system files take space too
    };

    private PriorityQueue<FoundFile, long> _biggest = new();
    private long _files;
    private long _bytes;
    private int _folders;
    private int _locked;
    private int _cloudOnly;
    private Stopwatch _sinceReport = new();
    private IProgress<ScanProgress>? _progress;
    private CancellationToken _cancel;
    private bool _stopped;

    public ScanResult Scan(string root, IProgress<ScanProgress>? progress = null, CancellationToken cancel = default)
    {
        _biggest = new PriorityQueue<FoundFile, long>();
        _files = _bytes = 0;
        _folders = _locked = _cloudOnly = 0;
        _progress = progress;
        _cancel = cancel;
        _stopped = false;
        _sinceReport = Stopwatch.StartNew();
        var clock = Stopwatch.StartNew();
        var started = DateTime.Now;

        var tree = new FolderNode(root, root);
        ScanFolder(new DirectoryInfo(root), tree);

        var biggest = new List<FoundFile>(_biggest.Count);
        while (_biggest.TryDequeue(out var file, out _)) biggest.Add(file);
        biggest.Reverse();
        progress?.Report(new ScanProgress(_files, _bytes, _folders));

        return new ScanResult
        {
            Root = root,
            Tree = tree,
            BiggestFiles = biggest,
            FileCount = _files,
            LockedFolders = _locked,
            CloudOnlyFiles = _cloudOnly,
            Stopped = _stopped,
            Took = clock.Elapsed,
            When = started,
        };
    }

    private void ScanFolder(DirectoryInfo folder, FolderNode node)
    {
        if (_cancel.IsCancellationRequested) { _stopped = true; return; }
        _folders++;
        var subfolders = new List<DirectoryInfo>();
        try
        {
            foreach (var entry in folder.EnumerateFileSystemInfos("*", Options))
            {
                if (entry is DirectoryInfo sub)
                {
                    // Junctions and symbolic links point to another place: that place is counted where it really is.
                    if ((sub.Attributes & FileAttributes.ReparsePoint) == 0) subfolders.Add(sub);
                    continue;
                }
                if (entry is not FileInfo file) continue;
                var attributes = file.Attributes;
                if ((attributes & (FileAttributes.Offline | RecallOnOpen | RecallOnDataAccess)) != 0)
                {
                    _cloudOnly++;
                    continue;
                }
                long size;
                try { size = file.Length; }
                catch (IOException) { continue; }   // the file was removed while the scan ran
                node.OwnFiles += size;
                node.FileCount++;
                _files++;
                _bytes += size;
                Keep(new FoundFile(file.FullName, size, SafeTime(file), attributes));
                Report();
            }
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            node.Locked = true;
            _locked++;
        }

        node.Size = node.OwnFiles;
        var small = (Count: 0, Size: 0L);
        foreach (var sub in subfolders)
        {
            if (_cancel.IsCancellationRequested) { _stopped = true; break; }
            var child = new FolderNode(sub.FullName, sub.Name);
            ScanFolder(sub, child);
            node.Size += child.Size;
            node.FileCount += child.FileCount;
            if (child.Size >= FolderNode.KeepChildFrom || child.Locked) node._children.Add(child);
            else small = (small.Count + 1, small.Size + child.Size);
        }
        node._children.Sort((a, b) => b.Size.CompareTo(a.Size));
        node.SmallFolders = small;
    }

    private void Keep(FoundFile file)
    {
        if (_biggest.Count < KeepFiles) _biggest.Enqueue(file, file.Size);
        else if (file.Size > _biggest.Peek().Size) _biggest.EnqueueDequeue(file, file.Size);
    }

    private void Report()
    {
        if (_progress is null || _sinceReport.ElapsedMilliseconds < 150) return;
        _sinceReport.Restart();
        _progress.Report(new ScanProgress(_files, _bytes, _folders));
    }

    private static DateTime SafeTime(FileInfo file)
    {
        try { return file.LastWriteTime; }
        catch (IOException) { return DateTime.MinValue; }
    }
}
