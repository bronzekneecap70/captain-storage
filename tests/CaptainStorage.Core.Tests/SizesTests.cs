using CaptainStorage.Core;

namespace CaptainStorage.Core.Tests;

public static class SizesTests
{
    public static void TextUsesExplorerUnits()
    {
        Assert.Equal("0 bytes", Sizes.Text(0));
        Assert.Equal("1 byte", Sizes.Text(1));
        Assert.Equal("1023 bytes", Sizes.Text(1023));
        Assert.Equal("1 KB", Sizes.Text(1024));
        Assert.Equal("1.5 MB", Sizes.Text(1536L * 1024));
        Assert.Equal("12.4 GB", Sizes.Text((long)(12.4 * 1024 * 1024 * 1024)));
        Assert.Equal("820 MB", Sizes.Text(820L * 1024 * 1024));
        Assert.Equal("0.98 GB", Sizes.Text(1000L * 1024 * 1024));
        Assert.Equal("2 TB", Sizes.Text(2L * 1024 * 1024 * 1024 * 1024));
    }

    public static void SpokenIsRounded()
    {
        Assert.Equal("22 GB", Sizes.Spoken((long)(22.3 * 1024 * 1024 * 1024)));
        Assert.Equal("1.5 GB", Sizes.Spoken(1536L * 1024 * 1024));
        Assert.Equal("a few KB", Sizes.Spoken(5000));
    }

    public static void ShareIsClamped()
    {
        Assert.Equal(0.0, Sizes.Share(5, 0));
        Assert.Equal(0.5, Sizes.Share(5, 10));
        Assert.Equal(1.0, Sizes.Share(15, 10));
    }
}
