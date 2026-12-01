namespace CaptainStorage.Core.Tests;

public static class VersionsTests
{
    public static void ComparesNumbersAndTestVersions()
    {
        Assert.True(Versions.IsNewer("1.0.0", "0.1.0-beta"), "release after beta");
        Assert.True(Versions.IsNewer("0.1.0", "0.1.0-beta"), "same number without -beta is newer");
        Assert.True(Versions.IsNewer("v0.2", "0.1.9"), "v prefix and short form");
        Assert.True(Versions.IsNewer("1.10.0", "1.9.0"), "numbers, not text");
        Assert.True(!Versions.IsNewer("0.1.0-beta", "0.1.0-beta+abc"), "build data is ignored");
        Assert.True(!Versions.IsNewer("1.0.0", "1.0.0"), "same version");
    }
}
