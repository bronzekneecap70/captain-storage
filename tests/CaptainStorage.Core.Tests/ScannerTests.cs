using CaptainStorage.Core.Scanning;

namespace CaptainStorage.Core.Tests;

public static class ScannerTests
{
    private static string MakeTree()
    {
        var root = Path.Combine(Path.GetTempPath(), "captain-test-" + Guid.NewGuid().ToString("N"));
        Write(Path.Combine(root, "big", "huge.bin"), 3 * 1024 * 1024);
        Write(Path.Combine(root, "big", "inner", "mid.bin"), 2 * 1024 * 1024);
        Write(Path.Combine(root, "small", "a.txt"), 10);
        Write(Path.Combine(root, "small", "b.txt"), 20);
        Write(Path.Combine(root, "top.bin"), 1024);
        Directory.CreateDirectory(Path.Combine(root, "empty"));
        return root;
    }

    private static void Write(string path, int bytes)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllBytes(path, new byte[bytes]);
    }

    public static void CountsEveryFileAndFolderSize()
    {
        var root = MakeTree();
        try
        {
            var result = new DriveScanner().Scan(root);
            Assert.Equal(5L, result.FileCount, "files");
            Assert.Equal(3L * 1024 * 1024 + 2 * 1024 * 1024 + 30 + 1024, result.TotalBytes, "bytes");
            Assert.Equal("huge.bin", result.BiggestFiles[0].Name, "biggest first");
            Assert.Equal("mid.bin", result.BiggestFiles[1].Name, "second");
            Assert.Equal(1024L, result.Tree.OwnFiles, "root's own files");
            Assert.Equal("big", result.Tree.Children[0].Name, "biggest folder first");
            Assert.Equal(5L * 1024 * 1024, result.Tree.Children[0].Size, "folder size includes subfolders");
            // "small" (30 bytes) and "empty" are under 1 MB: added up, not kept one by one.
            Assert.Equal(1, result.Tree.Children.Count, "kept children");
            Assert.Equal((2, 30L), result.Tree.SmallFolders, "small folders");
            Assert.True(!result.Stopped, "not stopped");
        }
        finally { Directory.Delete(root, true); }
    }

    public static void KeepsOnlyTheBiggestFiles()
    {
        var root = MakeTree();
        try
        {
            var result = new DriveScanner { KeepFiles = 2 }.Scan(root);
            Assert.Equal(2, result.BiggestFiles.Count, "count");
            Assert.Equal("huge.bin", result.BiggestFiles[0].Name, "first");
            Assert.Equal("mid.bin", result.BiggestFiles[1].Name, "second");
        }
        finally { Directory.Delete(root, true); }
    }

    public static void FindsAFolderInTheTree()
    {
        var root = MakeTree();
        try
        {
            var result = new DriveScanner().Scan(root);
            var inner = Assert.NotNull(result.Find(Path.Combine(root, "big", "inner")), "inner");
            Assert.Equal(2L * 1024 * 1024, inner.Size, "inner size");
            Assert.True(result.Find(Path.Combine(root, "small")) is null, "small folders are not kept");
            Assert.True(result.Find(root) == result.Tree, "root");
        }
        finally { Directory.Delete(root, true); }
    }

    public static void StopsWhenCancelled()
    {
        var root = MakeTree();
        try
        {
            using var cancel = new CancellationTokenSource();
            cancel.Cancel();
            var result = new DriveScanner().Scan(root, cancel: cancel.Token);
            Assert.True(result.Stopped, "stopped");
            Assert.Equal(0L, result.FileCount, "nothing read");
        }
        finally { Directory.Delete(root, true); }
    }

    public static void ScansNothingThatChanges()
    {
        var root = MakeTree();
        try
        {
            var before = Directory.GetFiles(root, "*", SearchOption.AllDirectories)
                .Select(f => (f, File.GetLastWriteTimeUtc(f), new FileInfo(f).Length)).OrderBy(x => x.f).ToList();
            new DriveScanner().Scan(root);
            var after = Directory.GetFiles(root, "*", SearchOption.AllDirectories)
                .Select(f => (f, File.GetLastWriteTimeUtc(f), new FileInfo(f).Length)).OrderBy(x => x.f).ToList();
            Assert.True(before.SequenceEqual(after), "the scan changed a file");
        }
        finally { Directory.Delete(root, true); }
    }

    public static void ForgetsMovedFiles()
    {
        var root = MakeTree();
        try
        {
            var result = new DriveScanner().Scan(root);
            var huge = result.BiggestFiles[0];
            var before = result.TotalBytes;
            result.Forget(new[] { huge });
            Assert.Equal(before - huge.Size, result.TotalBytes, "drive total");
            Assert.Equal(4L, result.FileCount, "file count");
            Assert.Equal("mid.bin", result.BiggestFiles[0].Name, "list");
            var big = Assert.NotNull(result.Find(Path.Combine(root, "big")), "big");
            Assert.Equal(2L * 1024 * 1024, big.Size, "folder size");
            Assert.Equal(0L, big.OwnFiles, "own files");
            result.Forget(new[] { huge });
            Assert.Equal(before - huge.Size, result.TotalBytes, "a second forget changes nothing");
        }
        finally { Directory.Delete(root, true); }
    }
}
