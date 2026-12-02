using CaptainStorage.Core.Games;

namespace CaptainStorage.Core.Tests;

public static class GameLibraryTests
{
    private static readonly DateTime Now = new(2026, 12, 2, 12, 0, 0);

    private static string NewRoot() => Path.Combine(Path.GetTempPath(), "captain-games-" + Guid.NewGuid().ToString("N"));

    private static void Write(string path, string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, text);
    }

    private static string Manifest(string id, string name, string dir, long size, long lastPlayed) => $$"""
        "AppState"
        {
        	"appid"		"{{id}}"
        	"name"		"{{name}}"
        	"installdir"		"{{dir}}"
        	"LastPlayed"		"{{lastPlayed}}"
        	"SizeOnDisk"		"{{size}}"
        	"InstalledDepots"
        	{
        		"1"
        		{
        			"manifest"		"123"
        		}
        	}
        }
        """;

    public static void ParsesKeyValuesWithEscapesAndBlocks()
    {
        var kv = KeyValues.Parse("\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"D:\\\\Steam \\\"Games\\\"\"\n\t\t\"apps\" { \"10\" \"5\" }\n\t}\n\t\"1\"\t\"E:\\\\Old\"\n}");
        Assert.True(kv is not null, "parsed");
        Assert.Equal(2, kv!.Children.Count, "two entries");
        Assert.Equal("D:\\Steam \"Games\"", kv.Children[0].Value.Value("PATH"), "escaped path, key without case");
        Assert.Equal("E:\\Old", kv.Children[1].Value.Text, "old format value");
        Assert.True(KeyValues.Parse("not keyvalues") is null, "plain text is not KeyValues");
    }

    public static void FindsSteamGamesInEveryLibrary()
    {
        var root = NewRoot();
        var steam = Path.Combine(root, "Steam");
        var second = Path.Combine(root, "SteamLibrary");
        try
        {
            var played = new DateTimeOffset(2026, 3, 1, 0, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();
            Write(Path.Combine(steam, "steamapps", "libraryfolders.vdf"), $$"""
                "libraryfolders"
                {
                	"0" { "path" "{{steam.Replace("\\", "\\\\")}}" }
                	"1" { "path" "{{second.Replace("\\", "\\\\")}}" }
                }
                """);
            Write(Path.Combine(steam, "steamapps", "appmanifest_10.acf"), Manifest("10", "Big Game", "Big Game", 50_000_000_000, played));
            Write(Path.Combine(steam, "steamapps", "appmanifest_228980.acf"), Manifest("228980", "Steamworks Common Redistributables", "Steamworks Shared", 900, 0));
            Write(Path.Combine(second, "steamapps", "appmanifest_20.acf"), Manifest("20", "Never Started", "NS", 2_000_000_000, 0));
            Write(Path.Combine(second, "steamapps", "appmanifest_30.acf"), Manifest("30", "Broken", "Broken", 0, 0));

            var games = GameLibrary.Sort(GameLibrary.FindSteam(steam));
            Assert.Equal(2, games.Count, "two games, no runtime, no empty install");
            Assert.Equal("Big Game", games[0].Name, "biggest first");
            Assert.Equal(GameStore.Steam, games[0].Store, "store");
            Assert.True(games[0].Folder.EndsWith(Path.Combine("steamapps", "common", "Big Game")), "game folder");
            Assert.True(games[1].NeverPlayed, "LastPlayed 0 = never played");
            Assert.True(GameLibrary.NotPlayedFor(games[0], 6, Now), "not played since March");
            Assert.True(!GameLibrary.NotPlayedFor(games[0], 12, Now), "played within a year");
            Assert.Equal("Last played 9 months ago", GameLibrary.PlayedText(games[0], Now), "played text");
            Assert.Equal("Never played", GameLibrary.PlayedText(games[1], Now), "never text");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    public static void FindsEpicGamesOnceWithoutAddOns()
    {
        var root = NewRoot();
        var manifests = Path.Combine(root, "Manifests");
        var game = Path.Combine(root, "Games", "Sky Race");
        try
        {
            Directory.CreateDirectory(game);
            var folder = game.Replace("\\", "\\\\");
            Write(Path.Combine(manifests, "A.item"), $$"""{ "DisplayName": "Sky Race", "InstallLocation": "{{folder}}", "AppName": "sky", "InstallSize": 7000000000 }""");
            Write(Path.Combine(manifests, "B.item"), $$"""{ "DisplayName": "Sky Race Car Pack", "InstallLocation": "{{folder}}", "AppName": "skydlc", "MainGameAppName": "sky", "InstallSize": 10 }""");
            Write(Path.Combine(manifests, "C.item"), """{ "DisplayName": "Half Done", "InstallLocation": "Z:\\nothing", "bIsIncompleteInstall": true }""");
            Write(Path.Combine(manifests, "D.item"), "not json");

            var games = GameLibrary.FindEpic(manifests);
            Assert.Equal(1, games.Count, "one game");
            Assert.Equal(7_000_000_000L, games[0].Size, "size from the manifest");
            Assert.True(games[0].LastPlayed is null && !games[0].NeverPlayed, "Epic does not save last played");
            Assert.True(!GameLibrary.NotPlayedFor(games[0], 1, Now), "unknown is not called old");
            Assert.Equal("Last played: Epic does not save it", GameLibrary.PlayedText(games[0], Now), "unknown text");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    public static void GogSizeComesFromTheFolder()
    {
        var root = NewRoot();
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "Old Quest", "data"));
            File.WriteAllBytes(Path.Combine(root, "Old Quest", "game.exe"), new byte[300]);
            File.WriteAllBytes(Path.Combine(root, "Old Quest", "data", "a.pak"), new byte[700]);
            var games = GameLibrary.FindGog(new[]
            {
                ("1", "Old Quest", Path.Combine(root, "Old Quest")),
                ("2", "Gone Game", Path.Combine(root, "Gone")),
            });
            Assert.Equal(1, games.Count, "only games whose folder exists");
            Assert.Equal(1000L, games[0].Size, "folder size");
        }
        finally { if (Directory.Exists(root)) Directory.Delete(root, recursive: true); }
    }

    public static void MissingFoldersGiveNoGames()
    {
        Assert.Equal(0, GameLibrary.FindSteam("/no/such/steam").Count, "no Steam");
        Assert.Equal(0, GameLibrary.FindEpic("").Count, "no Epic");
    }
}
