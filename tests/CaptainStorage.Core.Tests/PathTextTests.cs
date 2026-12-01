using CaptainStorage.Core.Scanning;

namespace CaptainStorage.Core.Tests;

public static class PathTextTests
{
    public static void UnderIsNotCaseSensitiveAndNeedsASeparator()
    {
        Assert.True(PathText.IsUnder(@"C:\Users\Ann\Downloads\a.msi", @"c:\users\ann\downloads"), "inside");
        Assert.True(PathText.IsUnder(@"C:\Users\Ann\Downloads\a.msi", @"C:\Users\Ann\Downloads\"), "trailing separator");
        Assert.True(!PathText.IsUnder(@"C:\Users\Ann\Downloads2\a.msi", @"C:\Users\Ann\Downloads"), "similar name");
        Assert.True(!PathText.IsUnder(@"C:\Users\Ann\Downloads", @"C:\Users\Ann\Downloads"), "the folder itself");
        Assert.True(PathText.IsUnder(@"C:\pagefile.sys", @"C:\"), "drive root");
    }

    public static void NamesFoldersAndExtensions()
    {
        Assert.Equal("a.MSI", PathText.NameOf(@"C:\x\a.MSI"));
        Assert.Equal(@"C:\x", PathText.FolderOf(@"C:\x\a.MSI"));
        Assert.Equal(@"C:\", PathText.FolderOf(@"C:\a.msi"));
        Assert.Equal(".msi", PathText.Extension(@"C:\x\a.MSI"));
        Assert.Equal("", PathText.Extension(@"C:\x\.gitignore"));
        Assert.Equal("", PathText.Extension(@"C:\x\README"));
    }
}
