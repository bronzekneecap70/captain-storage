using System.IO;
using System.Runtime.InteropServices;

namespace CaptainStorage.App.Services;

/// <summary>Why a file was not moved.</summary>
public enum MoveProblem { None, Gone, InUse, NoRecycleBin, TooBig, Refused, Failed }

public sealed record MoveResult(string Path, long Size, MoveProblem Problem);

/// <summary>
/// Moves files to the Windows Recycle Bin, the same way File Explorer does, so the user can restore them.
/// The program NEVER deletes a file for good. Before a move it checks the Recycle Bin settings of the drive (read
/// only): a drive without a bin, a bin that deletes at once, or a file bigger than the bin is not touched. As a last
/// guard, Windows is told to warn before it would delete anything for good (the user can then answer No).
/// </summary>
public static class RecycleBin
{
    private const uint FO_DELETE = 0x0003;
    private const ushort FOF_SILENT = 0x0004;
    private const ushort FOF_NOCONFIRMATION = 0x0010;
    private const ushort FOF_ALLOWUNDO = 0x0040;
    private const ushort FOF_NOERRORUI = 0x0400;
    private const ushort FOF_WANTNUKEWARNING = 0x4000;

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct SHFILEOPSTRUCT
    {
        public IntPtr hwnd;
        public uint wFunc;
        public string pFrom;
        public string? pTo;
        public ushort fFlags;
        [MarshalAs(UnmanagedType.Bool)] public bool fAnyOperationsAborted;
        public IntPtr hNameMappings;
        public string? lpszProgressTitle;
    }

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHFileOperation(ref SHFILEOPSTRUCT op);

    /// <summary>Only fixed (internal) drives have a Recycle Bin. USB sticks, network and CD drives do not.</summary>
    public static bool HasRecycleBin(string path)
    {
        try
        {
            var root = Path.GetPathRoot(path);
            return root is not null && !root.StartsWith(@"\\") && new DriveInfo(root).DriveType == DriveType.Fixed;
        }
        catch (ArgumentException) { return false; }
    }

    /// <summary>Moves one file. Runs on the UI thread (Windows may show its own warning window).</summary>
    public static MoveResult Move(IntPtr owner, string path, long size)
    {
        if (!File.Exists(path)) return new MoveResult(path, size, MoveProblem.Gone);
        if (!HasRecycleBin(path)) return new MoveResult(path, size, MoveProblem.NoRecycleBin);
        var (deletesAtOnce, maxBytes) = BinSettings(path);
        if (deletesAtOnce) return new MoveResult(path, size, MoveProblem.NoRecycleBin);
        if (maxBytes is { } max && size > max) return new MoveResult(path, size, MoveProblem.TooBig);

        var op = new SHFILEOPSTRUCT
        {
            hwnd = owner,
            wFunc = FO_DELETE,
            pFrom = path + "\0\0",   // the list ends with two zero characters
            // ALLOWUNDO = to the Recycle Bin. WANTNUKEWARNING = Windows asks first if it cannot recycle the file.
            fFlags = FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_WANTNUKEWARNING,
        };
        var code = SHFileOperation(ref op);
        if (op.fAnyOperationsAborted) return new MoveResult(path, size, MoveProblem.Refused);
        if (code == 0 && !File.Exists(path)) return new MoveResult(path, size, MoveProblem.None);
        // 0x20 = ERROR_SHARING_VIOLATION, 0x21 = ERROR_LOCK_VIOLATION, 0x05 = access denied: the file is open or locked.
        return new MoveResult(path, size, code is 0x20 or 0x21 or 0x05 or 0x78 ? MoveProblem.InUse : MoveProblem.Failed);
    }

