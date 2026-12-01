using CaptainStorage.Core.Cleanup;

namespace CaptainStorage.Core.Tests;

public static class DuplicatesTests
{
    private static byte[] Bytes(int size, byte seed, int changeAt = -1)
    {
        var data = new byte[size];
        for (var i = 0; i < size; i++) data[i] = (byte)(seed + i * 7);
        if (changeAt >= 0) data[changeAt] ^= 0xFF;
        return data;
    }

    public static void FindsSameContentOnly()
    {
        var root = Path.Combine(Path.GetTempPath(), "captain-dup-" + Guid.NewGuid().ToString("N"));
        try
        {
            const int size = 2 * 1024 * 1024;
            Directory.CreateDirectory(Path.Combine(root, "a"));
            Directory.CreateDirectory(Path.Combine(root, "b"));
            Directory.CreateDirectory(Path.Combine(root, "skipme"));
            File.WriteAllBytes(Path.Combine(root, "a", "video.mp4"), Bytes(size, 1));
            File.WriteAllBytes(Path.Combine(root, "b", "video copy.mp4"), Bytes(size, 1));
            File.WriteAllBytes(Path.Combine(root, "skipme", "video.mp4"), Bytes(size, 1));
            // Same size, same first 64 KB, different end: not a copy.
            File.WriteAllBytes(Path.Combine(root, "b", "almost.mp4"), Bytes(size, 1, changeAt: size - 1));
            // Copies under 1 MB are not compared.
            File.WriteAllBytes(Path.Combine(root, "a", "small.txt"), Bytes(1000, 3));
            File.WriteAllBytes(Path.Combine(root, "b", "small.txt"), Bytes(1000, 3));
            File.SetLastWriteTime(Path.Combine(root, "b", "video copy.mp4"), DateTime.Now.AddDays(-10));

            var groups = new DuplicateFinder().Find(root, f => f.EndsWith("skipme"));
            Assert.Equal(1, groups.Count, "one group");
            Assert.Equal(2, groups[0].Copies.Count, "two copies, skipped folder left out");
            Assert.Equal("video copy.mp4", groups[0].Copies[0].Name, "oldest copy first");
            Assert.Equal((long)size, groups[0].Extra, "extra space");
        }
        finally { Directory.Delete(root, recursive: true); }
    }

    public static void MissingFolderGivesNothing()
    {
        Assert.Equal(0, new DuplicateFinder().Find("/no/such/folder").Count, "missing folder");
    }
}
