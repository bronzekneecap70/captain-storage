using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CaptainStorage.App.Services;
using CaptainStorage.Core;

namespace CaptainStorage.App;

/// <summary>
/// Layout check for test builds: "CaptainStorage.exe --screenshots &lt;folder&gt;" scans the C: drive (read only, at
/// most 2 minutes), then saves a PNG of every page at three window sizes (normal window, full screen wide, full screen
/// tall) in dark and light, the Settings menu, the dialogs and the 8 holiday costumes, and closes.
/// It moves no files, changes no settings on disk and makes no connections.
/// </summary>
public partial class MainWindow
{
    public static string? ScreenshotFolder { get; set; }

    private static readonly (string Name, int Width, int Height)[] ShotSizes =
    {
        ("1-window", 1280, 800),
        ("2-wide", 1920, 1040),
        ("3-tall", 1080, 1880),
    };

    private async Task TakeScreenshotsAsync(string folder)
    {
        Directory.CreateDirectory(folder);
        Network.SetEnabled(false, save: false);
        Captain.ParrotEvery = 0;

        // Windows does not let a window grow bigger than the screen of the build machine. So the page is moved
        // into a Canvas (no size limit, no clip) and gets the test size itself.
        var root = RootGrid;
        Content = null;
        var canvas = new Canvas();
        canvas.Children.Add(root);
        Content = canvas;
        root.Width = ShotSizes[0].Width;
        root.Height = ShotSizes[0].Height;

        // Before a scan: the empty Biggest Files page.
        Theme.Set(ThemeChoice.Dark, save: false);
        ShowTab(Tab.Files);
        Say(CaptainQuotes.FilesEmpty, parrotMayTalk: false);
        await Task.Delay(2500);
        Save(Path.Combine(folder, "0-window-dark-files-before-scan.png"));

        ShowTab(Tab.Drives);
        var drive = DriveInfo.GetDrives().FirstOrDefault(d => d.DriveType == DriveType.Fixed && d.IsReady)?.RootDirectory.FullName ?? @"C:\";
        var scan = ScanAsync(drive, TimeSpan.FromMinutes(2));
        await Task.Delay(1500);
        Save(Path.Combine(folder, "0-window-dark-scanning.png"));
        await scan;
        await LookForJunkAsync(talk: false);
        await LoadGamesAsync();
        await LoadDownloadsAsync();
        ShowTab(Tab.Dupes);
        var dupes = FindDuplicatesAsync();
        await Task.Delay(1500);
        Save(Path.Combine(folder, "0-window-dark-dupes-searching.png"));
        if (await Task.WhenAny(dupes, Task.Delay(TimeSpan.FromMinutes(2))) != dupes) _dupesCancel?.Cancel();
        await dupes;
        foreach (var dupe in _dupes.Take(3)) dupe.Rows[^1].IsTicked = true;

        // A few ticked files show the ticked look and fill the confirmation list.
        foreach (var row in _rows.Where(r => r.CanMove).Take(3)) row.IsTicked = true;
        if (_scan?.Tree.Children.FirstOrDefault(c => c.Children.Count > 0) is { } deeper) _folder = deeper;
        RefreshFolders();

        var pages = new (string Name, Action Show, string Line)[]
        {
            ("drives", () => ShowTab(Tab.Drives), CaptainQuotes.DrivesPage(true)),
            ("clean", () => ShowTab(Tab.Clean), CaptainQuotes.CleanPage),
            ("downloads", () => { AgeAll.IsChecked = true; ShowTab(Tab.Downloads); }, CaptainQuotes.DownloadsPage(1)),
            ("games", () => ShowTab(Tab.Games), CaptainQuotes.GamesPage(_gameRows.Count, _gameRows.Count(g => g.NotPlayedLately))),
            ("files", () => ShowTab(Tab.Files), CaptainQuotes.FilesPage),
            ("dupes", () => ShowTab(Tab.Dupes), CaptainQuotes.DupesPage),
            ("folders", () => ShowTab(Tab.Folders), CaptainQuotes.FoldersPage),
        };
        foreach (var theme in new[] { ThemeChoice.Dark, ThemeChoice.Light })
        {
            Theme.Set(theme, save: false);
            var t = theme.ToString().ToLowerInvariant();
            foreach (var (sizeName, w, h) in ShotSizes)
            {
                root.Width = w;
                root.Height = h;
                foreach (var (page, show, line) in pages)
                {
                    show();
                    Say(line, parrotMayTalk: false);
                    await Task.Delay(2500); // layout, pop-in and typewriter text
                    Save(Path.Combine(folder, $"{sizeName}-{t}-{page}.png"));
                }
                ShowTab(Tab.Drives);
                SettingsMenu.IsOpen = true;
                await Task.Delay(800);
                Save(Path.Combine(folder, $"{sizeName}-{t}-menu.png"));
                SettingsMenu.IsOpen = false;
            }

            // Parrot-byte's bubble, at the normal window size.
            root.Width = ShotSizes[0].Width;
            root.Height = ShotSizes[0].Height;
            Captain.Squawk(CaptainQuotes.Parrot[0]);
            await Task.Delay(1500);
            Save(Path.Combine(folder, $"4-window-{t}-parrot.png"));

            // The dialogs (normal windows, not animated).
            var ticked = _rows.Where(r => r.IsTicked).ToList();
            await SaveDialogAsync(CaptainDialog.Build(this, $"Move {ticked.Count} files to the Recycle Bin?",
                $"Together: {Sizes.Text(ticked.Sum(r => r.File.Size))}. You can get them back from the Recycle Bin until you empty it.",
                ticked.Select(r => (r.Name, r.SizeText)).ToList(), "Move to Recycle Bin"), Path.Combine(folder, $"5-dialog-{t}-confirm.png"));
            await SaveDialogAsync(CaptainDialog.Build(this, "Done.",
                "3 files are in the Recycle Bin now. You freed 4.2 GB.\n\nChanged your mind? Click Undo Last Move at the bottom right to put them back.\n\nNot moved (1):",
                new List<(string, string)> { ("setup-log.txt", RecycleBin.Explain(MoveProblem.InUse)) }, null), Path.Combine(folder, $"5-dialog-{t}-done.png"));
            if (_gameRows.FirstOrDefault(g => g.Game.Store == Core.Games.GameStore.Steam) is { } game)
            {
                await SaveDialogAsync(CaptainDialog.Build(this, $"Uninstall {game.Name}?", SteamAskText(game),
                    new List<(string, string)> { (game.Name, game.SizeText) }, "Continue"), Path.Combine(folder, $"5-dialog-{t}-game-uninstall.png"));
                await SaveDialogAsync(CaptainDialog.Build(this, "This cannot be undone.", SteamFinalText(game), null, "Open Steam Uninstall"),
                    Path.Combine(folder, $"5-dialog-{t}-game-final.png"));
            }
            await SaveDialogAsync(WhatsNew.Preview(this), Path.Combine(folder, $"5-dialog-{t}-whats-new.png"));
            await SaveDialogAsync(new ReportDialog(this, ReportKind.Bug, "Files"), Path.Combine(folder, $"5-dialog-{t}-report.png"));
        }

        // The 8 holiday costumes (dark, normal window).
        Theme.Set(ThemeChoice.Dark, save: false);
        ShowTab(Tab.Drives);
        foreach (var holiday in Enum.GetValues<Holiday>().Where(h => h != Holiday.None))
        {
            HolidayCostume.Preview(holiday);
            Say(CaptainQuotes.Holiday(holiday), parrotMayTalk: false);
            await Task.Delay(2200);
            Save(Path.Combine(folder, $"6-holiday-{holiday.ToString().ToLowerInvariant()}.png"));
        }
        HolidayCostume.Preview(Holiday.None);

        Log.Info("shots", "Screenshots saved");
        Application.Current.Shutdown(0);
    }

