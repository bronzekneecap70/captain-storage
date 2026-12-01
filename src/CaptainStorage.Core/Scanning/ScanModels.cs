namespace CaptainStorage.Core.Scanning;

/// <summary>One file that the scan found.</summary>
public sealed record FoundFile(string Path, long Size, DateTime LastWrite, FileAttributes Attributes)
{
    public string Name => PathText.NameOf(Path);
    public string Folder => PathText.FolderOf(Path);
}

/// <summary>Where the scan is now. Sent a few times each second.</summary>
public sealed record ScanProgress(long Files, long Bytes, int Folders);

/// <summary>
/// One folder and its size (all files in it and in its subfolders). Small subfolders (under
/// <see cref="FolderNode.KeepChildFrom"/>) are not kept one by one; they are added up in <see cref="SmallFolders"/>.
/// </summary>
public sealed class FolderNode
{
    /// <summary>Subfolders smaller than this are added up as "smaller folders", so a big drive does not use much memory.</summary>
    public const long KeepChildFrom = 1024 * 1024;

    public FolderNode(string path, string name)
    {
        Path = path;
        Name = name;
    }

    public string Path { get; }
    public string Name { get; }

    /// <summary>All files in this folder and its subfolders.</summary>
    public long Size { get; internal set; }

    /// <summary>The files directly in this folder (not in subfolders).</summary>
    public long OwnFiles { get; internal set; }

    public long FileCount { get; internal set; }

    /// <summary>The scan could not open this folder (no permission). Its size is unknown, not zero.</summary>
    public bool Locked { get; internal set; }

    /// <summary>The kept subfolders, biggest first.</summary>
    public IReadOnlyList<FolderNode> Children => _children;

    /// <summary>Subfolders that were too small to keep one by one: how many, and their total size.</summary>
    public (int Count, long Size) SmallFolders { get; internal set; }

    internal readonly List<FolderNode> _children = new();
}

/// <summary>The result of one drive scan. Nothing on the drive was changed.</summary>
public sealed class ScanResult
{
    public required string Root { get; init; }
    public required FolderNode Tree { get; init; }

    private readonly List<FoundFile> _biggest = new();
    private readonly HashSet<string> _forgotten = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>The biggest files, biggest first.</summary>
    public required IReadOnlyList<FoundFile> BiggestFiles
    {
        get => _biggest;
        init { _biggest.Clear(); _biggest.AddRange(value); }
    }

    public long TotalBytes => Tree.Size;
    public required long FileCount { get; set; }

    /// <summary>Folders the scan could not open (Windows locks some folders for normal users).</summary>
    public required int LockedFolders { get; init; }

    /// <summary>Files in the cloud only (OneDrive and others): they use no space on this drive and are not counted.</summary>
    public required int CloudOnlyFiles { get; init; }

    /// <summary>The user stopped the scan, or it ran out of time. The numbers are then a part of the drive.</summary>
    public required bool Stopped { get; init; }

    public required TimeSpan Took { get; init; }
    public required DateTime When { get; init; }

    /// <summary>
    /// Takes files out of the result after they were moved to the Recycle Bin: out of the file list, and their size
    /// out of every folder above them. The rest of the result stays as it was scanned.
    /// </summary>
    public void Forget(IEnumerable<FoundFile> files)
    {
        // Matched by path, because another page (Quick Clean, Old Downloads) may have read the same file with
        // another date. Files outside this drive are skipped.
        foreach (var moved in files)
        {
            if (!PathText.IsUnder(moved.Path, Root) || !_forgotten.Add(PathText.Trim(moved.Path.Replace('/', '\\')))) continue;
            var i = _biggest.FindIndex(b => PathText.Same(b.Path, moved.Path));
            var file = moved;
            if (i >= 0)
            {
                file = _biggest[i];
                _biggest.RemoveAt(i);
            }
            FileCount--;
            var node = Tree;
            while (true)
            {
                node.Size -= file.Size;
                node.FileCount--;
                var next = node.Children.FirstOrDefault(c => PathText.IsUnder(file.Path, c.Path));
                if (next is null)
                {
                    if (PathText.Same(PathText.FolderOf(file.Path), node.Path)) node.OwnFiles -= file.Size;
                    break;
                }
                node = next;
            }
        }
    }

    /// <summary>The folder at a path, or null when it is not in the tree (too small, or not scanned).</summary>
    public FolderNode? Find(string path)
    {
        var node = Tree;
        if (PathText.Same(path, Tree.Path)) return node;
        if (!PathText.IsUnder(path, Tree.Path)) return null;
        while (true)
        {
            var next = node.Children.FirstOrDefault(c => PathText.Same(c.Path, path) || PathText.IsUnder(path, c.Path));
            if (next is null) return null;
            if (PathText.Same(next.Path, path)) return next;
            node = next;
        }
    }
}