    /// <summary>
    /// Moves many small files (Quick Clean) in batches, which is much faster than one by one. Files that a batch
    /// leaves behind (open in a program) are tried one more time on their own, so one locked file does not stop
    /// the others. Windows shows no error windows here; the result says what was not moved.
    /// </summary>
    public static List<MoveResult> MoveMany(IntPtr owner, IReadOnlyList<(string Path, long Size)> files)
    {
        var results = new List<MoveResult>();
        var ready = new List<(string Path, long Size)>();
        // The Recycle Bin settings are read one time per drive, not per file.
        var bins = new Dictionary<string, (bool Ok, long? MaxBytes)>(StringComparer.OrdinalIgnoreCase);
        foreach (var f in files)
        {
            if (!File.Exists(f.Path)) { results.Add(new MoveResult(f.Path, f.Size, MoveProblem.Gone)); continue; }
            var root = Path.GetPathRoot(f.Path) ?? "";
            if (!bins.TryGetValue(root, out var bin))
            {
                if (!HasRecycleBin(f.Path)) bin = (false, null);
                else
                {
                    var (deletesAtOnce, maxBytes) = BinSettings(f.Path);
                    bin = (!deletesAtOnce, maxBytes);
                }
                bins[root] = bin;
            }
            if (!bin.Ok) results.Add(new MoveResult(f.Path, f.Size, MoveProblem.NoRecycleBin));
            // A file bigger than the bin would be deleted for good, so it is not touched.
            else if (bin.MaxBytes is { } max && f.Size > max) results.Add(new MoveResult(f.Path, f.Size, MoveProblem.TooBig));
            // A file that a program has open cannot be moved. Finding it first (a quick test open) keeps it out of
            // the batches: Windows is slow when a batch hits an open file.
            else if (IsOpenElsewhere(f.Path)) results.Add(new MoveResult(f.Path, f.Size, MoveProblem.InUse));
            else ready.Add(f);
        }

        const int batch = 100;
        var left = new List<(string Path, long Size)>();
        for (var i = 0; i < ready.Count; i += batch)
        {
            var part = ready.Skip(i).Take(batch).ToList();
            var aborted = Run(owner, part.Select(p => p.Path));
            foreach (var f in part)
            {
                if (!File.Exists(f.Path)) results.Add(new MoveResult(f.Path, f.Size, MoveProblem.None));
                else left.Add(f);
            }
            // With no error windows, Windows also reports "aborted" for one file it could not move. The files that
            // are still there get one more try on their own below, so the rest of the list still moves.
        }
        foreach (var f in left)
        {
            var cancelled = Run(owner, new[] { f.Path });
            results.Add(new MoveResult(f.Path, f.Size,
                !File.Exists(f.Path) ? MoveProblem.None : cancelled ? MoveProblem.Refused : MoveProblem.InUse));
        }
        return results;
    }

