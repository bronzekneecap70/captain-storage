using System.IO;
using System.Runtime.InteropServices;
using CaptainStorage.Core.Cleanup;

namespace CaptainStorage.App.Services;

/// <summary>Reads the Windows folders that the file rules need. Read only.</summary>
public static class PcFolders
{
    private static readonly Guid DownloadsId = new("374DE290-123F-4565-9164-39C4925E467B");

    [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
    private static extern int SHGetKnownFolderPath(in Guid id, uint flags, IntPtr token, out IntPtr path);

    public static KnownFolders Read() => new(
        Windows: Folder(Environment.SpecialFolder.Windows),
        ProgramFiles: Folder(Environment.SpecialFolder.ProgramFiles),
        ProgramFilesX86: Folder(Environment.SpecialFolder.ProgramFilesX86),
        ProgramData: Folder(Environment.SpecialFolder.CommonApplicationData),
        UserProfile: Folder(Environment.SpecialFolder.UserProfile),
        LocalAppData: Folder(Environment.SpecialFolder.LocalApplicationData),
        RoamingAppData: Folder(Environment.SpecialFolder.ApplicationData),
        Temp: Path.GetTempPath().TrimEnd('\\'),
        Downloads: Downloads(),
        ThisProgram: Environment.ProcessPath ?? "");

    private static string Folder(Environment.SpecialFolder folder) => Environment.GetFolderPath(folder);

    /// <summary>The Downloads folder (the user can move it, so it is read from Windows).</summary>
    public static string Downloads()
    {
        try
        {
            if (SHGetKnownFolderPath(DownloadsId, 0, IntPtr.Zero, out var p) == 0)
            {
                var path = Marshal.PtrToStringUni(p) ?? "";
                Marshal.FreeCoTaskMem(p);
                return path;
            }
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }
        return Path.Combine(Folder(Environment.SpecialFolder.UserProfile), "Downloads");
    }
}
