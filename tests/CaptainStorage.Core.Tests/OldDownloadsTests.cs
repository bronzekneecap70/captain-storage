using CaptainStorage.Core.Cleanup;

namespace CaptainStorage.Core.Tests;

public static class OldDownloadsTests
{
    public static void ListsTopFilesOldestFirst()
    {
        var root = Path.Combine(Path.GetTempPath(), "captain-dl-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "unzipped"));
            File.WriteAllBytes(Path.Combine(root, "unzipped", "inner.txt"), new byte[5]);
            File.WriteAllBytes(Path.Combine(root, "new.zip"), new byte[10]);
            File.WriteAllBytes(Path.Combine(root, "old.pdf"), new byte[20]);
            File.WriteAllBytes(Path.Combine(root, "desktop.ini"), new byte[1]);
            var old = DateTime.Now.AddYears(-3);
            File.SetLastWriteTime(Path.Combine(root, "old.pdf"), old);
            File.SetCreationTime(Path.Combine(root, "old.pdf"), old);

            var files = OldDownloads.Find(root);
            Assert.Equal(3, files.Count, "files in subfolders too, no desktop.ini");
            Assert.Equal("old.pdf", files[0].Name, "oldest first");
            var inner = files.Single(f => f.Name == "inner.txt");
            Assert.Equal("in unzipped", OldDownloads.Where(inner.Path, root), "subfolder shown");
            Assert.Equal("", OldDownloads.Where(files[0].Path, root), "top file has no folder");
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    public static void MissingFolderGivesNothing()
    {
        Assert.Equal(0, OldDownloads.Find("/no/such/downloads").Count, "missing folder");
        Assert.Equal(0, OldDownloads.Find("").Count, "unknown folder");
    }

    public static void AgeIsPlainWords()
    {
        var now = new DateTime(2026, 12, 1, 9, 0, 0);
        Assert.Equal("today", OldDownloads.Age(now.AddHours(-2), now));
        Assert.Equal("yesterday", OldDownloads.Age(now.AddDays(-1), now));
        Assert.Equal("5 days ago", OldDownloads.Age(now.AddDays(-5), now));
        Assert.Equal("3 weeks ago", OldDownloads.Age(now.AddDays(-21), now));
        Assert.Equal("4 months ago", OldDownloads.Age(now.AddDays(-125), now));
        Assert.Equal("2 years ago", OldDownloads.Age(now.AddYears(-2).AddDays(-3), now));
    }
}
