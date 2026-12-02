using CaptainStorage.Core.Cleanup;

namespace CaptainStorage.Core.Tests;

public static class QuickCleanTests
{
    private static readonly DateTime Now = new(2026, 12, 1, 12, 0, 0);

    private static void Write(string path, int bytes, DateTime when)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, new byte[bytes]);
        File.SetLastWriteTime(path, when);
    }

    public static void FindsOnlyOldTempFilesDumpsAndInstallers()
    {
        var root = Path.Combine(Path.GetTempPath(), "captain-qc-" + Guid.NewGuid().ToString("N"));
        var local = Path.Combine(root, "Local");
        var temp = Path.Combine(local, "Temp");
        var downloads = Path.Combine(root, "Downloads");
        try
        {
            var old = Now.AddDays(-5);
            Write(Path.Combine(temp, "old.tmp"), 300, old);
            Write(Path.Combine(temp, "setup", "old-inner.log"), 200, old);
            Write(Path.Combine(temp, "new.tmp"), 999, Now.AddHours(-3));
            Write(Path.Combine(temp, ".net", "SomeApp", "native.dll"), 4000, old);
            Write(Path.Combine(local, "CrashDumps", "game.exe.123.dmp"), 500, Now);
            Write(Path.Combine(local, "CrashDumps", "readme.txt"), 5, old);
            Write(Path.Combine(downloads, "tool.msi"), 700, Now);
            Write(Path.Combine(downloads, "portable.exe"), 800, old);
            Write(Path.Combine(downloads, "photos", "inner.msi"), 900, old);

            var folders = new KnownFolders("", "", "", "", root, local, "", temp, downloads, "");
            var groups = QuickClean.Find(folders, Now);

            var tempGroup = groups.Single(g => g.Kind == CleanKind.TempFiles);
            Assert.Equal(2, tempGroup.Files.Count, "old temp files, also in subfolders, not Temp\\.net");
            Assert.Equal(500L, tempGroup.Size, "temp size");
            Assert.Equal("old.tmp", tempGroup.Files[0].Name, "biggest first");

            var dumps = groups.Single(g => g.Kind == CleanKind.CrashDumps);
            Assert.Equal(1, dumps.Files.Count, "only .dmp files");

            var installers = groups.Single(g => g.Kind == CleanKind.OldInstallers);
            Assert.Equal(1, installers.Files.Count, "only installers right in Downloads, no .exe");
            Assert.Equal("tool.msi", installers.Files[0].Name, "installer");
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    public static void MissingFoldersGiveEmptyGroups()
    {
        var folders = new KnownFolders("", "", "", "", "", "", "", "/no/such/folder", "", "");
        var groups = QuickClean.Find(folders, Now);
        Assert.Equal(3, groups.Count, "all groups shown");
        Assert.True(groups.All(g => g.Files.Count == 0 && g.Size == 0), "nothing found");
        Assert.True(groups.All(g => g.Title.Length > 0 && g.Help.Length > 0), "every group has a title and help");
    }
}
