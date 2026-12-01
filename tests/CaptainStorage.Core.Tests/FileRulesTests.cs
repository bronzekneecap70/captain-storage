using CaptainStorage.Core.Cleanup;

namespace CaptainStorage.Core.Tests;

public static class FileRulesTests
{
    private static readonly FileRules Rules = new(new KnownFolders(
        Windows: @"C:\Windows",
        ProgramFiles: @"C:\Program Files",
        ProgramFilesX86: @"C:\Program Files (x86)",
        ProgramData: @"C:\ProgramData",
        UserProfile: @"C:\Users\Ann",
        LocalAppData: @"C:\Users\Ann\AppData\Local",
        RoamingAppData: @"C:\Users\Ann\AppData\Roaming",
        Temp: @"C:\Users\Ann\AppData\Local\Temp",
        Downloads: @"C:\Users\Ann\Downloads",
        ThisProgram: @"C:\Users\Ann\Downloads\CaptainStorage.exe"));

    private static Verdict V(string path, FileAttributes attributes = FileAttributes.Normal) => Rules.Judge(path, attributes).Verdict;

    public static void WindowsProgramsAndGamesAreKept()
    {
        Assert.Equal(Verdict.Keep, V(@"C:\pagefile.sys"), "page file");
        Assert.Equal(Verdict.Keep, V(@"C:\hiberfil.sys"), "sleep file");
        Assert.Equal(Verdict.Keep, V(@"C:\Windows\System32\big.dll"), "Windows");
        Assert.Equal(Verdict.Keep, V(@"C:\Windows\Temp\x.tmp"), "Windows temp stays Windows");
        Assert.Equal(Verdict.Keep, V(@"C:\Windows.old\Windows\x.dll"), "old Windows copy");
        Assert.Equal(Verdict.Keep, V(@"C:\$Recycle.Bin\S-1\x.zip"), "Recycle Bin");
        Assert.Equal(Verdict.Keep, V(@"C:\Program Files\App\data.pak"), "program");
        Assert.Equal(Verdict.Keep, V(@"C:\Program Files (x86)\Steam\steamapps\common\Game\a.pak"), "Steam game");
        Assert.Equal(Verdict.Keep, V(@"D:\SteamLibrary\steamapps\common\Game\a.pak"), "Steam library on another drive");
        Assert.Equal(Verdict.Keep, V(@"D:\Epic Games\Game\a.pak"), "Epic game");
        Assert.Equal(Verdict.Keep, V(@"C:\ProgramData\App\cache.bin"), "program data");
        Assert.Equal(Verdict.Keep, V(@"C:\Users\Ann\AppData\Local\App\cache.db"), "app data");
        Assert.Equal(Verdict.Keep, V(@"C:\Users\Ann\Videos\x.mp4", FileAttributes.System), "system attribute");
        Assert.Equal(Verdict.Keep, V(@"C:\Users\Ann\Downloads\CaptainStorage.exe"), "the program itself");
    }

    public static void LeftoversAreSafe()
    {
        Assert.Equal(Verdict.Safe, V(@"C:\Users\Ann\AppData\Local\Temp\setup123\big.cab"), "temp");
        Assert.Equal(Verdict.Safe, V(@"C:\Users\Ann\AppData\Local\CrashDumps\game.exe.1234.dmp"), "crash dump");
        Assert.Equal(Verdict.Safe, V(@"C:\Users\Ann\Downloads\Tool-Setup.MSI"), "installer in Downloads");
    }

    public static void OwnFilesNeedACheck()
    {
        Assert.Equal(Verdict.CheckFirst, V(@"C:\Users\Ann\Downloads\setup.exe"), "exe can be a portable program");
        Assert.Equal(Verdict.CheckFirst, V(@"C:\Users\Ann\Videos\trip.mp4"), "video");
        Assert.Equal(Verdict.CheckFirst, V(@"C:\Users\Ann\Downloads\photos.zip"), "archive");
        Assert.Equal(Verdict.CheckFirst, V(@"C:\Users\Ann\Documents\tool.msi"), "installer outside Downloads");
        Assert.Equal(Verdict.CheckFirst, V(@"D:\Backups\pc.vhdx"), "virtual disk");
        Assert.Equal(Verdict.CheckFirst, V(@"D:\stuff\notes.txt"), "anything else");
    }

    public static void EveryVerdictHasAReason()
    {
        foreach (var path in new[] { @"C:\pagefile.sys", @"C:\Users\Ann\AppData\Local\Temp\a.tmp", @"D:\x.bin", @"D:\x" })
        {
            var verdict = Rules.Judge(path, FileAttributes.Normal);
            Assert.True(verdict.Reason.Length > 20 && verdict.Reason.EndsWith("."), $"reason for {path}");
            Assert.Equal(verdict.Verdict != Verdict.Keep, verdict.CanMove, $"can move {path}");
        }
    }

    public static void UnknownFoldersDoNotBreakTheRules()
    {
        var rules = new FileRules(new KnownFolders("", "", "", "", "", "", "", "", "", ""));
        Assert.Equal(Verdict.CheckFirst, rules.Judge(@"C:\x\y.iso", FileAttributes.Normal).Verdict);
        Assert.Equal(Verdict.Keep, rules.Judge(@"C:\pagefile.sys", FileAttributes.Normal).Verdict);
    }
}