    private static async Task SaveDialogAsync(Window dialog, string path)
    {
        dialog.Show();
        await Task.Delay(700);
        if (dialog.Content is FrameworkElement body)
        {
            body.UpdateLayout();
            var size = new Rect(0, 0, body.ActualWidth, body.ActualHeight);
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(dialog.Background, null, size);
                dc.DrawImage(Render(body, size.Width, size.Height), size);
            }
            WritePng(Render(visual, size.Width, size.Height), path);
        }
        dialog.Close();
    }

    /// <summary>The page on the window background, with the Settings menu drawn on top when it is open (a popup is its own window).</summary>
    private void Save(string path)
    {
        UpdateLayout();
        FrameworkElement element = RootGrid;
        var size = new Rect(0, 0, element.ActualWidth, element.ActualHeight);
        var page = Render(element, size.Width, size.Height);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Background, null, size);
            dc.DrawImage(page, size);
            if (SettingsMenu.IsOpen && SettingsMenu.Child is FrameworkElement menu && menu.ActualWidth > 0)
            {
                var at = GearButton.TranslatePoint(new Point(0, GearButton.ActualHeight + SettingsMenu.VerticalOffset), element);
                dc.DrawImage(Render(menu, menu.ActualWidth, menu.ActualHeight), new Rect(at, new Size(menu.ActualWidth, menu.ActualHeight)));
            }
        }
        WritePng(Render(visual, size.Width, size.Height), path);
    }

    private static RenderTargetBitmap Render(Visual visual, double width, double height)
    {
        var bitmap = new RenderTargetBitmap((int)Math.Ceiling(Math.Max(1, width)), (int)Math.Ceiling(Math.Max(1, height)), 96, 96, PixelFormats.Pbgra32);
        bitmap.Render(visual);
        return bitmap;
    }

    private static void WritePng(BitmapSource bitmap, string path)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var file = File.Create(path);
        encoder.Save(file);
    }
}
