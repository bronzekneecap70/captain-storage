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