    /// <summary>True when another program has the file open so that it cannot be moved. Opens nothing for writing.</summary>
    private static bool IsOpenElsewhere(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, 1);
            return false;
        }
        catch (IOException) { return true; }
        catch (UnauthorizedAccessException) { return false; }   // Windows decides in the move itself
    }

    /// <summary>One Windows "delete to Recycle Bin" call for a list of files. True when the user cancelled.</summary>
    private static bool Run(IntPtr owner, IEnumerable<string> paths)
    {
        var op = new SHFILEOPSTRUCT
        {
            hwnd = owner,
            wFunc = FO_DELETE,
            pFrom = string.Join("\0", paths) + "\0\0",
            fFlags = FOF_ALLOWUNDO | FOF_NOCONFIRMATION | FOF_SILENT | FOF_NOERRORUI | FOF_WANTNUKEWARNING,
        };
        SHFileOperation(ref op);
        return op.fAnyOperationsAborted;
    }

    /// <summary>
    /// Undo: puts files that this program moved back where they were, with the Recycle Bin's own Restore
    /// (the same as right-click > Restore in the Recycle Bin). A file is matched by its old folder, name and size.
    /// Returns the files that are back. Files that the user already emptied or restored are skipped.
    /// </summary>
    public static List<string> Restore(IReadOnlyCollection<(string Path, long Size)> files)
    {
        var restored = new List<string>();
        var wanted = files.Where(f => !File.Exists(f.Path)).ToList();
        if (wanted.Count == 0) return restored;
        try
        {
            var type = Type.GetTypeFromProgID("Shell.Application");
            if (type is null) return restored;
            dynamic shell = Activator.CreateInstance(type)!;
            dynamic bin = shell.NameSpace(10);   // 10 = the Recycle Bin
            if (bin is null) return restored;
            // Read each Recycle Bin entry one time: old folder, shown name and size.
            var items = new List<(string From, string Name, long Size, dynamic Item)>();
            foreach (dynamic item in bin.Items())
            {
                try
                {
                    var from = ((string)(item.ExtendedProperty("System.Recycle.DeletedFrom") ?? "")).TrimEnd('\\');
                    string shown = item.Name;
                    // FolderItem.Size is 32-bit and wrong for files over 2 GB; System.Size is the full 64-bit size.
                    object? full = null;
                    try { full = item.ExtendedProperty("System.Size"); }
                    catch (Exception e) when (e is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { }
                    long length = Convert.ToInt64(full ?? (object)item.Size);
                    items.Add((from, shown, length, item));
                }
                catch (Exception bad) when (bad is COMException or InvalidCastException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { }
            }
            foreach (var (path, size) in wanted)
            {
                var folder = (Path.GetDirectoryName(path) ?? "").TrimEnd('\\');
                var name = Path.GetFileName(path);
                var plain = Path.GetFileNameWithoutExtension(path);
                var i = items.FindIndex(it => it.Size == size &&
                    string.Equals(it.From, folder, StringComparison.OrdinalIgnoreCase) &&
                    (string.Equals(it.Name, name, StringComparison.OrdinalIgnoreCase) || string.Equals(it.Name, plain, StringComparison.OrdinalIgnoreCase)));
                if (i < 0) continue;
                var entry = items[i].Item;
                items.RemoveAt(i);
                try { entry.InvokeVerb("undelete"); }
                catch (Exception bad) when (bad is COMException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException) { continue; }
                if (File.Exists(path)) restored.Add(path);
            }
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException or Microsoft.CSharp.RuntimeBinder.RuntimeBinderException)
        {
            Log.Warn("undo", "Recycle Bin restore failed: " + ex.GetType().Name);
        }
        return restored;
    }

    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern bool GetVolumeNameForVolumeMountPoint(string mountPoint, System.Text.StringBuilder name, int length);

    /// <summary>
    /// The Recycle Bin settings of the file's drive, read from the registry (read only): "Don't move files to the
    /// Recycle Bin" (deletes at once) and the maximum size. Null size = not known (Windows then uses its default).
    /// </summary>
    public static (bool DeletesAtOnce, long? MaxBytes) BinSettings(string path)
    {
        try
        {
            var root = Path.GetPathRoot(path);
            if (root is null) return (false, null);
            var name = new System.Text.StringBuilder(64);
            if (!GetVolumeNameForVolumeMountPoint(root, name, name.Capacity)) return (false, null);
            // "\\?\Volume{guid}\" -> "{guid}"
            var volume = name.ToString();
            var start = volume.IndexOf('{');
            var end = volume.IndexOf('}');
            if (start < 0 || end < start) return (false, null);
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Explorer\BitBucket\Volume\" + volume[start..(end + 1)]);
            if (key is null) return (false, null);
            var nuke = key.GetValue("NukeOnDelete") is int n && n != 0;
            long? max = key.GetValue("MaxCapacity") is int mb && mb > 0 ? mb * 1024L * 1024L : null;
            return (nuke, max);
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException or ArgumentException)
        {
            return (false, null);
        }
    }

    public static string Explain(MoveProblem problem) => problem switch
    {
        MoveProblem.Gone => "It was already gone.",
        MoveProblem.InUse => "A program has it open, or Windows locks it.",
        MoveProblem.NoRecycleBin => "This drive has no Recycle Bin, so the Captain did not touch it.",
        MoveProblem.TooBig => "It is bigger than the Recycle Bin of this drive, so the Captain did not touch it.",
        MoveProblem.Refused => "Windows could not put it in the Recycle Bin, and it was not deleted.",
        _ => "Windows could not move it.",
    };
}
