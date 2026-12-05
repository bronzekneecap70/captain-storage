using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using CaptainStorage.App.Services;
using CaptainStorage.App.Views;
using CaptainStorage.Core;
using CaptainStorage.Core.Cleanup;
using CaptainStorage.Core.Games;
using CaptainStorage.Core.Scanning;

namespace CaptainStorage.App;

public partial class MainWindow : Window
{
    private enum Tab { Drives, Clean, Downloads, Games, Files, Dupes, Folders }

    private readonly FileRules _rules = new(PcFolders.Read());
    private readonly Dictionary<string, ScanResult> _scans = new(StringComparer.OrdinalIgnoreCase);
    private readonly DispatcherTimer _idle = new() { Interval = TimeSpan.FromSeconds(20) };
    private readonly Random _random = new();
    private ScanResult? _scan;
    private CancellationTokenSource? _scanCancel;
    private List<FileRow> _rows = new();
    private List<CleanRow> _cleanRows = new();
    private List<FileRow> _downloadRows = new();
    private int _downloadsLoad;
    private List<(string Path, long Size)> _lastMoved = new();
    private List<DuplicateRow> _dupes = new();
    private bool _dupesSearched;
    private bool _dupesBusy;
    private CancellationTokenSource? _dupesCancel;
    private bool _cleanLooked;
    private List<GameRow> _gameRows = new();
    private bool _gamesLooked;
    private bool _gamesBusy;
    private FolderNode? _folder;
    private Tab _tab = Tab.Drives;
    private DateTime _lastSaid = DateTime.Now;
    private bool _scanning;

    public MainWindow()
    {
        InitializeComponent();
        WindowLook.PlaceOnPrimary(this);
        WindowLook.Follow(this);

        VersionText.Text = $"Version {AppData.Version}";
        Network.Changed += RefreshNetworkButton;
        RefreshNetworkButton();
        Theme.Changed += RefreshThemeButton;
        RefreshThemeButton();
        HolidayCostume.Changed += RefreshCostumeButton;
        RefreshCostumeButton();
        LoadDrives();
        ShowTab(Tab.Drives);

        _idle.Tick += (_, _) => SayIdle();
        Loaded += async (_, _) =>
        {
            if (ScreenshotFolder is { } folder)
            {
                await TakeScreenshotsAsync(folder);
                return;
            }
            Say(HolidayCostume.Current != Holiday.None
                ? CaptainQuotes.Holiday(HolidayCostume.Current)
                : CaptainQuotes.DrivesPage(DriveList.Items.Count > 0));
            _idle.Start();
            WhatsNew.ShowIfNew(this);
            await StartUpdateChecksAsync();
        };
        Closing += (_, _) =>
        {
            _scanCancel?.Cancel();
            _dupesCancel?.Cancel();
        };
    }

    // ---------- The Captain ----------

    private void Say(string text, bool parrotMayTalk = true)
    {
        _lastSaid = DateTime.Now;
        Captain.Say(text, parrotMayTalk);
    }

    /// <summary>An idle saying about once a minute, when nothing else happened.</summary>
    private void SayIdle()
    {
        if (_scanning || DateTime.Now - _lastSaid < TimeSpan.FromSeconds(45 + _random.Next(30))) return;
        var extras = CaptainQuotes.HolidayExtras(HolidayCostume.Current);
        Say(extras.Count > 0 && _random.Next(2) == 0
            ? extras[_random.Next(extras.Count)]
            : CaptainQuotes.Idle[_random.Next(CaptainQuotes.Idle.Length)]);
    }

    // ---------- Tabs ----------

    private void Tab_Checked(object sender, RoutedEventArgs e)
    {
        if (!IsInitialized) return;
        var tab = sender == CleanTab ? Tab.Clean : sender == DownloadsTab ? Tab.Downloads : sender == GamesTab ? Tab.Games : sender == DupesTab ? Tab.Dupes : sender == FilesTab ? Tab.Files : sender == FoldersTab ? Tab.Folders : Tab.Drives;
        if (tab == _tab) return;
        ShowTab(tab);
        if (tab == Tab.Downloads)
        {
            Forget(OpenDownloadsAsync());
            return;
        }
        if (tab == Tab.Clean && !_cleanLooked)
        {
            Forget(LookForJunkAsync(talk: true));
            return;
        }
        if (tab == Tab.Games && !_gamesLooked)
        {
            Forget(LoadGamesAsync());
            return;
        }
        Say(tab switch
        {
            Tab.Clean => CaptainQuotes.CleanPage,
            Tab.Downloads => CaptainQuotes.DownloadsPage(_downloadRows.Count),
            Tab.Dupes => CaptainQuotes.DupesPage,
            Tab.Games => CaptainQuotes.GamesPage(_gameRows.Count, _gameRows.Count(g => g.NotPlayedLately)),
            Tab.Files => _scan is null ? CaptainQuotes.FilesEmpty : CaptainQuotes.FilesPage,
            Tab.Folders => _scan is null ? CaptainQuotes.FoldersEmpty : CaptainQuotes.FoldersPage,
            _ => CaptainQuotes.DrivesPage(DriveList.Items.Count > 0),
        });
    }

    private void ShowTab(Tab tab)
    {
        if (tab != _tab || !IsLoaded) Log.Info("page", tab.ToString());
        _tab = tab;
        var radio = tab switch { Tab.Clean => CleanTab, Tab.Downloads => DownloadsTab, Tab.Games => GamesTab, Tab.Dupes => DupesTab, Tab.Files => FilesTab, Tab.Folders => FoldersTab, _ => DrivesTab };
        if (radio.IsChecked != true) radio.IsChecked = true;

        DrivesPanel.Visibility = Vis(tab == Tab.Drives);
        CleanPanel.Visibility = Vis(tab == Tab.Clean);
        DownloadsPanel.Visibility = Vis(tab == Tab.Downloads);
        DupesPanel.Visibility = Vis(tab == Tab.Dupes);
        GamesPanel.Visibility = Vis(tab == Tab.Games);
        FilesPanel.Visibility = Vis(tab == Tab.Files);
        FoldersPanel.Visibility = Vis(tab == Tab.Folders);

        var scanned = _scan is not null;
        FilesEmpty.Visibility = Vis(!scanned);
        FileList.Visibility = FilterBar.Visibility = Vis(scanned);
        FoldersEmpty.Visibility = Vis(!scanned);
        FolderScroll.Visibility = PathBar.Visibility = Vis(scanned);
        RefreshFooter();
    }

    private static Visibility Vis(bool show) => show ? Visibility.Visible : Visibility.Collapsed;

    private void GoToDrives_Click(object sender, RoutedEventArgs e) => ShowTab(Tab.Drives);

    private void RefreshFooter()
    {
        UpButton.Visibility = Vis(_tab == Tab.Folders && _scan is not null && _folder is not null && _folder != _scan.Tree);
        var onFiles = _tab == Tab.Files && _scan is not null;
        var onClean = _tab == Tab.Clean && _cleanLooked;
        var onDownloads = (_tab == Tab.Downloads && _downloadRows.Count > 0) || (_tab == Tab.Dupes && _dupes.Count > 0);
        UntickButton.Visibility = Vis(onFiles || onDownloads);
        UndoButton.Visibility = Vis(_lastMoved.Count > 0 && _tab is not (Tab.Folders or Tab.Games));
        MoveButton.Visibility = Vis(onFiles || onClean || onDownloads);

        var ticked = TickableRows.Where(r => r.IsTicked).ToList();
        var cleanTicked = _cleanRows.Where(r => r.IsTicked).ToList();
        UntickButton.IsEnabled = ticked.Count > 0;
        MoveButton.IsEnabled = onClean ? cleanTicked.Count > 0 : ticked.Count > 0;
        StatusText.Text = _tab switch
        {
            Tab.Clean when _cleanLooked => cleanTicked.Count == 0
                ? "Tick a group to move it to the Recycle Bin."
                : $"{cleanTicked.Sum(r => r.Group.Files.Count):N0} files ticked · {Sizes.Text(cleanTicked.Sum(r => r.Group.Size))}",
            Tab.Dupes when _dupesBusy => "Comparing files. Nothing is changed.",
            Tab.Downloads or Tab.Files or Tab.Dupes when (_tab == Tab.Files && _scan is not null) || (_tab == Tab.Downloads && _downloadRows.Count > 0) || (_tab == Tab.Dupes && _dupes.Count > 0) => ticked.Count == 0
                ? "Tick the files you want to move to the Recycle Bin."
                : $"{ticked.Count} file{(ticked.Count == 1 ? "" : "s")} ticked · {Sizes.Text(ticked.Sum(r => r.File.Size))}",
            Tab.Folders when _folder is not null => $"{_folder.Path} · {Sizes.Text(_folder.Size)}",
            _ => "",
        };
    }

    // ---------- Drive Space ----------

    private void LoadDrives()
    {
        var cards = new List<DriveCard>();
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;
                _scans.TryGetValue(drive.RootDirectory.FullName, out var last);
                cards.Add(new DriveCard(drive, last));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Log.Warn("drives", $"A drive could not be read: {ex.GetType().Name}");
            }
        }
        DriveList.ItemsSource = cards;
        NoDrivesText.Visibility = Vis(cards.Count == 0);
    }

    private async void ScanDrive_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is DriveCard card) await ScanAsync(card.Root);
    }

    /// <summary>Scans a drive (read only) and shows the result on the Biggest Files page.</summary>
    private async Task ScanAsync(string root, TimeSpan? limit = null)
    {
        if (_scanning) return;
        _scanning = true;
        _scanCancel = limit is { } l ? new CancellationTokenSource(l) : new CancellationTokenSource();
        OverlayTitle.Text = $"Searching {root} for treasure...";
        OverlayCount.Text = "Starting...";
        ScanOverlay.Visibility = Visibility.Visible;
        StopButton.IsEnabled = true;
        Say(CaptainQuotes.ScanStart(root), parrotMayTalk: false);
        Log.Info("scan", $"Start {root}");

        var progress = new Progress<ScanProgress>(p =>
            OverlayCount.Text = $"{p.Files.ToString("N0", CultureInfo.CurrentCulture)} files · {Sizes.Text(p.Bytes)} so far");
        try
        {
            var token = _scanCancel.Token;
            var result = await Task.Run(() => new DriveScanner().Scan(root, progress, token));
            _scans[root] = result;
            Log.Info("scan", $"Done {root}: {result.FileCount} files, {Sizes.Text(result.TotalBytes)}, {result.LockedFolders} locked folders, " +
                             $"{result.CloudOnlyFiles} cloud-only files, {result.Took.TotalSeconds:0.0} s{(result.Stopped ? ", stopped" : "")}");
            ShowResult(result);
            var safe = _rows.Where(r => r.Verdict.Verdict == Verdict.Safe).ToList();
            Say(result.Stopped ? CaptainQuotes.ScanStopped : CaptainQuotes.ScanDone(result.TotalBytes, safe.Count, safe.Sum(r => r.File.Size)));
            LoadDrives();
            ShowTab(Tab.Files);
        }
        finally
        {
            ScanOverlay.Visibility = Visibility.Collapsed;
            _scanCancel.Dispose();
            _scanCancel = null;
            _scanning = false;
        }
    }

    private void Stop_Click(object sender, RoutedEventArgs e)
    {
        StopButton.IsEnabled = false;
        _scanCancel?.Cancel();
    }

    // ---------- Biggest Files ----------

    private void ShowResult(ScanResult result)
    {
        _scan = result;
        _rows = result.BiggestFiles.Select(f => new FileRow(f, _rules.Judge(f))).ToList();
        foreach (var row in _rows) row.PropertyChanged += (_, _) => RefreshFooter();
        _folder = result.Tree;
        RefreshFiles();
        RefreshFolders();
    }

    private Verdict? Filter =>
        ShowSafe.IsChecked == true ? Verdict.Safe
        : ShowCheck.IsChecked == true ? Verdict.CheckFirst
        : ShowKeep.IsChecked == true ? Verdict.Keep
        : null;

    private void Filter_Checked(object sender, RoutedEventArgs e)
    {
        if (IsInitialized) RefreshFiles();
    }

    private void RefreshFiles()
    {
        if (_scan is null) return;
        int Count(Verdict v) => _rows.Count(r => r.Verdict.Verdict == v);
        ShowAllText.Text = $"All ({_rows.Count})";
        ShowSafeText.Text = $"Safe to Delete ({Count(Verdict.Safe)})";
        ShowCheckText.Text = $"Check First ({Count(Verdict.CheckFirst)})";
        ShowKeepText.Text = $"Keep ({Count(Verdict.Keep)})";
        TickSafeButton.IsEnabled = Count(Verdict.Safe) > 0;

        var filter = Filter;
        FileList.ItemsSource = filter is null ? _rows : _rows.Where(r => r.Verdict.Verdict == filter).ToList();
        var drive = _scan.Root.TrimEnd('\\');
        FilesLine.Text = _scan.Stopped
            ? $"The {_rows.Count} biggest files found on {drive} before the scan stopped."
            : $"The {_rows.Count} biggest files on {drive}. Tick what you want gone.";
        // Novices ask why some boxes cannot be ticked: say it on the page, not only on hover.
        if (_rows.Any(r => !r.CanMove)) FilesLine.Text += " Files tagged KEEP (Windows, programs, games) cannot be ticked.";
        RefreshFooter();
    }

    private void TickSafe_Click(object sender, RoutedEventArgs e)
    {
        var safe = _rows.Where(r => r.Verdict.Verdict == Verdict.Safe).ToList();
        foreach (var row in safe) row.IsTicked = true;
        if (safe.Count > 0) Say($"Ticked {safe.Count} safe file{(safe.Count == 1 ? "" : "s")}: {Sizes.Spoken(safe.Sum(r => r.File.Size))}. Click Move to Recycle Bin when ye be ready.");
    }

    /// <summary>The file rows of the page that is open now (Biggest Files or Old Downloads).</summary>
    private List<FileRow> TickableRows => _tab switch
    {
        Tab.Downloads => _downloadRows,
        Tab.Dupes => _dupes.SelectMany(d => d.Rows).ToList(),
        _ => _rows,
    };

    private void Untick_Click(object sender, RoutedEventArgs e)
    {
        if (_tab is Tab.Downloads or Tab.Dupes)
        {
            foreach (var row in TickableRows) row.IsTicked = false;
            return;
        }
        foreach (var row in _rows) row.IsTicked = false;
    }

    private void ShowFile_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is FileRow row) ShowInExplorer(row.File.Path, select: true);
    }

    private async void Move_Click(object sender, RoutedEventArgs e)
    {
        if (_tab == Tab.Clean)
        {
            Forget(CleanMoveAsync());
            return;
        }
        var ticked = TickableRows.Where(r => r.IsTicked).ToList();
        if (ticked.Count == 0 || (_tab == Tab.Files && _scan is null))
        {
            Say(CaptainQuotes.NothingTicked);
            return;
        }
        var total = ticked.Sum(r => r.File.Size);
        var confirmed = CaptainDialog.Confirm(this,
            $"Move {ticked.Count} file{(ticked.Count == 1 ? "" : "s")} to the Recycle Bin?",
            $"Together: {Sizes.Text(total)}. You can get them back from the Recycle Bin until you empty it.",
            ticked.Select(r => (r.Name, r.SizeText)).ToList(),
            "Move to Recycle Bin");
        if (!confirmed)
        {
            Say(CaptainQuotes.NothingMoved, parrotMayTalk: false);
            return;
        }

        var owner = new WindowInteropHelper(this).Handle;
        var results = new List<(FileRow Row, MoveResult Result)>();
        Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
        try
        {
            if (ticked.Count <= 20)
                foreach (var row in ticked) results.Add((row, RecycleBin.Move(owner, row.File.Path, row.File.Size)));
            else
            {
                // Many files: move them in batches on their own thread, so the window does not freeze.
                IsEnabled = false;
                var list = ticked.Select(r => (r.File.Path, r.File.Size)).ToList();
                var many = await RunOnStaThread(() => RecycleBin.MoveMany(owner, list));
                var byPath = new Dictionary<string, MoveResult>(StringComparer.OrdinalIgnoreCase);
                foreach (var r in many) byPath[r.Path] = r;
                foreach (var row in ticked)
                    results.Add((row, byPath.TryGetValue(row.File.Path, out var r)
                        ? r : new MoveResult(row.File.Path, row.File.Size, MoveProblem.Failed)));
            }
        }
        finally
        {
            Mouse.OverrideCursor = null;
            IsEnabled = true;
        }

        var moved = results.Where(r => r.Result.Problem == MoveProblem.None).Select(r => r.Row).ToList();
        var notMoved = results.Where(r => r.Result.Problem != MoveProblem.None).ToList();
        var gone = results.Where(r => r.Result.Problem == MoveProblem.Gone).Select(r => r.Row).ToList();
        var freed = moved.Sum(r => r.File.Size);
        if (moved.Count > 0) _lastMoved = moved.Select(r => (r.File.Path, r.File.Size)).ToList();
        Log.Info("move", $"Moved {moved.Count} of {ticked.Count} files to the Recycle Bin, {Sizes.Text(freed)}; " +
                         string.Join(", ", notMoved.GroupBy(n => n.Result.Problem).Select(g => $"{g.Key}: {g.Count()}")));

        foreach (var row in notMoved) row.Row.IsTicked = false;
        foreach (var scan in _scans.Values) scan.Forget(moved.Concat(gone).Select(r => r.File));
        if (_scan is not null) ShowResult(_scan);
        if (_tab == Tab.Downloads) Forget(LoadDownloadsAsync());
        // Always, not only on the Duplicate Files page: a moved copy must not count as the copy that stays.
        if (_dupes.Count > 0) ForgetDuplicates(moved.Concat(gone).Select(r => r.File.Path));
        LoadDrives();

        var message = moved.Count == 0
            ? "Nothing was moved. Your files are where they were."
            : $"{moved.Count} file{(moved.Count == 1 ? " is" : "s are")} in the Recycle Bin now. You freed {Sizes.Text(freed)}.\n\n" +
              "Changed your mind? Click Undo Last Move at the bottom right to put them back.";
        var problems = notMoved.Where(n => n.Result.Problem != MoveProblem.Gone)
            .Select(n => (n.Row.Name, RecycleBin.Explain(n.Result.Problem))).ToList();
        if (problems.Count > 0) message += $"\n\nNot moved ({problems.Count}):";
        CaptainDialog.Show(this, moved.Count == 0 ? "Nothing moved." : "Done.", message, problems.Count > 0 ? problems : null);
        Say(moved.Count > 0 ? CaptainQuotes.Moved(moved.Count, freed) : CaptainQuotes.NothingMoved);
    }

    // ---------- Quick Clean ----------

    /// <summary>Runs a task without waiting. An error still reaches the normal error box and the log.</summary>
    private static async void Forget(Task task) => await task;

    private void CleanLook_Click(object sender, RoutedEventArgs e) => Forget(LookForJunkAsync(talk: true));

    private async Task LookForJunkAsync(bool talk)
    {
        CleanLookButton.IsEnabled = false;
        if (talk) Say(CaptainQuotes.CleanLooking, parrotMayTalk: false);
        IReadOnlyList<CleanGroup> groups;
        try
        {
            var folders = PcFolders.Read();
            var now = DateTime.Now;
            groups = await Task.Run(() => QuickClean.Find(folders, now));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Log.Info("clean", "Look failed: " + ex.GetType().Name);
            groups = Array.Empty<CleanGroup>();
        }
        finally { CleanLookButton.IsEnabled = true; }

        _cleanLooked = true;
        _cleanRows = groups.Select(g => new CleanRow(g)).ToList();
        foreach (var row in _cleanRows) row.PropertyChanged += (_, _) => RefreshFooter();
        CleanList.ItemsSource = _cleanRows;
        CleanLookButton.Content = "Look Again";
        var total = groups.Sum(g => g.Size);
        CleanLine.Text = total > 0 ? $"Found {Sizes.Text(total)} of junk. Tick what you want gone." : "No junk found right now.";
        Log.Info("clean", string.Join(", ", groups.Select(g => $"{g.Kind}: {g.Files.Count} files, {Sizes.Text(g.Size)}")));
        RefreshFooter();
        if (talk && _tab == Tab.Clean) Say(CaptainQuotes.CleanFound(total));
    }

    private async Task CleanMoveAsync()
    {
        var ticked = _cleanRows.Where(r => r.IsTicked).ToList();
        if (ticked.Count == 0)
        {
            Say(CaptainQuotes.NothingTicked);
            return;
        }
        var files = ticked.SelectMany(r => r.Group.Files).ToList();
        var total = files.Sum(f => f.Size);
        var confirmed = CaptainDialog.Confirm(this,
            $"Move {files.Count:N0} file{(files.Count == 1 ? "" : "s")} to the Recycle Bin?",
            $"Together: {Sizes.Text(total)}. You can get them back from the Recycle Bin until you empty it.",
            ticked.Select(r => (r.Title, $"{r.SizeText} · {r.CountText}")).ToList(),
            "Move to Recycle Bin");
        if (!confirmed)
        {
            Say(CaptainQuotes.NothingMoved, parrotMayTalk: false);
            return;
        }

        List<MoveResult> results;
        Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
        // The move runs on its own thread, so the window stays responsive and the Captain can talk meanwhile.
        var owner = new WindowInteropHelper(this).Handle;
        var list = files.Select(f => (f.Path, f.Size)).ToList();
        IsEnabled = false;
        Say($"Haulin' {files.Count:N0} files to the Recycle Bin...", parrotMayTalk: false);
        try { results = await RunOnStaThread(() => RecycleBin.MoveMany(owner, list)); }
        finally
        {
            Mouse.OverrideCursor = null;
            IsEnabled = true;
        }

        var moved = results.Where(r => r.Problem == MoveProblem.None).ToList();
        var freed = moved.Sum(r => r.Size);
        if (moved.Count > 0) _lastMoved = moved.Select(r => (r.Path, r.Size)).ToList();
        var problems = results.Where(r => r.Problem is not (MoveProblem.None or MoveProblem.Gone))
            .GroupBy(r => r.Problem).ToList();
        Log.Info("clean", $"Moved {moved.Count} of {files.Count} files to the Recycle Bin, {Sizes.Text(freed)}; " +
                          string.Join(", ", problems.Select(g => $"{g.Key}: {g.Count()}")));

        var message = moved.Count == 0
            ? "Nothing was moved. Your files are where they were."
            : $"{moved.Count:N0} file{(moved.Count == 1 ? " is" : "s are")} in the Recycle Bin now. You freed {Sizes.Text(freed)}.\n\n" +
              "Changed your mind? Click Undo Last Move at the bottom right to put them back.";
        var lines = problems.Select(g => ($"{g.Count():N0} file{(g.Count() == 1 ? "" : "s")}", RecycleBin.Explain(g.Key))).ToList();
        if (lines.Count > 0) message += "\n\nNot moved:";
        CaptainDialog.Show(this, moved.Count == 0 ? "Nothing moved." : "Done.", message, lines.Count > 0 ? lines : null);
        Say(moved.Count > 0 ? CaptainQuotes.Moved(moved.Count, freed) : CaptainQuotes.NothingMoved);
        var movedPaths = moved.Select(r => r.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var scan in _scans.Values) scan.Forget(files.Where(f => movedPaths.Contains(f.Path)));
        // A new list (not Clear): the old one may still be shown on the Old Downloads page.
        _downloadRows = new();
        DownloadList.ItemsSource = null;
        if (_dupes.Count > 0) ForgetDuplicates(movedPaths);
        if (_scan is not null) ShowResult(_scan);
        LoadDrives();
        Forget(LookForJunkAsync(talk: false));
    }

    /// <summary>Runs Windows shell work (the Recycle Bin) on a separate STA thread and waits for it without blocking the window.</summary>
    private static Task<T> RunOnStaThread<T>(Func<T> work)
    {
        var done = new TaskCompletionSource<T>();
        var thread = new Thread(() =>
        {
            try { done.SetResult(work()); }
            catch (Exception ex) { done.SetException(ex); }
        }) { IsBackground = true };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return done.Task;
    }

    // ---------- Undo ----------

    private void Undo_Click(object sender, RoutedEventArgs e)
    {
        if (_lastMoved.Count == 0) return;
        var total = _lastMoved.Sum(f => f.Size);
        if (!CaptainDialog.Confirm(this, $"Put {_lastMoved.Count:N0} file{(_lastMoved.Count == 1 ? "" : "s")} back?",
                $"Together: {Sizes.Text(total)}. Captain Storage takes them out of the Recycle Bin and puts them back in their old folders.",
                _lastMoved.Take(200).Select(f => (System.IO.Path.GetFileName(f.Path), Sizes.Text(f.Size))).ToList(), "Put Them Back"))
            return;

        List<string> back;
        Mouse.OverrideCursor = System.Windows.Input.Cursors.Wait;
        try { back = RecycleBin.Restore(_lastMoved); }
        finally { Mouse.OverrideCursor = null; }
        var missing = _lastMoved.Count - back.Count;
        Log.Info("undo", $"Put back {back.Count} of {_lastMoved.Count} files");
        _lastMoved = new();
        RefreshFooter();
        LoadDrives();
        if (_cleanLooked) Forget(LookForJunkAsync(talk: false));
        if (_tab == Tab.Downloads) Forget(LoadDownloadsAsync());

        var message = back.Count == 0
            ? "No file was put back. They may have left the Recycle Bin already (emptied or restored by hand)."
            : $"{back.Count:N0} file{(back.Count == 1 ? " is" : "s are")} back in {(back.Count == 1 ? "its" : "their")} old folder{(back.Count == 1 ? "" : "s")}." +
              (missing > 0 ? $"\n\n{missing:N0} could not be found in the Recycle Bin. Open the Recycle Bin on your desktop to look for them." : "") +
              (_scans.Count > 0 ? "\n\nScan the drive again to see them in Biggest Files and Biggest Folders." : "");
        CaptainDialog.Show(this, back.Count == 0 ? "Nothing put back." : "Done.", message);
        Say(back.Count > 0 ? CaptainQuotes.PutBack(back.Count) : CaptainQuotes.NothingMoved);
    }

    // ---------- Old Downloads ----------

    private void TickShown_Click(object sender, RoutedEventArgs e)
    {
        if (DownloadList.ItemsSource is not IEnumerable<FileRow> shown) return;
        foreach (var row in shown.Where(r => r.CanMove)) row.IsTicked = true;
    }

    /// <summary>Reads the Downloads folder again (fast: only the files right in it). Ticks are kept by path.</summary>
    private async Task OpenDownloadsAsync()
    {
        await LoadDownloadsAsync();
        if (_tab == Tab.Downloads) Say(CaptainQuotes.DownloadsPage(_downloadRows.Count));
    }

    /// <summary>Reads the Downloads folder on a worker thread, so a big folder does not freeze the window.</summary>
    private async Task LoadDownloadsAsync()
    {
        var load = ++_downloadsLoad;
        var now = DateTime.Now;
        var downloads = PcFolders.Downloads();
        var rules = _rules;
        var rows = await Task.Run(() => OldDownloads.Find(downloads)
            .Select(f =>
            {
                var where = OldDownloads.Where(f.Path, downloads);
                return new FileRow(f, rules.Judge(f), $"Downloaded {OldDownloads.Age(f.LastWrite, now)}{(where.Length > 0 ? " · " + where : "")}");
            })
            .ToList());
        // A newer load started meanwhile: its list wins. Ticks made while this load ran are kept.
        if (load != _downloadsLoad) return;
        var ticked = _downloadRows.Where(r => r.IsTicked).Select(r => r.File.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _downloadRows = rows;
        foreach (var row in _downloadRows)
        {
            if (ticked.Contains(row.File.Path)) row.IsTicked = true;
            row.PropertyChanged += (_, _) => RefreshFooter();
        }
        RefreshDownloads();
    }

    private TimeSpan? AgeFilter =>
        AgeMonth.IsChecked == true ? TimeSpan.FromDays(30)
        : AgeHalf.IsChecked == true ? TimeSpan.FromDays(182)
        : AgeYear.IsChecked == true ? TimeSpan.FromDays(365)
        : null;

    private void Age_Checked(object sender, RoutedEventArgs e)
    {
        if (IsInitialized) RefreshDownloads();
    }

    private void RefreshDownloads()
    {
        var now = DateTime.Now;
        int Older(int days) => _downloadRows.Count(r => now - r.File.LastWrite >= TimeSpan.FromDays(days));
        AgeMonthText.Text = $"Older than 1 Month ({Older(30)})";
        AgeHalfText.Text = $"Older than 6 Months ({Older(182)})";
        AgeYearText.Text = $"Older than 1 Year ({Older(365)})";
        AgeAllText.Text = $"All ({_downloadRows.Count})";

        var age = AgeFilter;
        var shown = age is { } a ? _downloadRows.Where(r => now - r.File.LastWrite >= a).ToList() : _downloadRows;
        // A row that is hidden by the filter is not moved by accident.
        foreach (var row in _downloadRows.Except(shown)) row.IsTicked = false;
        DownloadList.ItemsSource = shown;
        TickShownButton.IsEnabled = shown.Any(r => r.CanMove);
        DownloadList.Visibility = Vis(shown.Count > 0);
        DownloadsEmpty.Visibility = Vis(shown.Count == 0);
        DownloadsEmptyLine.Text = _downloadRows.Count == 0 ? "Your Downloads folder has no files." : "No files this old in your Downloads folder.";
        var total = shown.Sum(r => r.File.Size);
        DownloadsLine.Text = shown.Count == 0
            ? "Old downloads are often forgotten."
            : $"{shown.Count} file{(shown.Count == 1 ? "" : "s")}, {Sizes.Text(total)} together. Oldest first.";
        RefreshFooter();
    }

    // ---------- Duplicate Files ----------

    private async void DupesFind_Click(object sender, RoutedEventArgs e) => await FindDuplicatesAsync();

    private async Task FindDuplicatesAsync()
    {
        if (_dupesBusy) return;
        _dupesBusy = true;
        _dupesCancel = new CancellationTokenSource();
        DupesFindButton.IsEnabled = false;
        DupesStopButton.Visibility = Visibility.Visible;
        DupesTickButton.Visibility = Visibility.Collapsed;
        DupesProgress.Text = "Listing files...";
        RefreshFooter();
        Say(CaptainQuotes.DupesSearching, parrotMayTalk: false);

        var folders = PcFolders.Read();
        var appData = System.IO.Path.Combine(folders.UserProfile, "AppData");
        var progress = new Progress<DuplicateProgress>(p => DupesProgress.Text = p.ToCompare == 0
            ? $"Listing files... {p.FilesListed:N0}"
            : $"Comparing... {p.Compared:N0} of {p.ToCompare:N0} files");
        var cancel = _dupesCancel.Token;
        var started = DateTime.Now;
        IReadOnlyList<DuplicateGroup> groups = Array.Empty<DuplicateGroup>();
        var stopped = false;
        try
        {
            groups = await Task.Run(() => new DuplicateFinder().Find(folders.UserProfile,
                f => PathText.IsAtOrUnder(f, appData) || PathText.IsAtOrUnder(f, folders.LocalAppData) || PathText.IsAtOrUnder(f, folders.RoamingAppData)
                     || IsToolFolder(PathText.NameOf(f)),
                progress, cancel));
        }
        catch (OperationCanceledException) { stopped = true; }
        finally
        {
            _dupesBusy = false;
            DupesFindButton.IsEnabled = true;
            DupesStopButton.Visibility = Visibility.Collapsed;
        }

        _dupesSearched = true;
        DupesFindButton.Content = "Search Again";
        Log.Info("dupes", stopped ? "Stopped" : $"{groups.Count} groups, {Sizes.Text(groups.Sum(g => g.Extra))} extra, {(DateTime.Now - started).TotalSeconds:N0} s");
        if (stopped)
        {
            DupesProgress.Text = "Search stopped.";
            Say(CaptainQuotes.ScanStopped);
            RefreshFooter();
            return;
        }
        ShowDuplicates(groups);
        DupesProgress.Text = "";
        Say(CaptainQuotes.DupesFound(groups.Count, groups.Sum(g => g.Extra)));
    }

    /// <summary>
    /// Folders that belong to tools, not to the user: dot folders in the user folder (.cargo, .nuget, .vscode, .git
    /// and so on) and node_modules. Their copies are on purpose, and removing one can break the tool.
    /// </summary>
    private static bool IsToolFolder(string name) =>
        name.StartsWith('.') || name.Equals("node_modules", StringComparison.OrdinalIgnoreCase);

    private void DupesStop_Click(object sender, RoutedEventArgs e) => _dupesCancel?.Cancel();

    private void ShowDuplicates(IEnumerable<DuplicateGroup> groups)
    {
        _dupes = groups.Select(g => new DuplicateRow(g, g.Copies.Select(f => new FileRow(f, _rules.Judge(f), showSize: false)).ToList())).ToList();
        foreach (var dupe in _dupes)
            foreach (var row in dupe.Rows)
                row.PropertyChanged += (_, _) => KeepOneCopy(dupe, row);
        DupesList.ItemsSource = _dupes;
        RefreshDupes();
    }

    /// <summary>One copy of every file always stays: the last unticked copy cannot be ticked.</summary>
    private void KeepOneCopy(DuplicateRow dupe, FileRow changed)
    {
        if (changed.IsTicked && dupe.Rows.All(r => r.IsTicked))
        {
            changed.IsTicked = false;
            Say(CaptainQuotes.KeepOneCopy);
            return;
        }
        RefreshFooter();
    }

    private void DupesTick_Click(object sender, RoutedEventArgs e)
    {
        var count = 0;
        long bytes = 0;
        foreach (var dupe in _dupes)
            foreach (var row in dupe.Rows.Skip(1).Where(r => r.CanMove))
            {
                if (!row.IsTicked) { count++; bytes += row.File.Size; }
                row.IsTicked = true;
            }
        if (count > 0) Say($"Ticked {count} extra cop{(count == 1 ? "y" : "ies")}: {Sizes.Spoken(bytes)}. The oldest copy stays. Check the list first, matey.");
    }

    /// <summary>Takes moved files out of the list; a file with only one copy left is no duplicate any more.</summary>
    private void ForgetDuplicates(IEnumerable<string> paths)
    {
        var gone = paths.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var ticked = _dupes.SelectMany(d => d.Rows).Where(r => r.IsTicked).Select(r => r.File.Path).ToHashSet(StringComparer.OrdinalIgnoreCase);
        ShowDuplicates(_dupes
            .Select(d => d.Group.Copies.Where(c => !gone.Contains(c.Path)).ToList())
            .Where(c => c.Count > 1)
            .Select(c => new DuplicateGroup(c)));
        // Keep the user's ticks. KeepOneCopy still unticks the last copy of a file.
        foreach (var row in _dupes.SelectMany(d => d.Rows))
            if (ticked.Contains(row.File.Path)) row.IsTicked = true;
    }

    private void RefreshDupes()
    {
        DupesScroll.Visibility = Vis(_dupes.Count > 0);
        DupesEmpty.Visibility = Vis(_dupesSearched && _dupes.Count == 0);
        DupesTickButton.Visibility = Vis(_dupes.Count > 0);
        var extra = _dupes.Sum(d => d.Group.Extra);
        DupesLine.Text = _dupes.Count == 0
            ? "Files saved more than one time. One copy always stays."
            : $"{_dupes.Count} file{(_dupes.Count == 1 ? "" : "s")} with copies. The extra copies use {Sizes.Text(extra)}.";
        RefreshFooter();
    }

    // ---------- Biggest Folders ----------

    private void RefreshFolders()
    {
        if (_scan is null) return;
        var folder = _folder ?? _scan.Tree;
        var rows = new List<FolderRow>();
        foreach (var child in folder.Children)
        {
            rows.Add(new FolderRow(child, child.Name, child.Size, folder.Size, "\U0001F4C1",
                child.Locked ? "Windows does not let normal programs look inside this folder." : "Click to look inside.",
                locked: child.Locked && child.Size == 0));
        }
        if (folder.SmallFolders.Count > 0)
            rows.Add(new FolderRow(null, $"{folder.SmallFolders.Count} smaller folders", folder.SmallFolders.Size, folder.Size, "\U0001F5C3",
                "Folders under 1 MB each, added up."));
        if (folder.OwnFiles > 0)
            rows.Add(new FolderRow(null, "Files right in this folder", folder.OwnFiles, folder.Size, "\U0001F4C4",
                "The files that are directly in this folder, not in a subfolder. See them on the Biggest Files page."));
        rows.Sort((a, b) => b.Size.CompareTo(a.Size));
        FolderList.ItemsSource = rows;
        FolderScroll.ScrollToTop();

        Crumbs.Children.Clear();
        var chain = new List<FolderNode>();
        for (var node = folder; node is not null; node = ParentOf(node)) chain.Insert(0, node);
        for (var i = 0; i < chain.Count; i++)
        {
            var node = chain[i];
            if (i > 0)
            {
                var arrow = new TextBlock { Text = "›", Margin = new Thickness(6, 0, 6, 4), VerticalAlignment = VerticalAlignment.Center };
                arrow.SetResourceReference(TextBlock.ForegroundProperty, "MutedBrush");
                Crumbs.Children.Add(arrow);
            }
            var crumb = new Button
            {
                Content = i == 0 ? node.Path.TrimEnd('\\') : node.Name,
                Style = (Style)FindResource("GhostButton"),
                Padding = new Thickness(10, 4, 10, 4),
                Margin = new Thickness(0, 0, 0, 4),
                IsEnabled = node != folder,
                ToolTip = node.Path,
            };
            crumb.Click += (_, _) => OpenFolderNode(node);
            Crumbs.Children.Add(crumb);
        }
        FoldersLine.Text = folder.Locked && folder.Size == 0
            ? "Windows did not let the scan look inside this folder."
            : $"{Sizes.Text(folder.Size)} in {folder.FileCount.ToString("N0", CultureInfo.CurrentCulture)} files. Click a folder to look inside.";
        RefreshFooter();
    }

    private FolderNode? ParentOf(FolderNode node)
    {
        if (_scan is null || node == _scan.Tree) return null;
        return _scan.Find(PathText.FolderOf(node.Path)) ?? _scan.Tree;
    }

    private void OpenFolderNode(FolderNode node)
    {
        _folder = node;
        RefreshFolders();
    }

    private void FolderRow_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is FolderRow { Node: { } node, CanOpen: true }) OpenFolderNode(node);
    }

    private void Up_Click(object sender, RoutedEventArgs e)
    {
        if (_folder is not null && ParentOf(_folder) is { } parent) OpenFolderNode(parent);
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        if (_folder is not null) ShowInExplorer(_folder.Path, select: false);
    }

    // ---------- Game Space ----------

    /// <summary>Reads the game lists of Steam, Epic and GOG (read only, on a worker thread).</summary>
    private async Task LoadGamesAsync()
    {
        if (_gamesBusy) return;
        _gamesBusy = true;
        GamesLine.Text = "Looking for your games...";
        GamesEmpty.Visibility = Visibility.Collapsed;
        Say(CaptainQuotes.GamesLooking, parrotMayTalk: false);
        try
        {
            var games = await Task.Run(() => GameFinder.FindAll());
            var now = DateTime.Now;
            _gameRows = games.Select(g => new GameRow(g, now)).ToList();
            _gamesLooked = true;
        }
        finally { _gamesBusy = false; }
        ShowGames();
        if (_tab == Tab.Games)
            Say(CaptainQuotes.GamesPage(_gameRows.Count, _gameRows.Count(g => g.NotPlayedLately)));
    }

    private void ShowGames()
    {
        var old = _gameRows.Where(g => g.NotPlayedLately).ToList();
        var shown = GamesOld.IsChecked == true ? old : _gameRows;
        GameList.ItemsSource = shown;
        GamesAllText.Text = $"All Games ({_gameRows.Count})";
        GamesOldText.Text = $"Not Played in 6 Months ({old.Count})";
        GamesBar.Visibility = Vis(_gameRows.Count > 0);
        GameList.Visibility = Vis(shown.Count > 0);
        GamesEmpty.Visibility = Vis(shown.Count == 0);
        // With games, Look Again is in the bar above; the empty card needs its own only when the bar is hidden.
        GamesEmptyButtons.Visibility = Vis(_gameRows.Count == 0);
        GamesEmptyLine.Text = _gameRows.Count == 0
            ? "Captain Storage found no Steam, Epic or GOG games on this PC."
            : "You played every game in the last 6 months (as far as Steam knows).";
        var total = _gameRows.Sum(g => g.Game.Size);
        GamesLine.Text = _gameRows.Count == 0
            ? "Games are often the biggest things on a PC."
            : old.Count == 0
                ? $"{_gameRows.Count} game{(_gameRows.Count == 1 ? "" : "s")} use {Sizes.Text(total)}."
                : $"{_gameRows.Count} game{(_gameRows.Count == 1 ? "" : "s")} use {Sizes.Text(total)}. " +
                  $"{old.Count} not played in 6 months use {Sizes.Text(old.Sum(g => g.Game.Size))}.";
    }

    private void GamesFilter_Checked(object sender, RoutedEventArgs e)
    {
        if (IsInitialized && _gamesLooked) ShowGames();
    }

    private void GamesRefresh_Click(object sender, RoutedEventArgs e) => Forget(LoadGamesAsync());

    private void ShowGame_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is GameRow row) ShowInExplorer(row.Folder, select: false);
    }

    /// <summary>
    /// The store uninstalls the game, never Captain Storage. Steam: two confirmations here (the second says it cannot
    /// be undone), then Steam asks one more time. Epic and GOG: steps, then the page where the user does it.
    /// </summary>
    private void UninstallGame_Click(object sender, RoutedEventArgs e)
    {
        if ((sender as FrameworkElement)?.DataContext is not GameRow row) return;
        var game = row.Game;
        var lines = new List<(string, string)> { (row.Name, row.SizeText) };
        if (game.Store == GameStore.Steam)
        {
            if (!CaptainDialog.Confirm(this, $"Uninstall {row.Name}?", SteamAskText(row), lines, "Continue") ||
                !CaptainDialog.Confirm(this, "This cannot be undone.", SteamFinalText(row), null, "Open Steam Uninstall"))
            {
                Say(CaptainQuotes.NothingMoved, parrotMayTalk: false);
                return;
            }
        }
        else
        {
            var steps = game.Store == GameStore.Epic
                ? $"Captain Storage opens your Epic Games library. There, click the three dots (...) on {row.Name}, then Uninstall."
                : $"Captain Storage opens Windows Installed apps. There, find {row.Name}, click the three dots (...), then Uninstall.";
            if (!CaptainDialog.Confirm(this, $"Uninstall {row.Name}?",
                    steps + " An uninstalled game does not go to the Recycle Bin: to play it again, you must download it again.",
                    lines, row.UninstallText)) return;
        }

        if (!GameFinder.OpenUninstall(game))
        {
            CaptainDialog.Show(this, "It did not open.",
                game.Store == GameStore.Steam
                    ? "Windows could not start Steam. Open Steam yourself and uninstall the game from your Library."
                    : "Windows could not open that page. Uninstall the game from the store app or from Windows Settings > Apps.");
            return;
        }
        Say(CaptainQuotes.GameUninstall, parrotMayTalk: false);
        CaptainDialog.Show(this, game.Store == GameStore.Steam ? "Steam is open." : "The page is open.",
            "Nothing is removed until you confirm there. When it is done, click Look Again to update this list.");
    }

    private static string SteamAskText(GameRow row) =>
        $"Steam will remove the game and free about {row.SizeText}. Steam asks you one more time before it starts.";

    private static string SteamFinalText(GameRow row) =>
        "An uninstalled game does not go to the Recycle Bin, and Undo Last Move cannot bring it back. " +
        $"To play it again, you must download it again ({row.SizeText}). Saved games in Steam Cloud usually stay; " +
        "games without cloud saves can lose them.";

    private void ShowInExplorer(string path, bool select)
    {
        try
        {
            var args = select ? $"/select,\"{path}\"" : $"\"{path}\"";
            Process.Start(new ProcessStartInfo("explorer.exe", args) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or IOException)
        {
            Log.Warn("explorer", ex.GetType().Name);
            CaptainDialog.Show(this, "File Explorer did not open.", "Windows could not open File Explorer. Try again in a moment.");
        }
    }

    // ---------- Online / Offline ----------

    private void Network_Click(object sender, RoutedEventArgs e)
    {
        Network.SetEnabled(!Network.Enabled);
        Log.Info("network", Network.Enabled ? "Set Online" : "Set Offline");
        Say(Network.Enabled
            ? "Online. I only go online when ye send a bug report or a feature request."
            : "Offline. I make no connections at all. Yer files never leave this PC anyway.");
    }

    private void RefreshNetworkButton()
    {
        var (text, fg, bg, tip) = !Network.Enabled
            ? ("Offline", "BadBrush", "BadTagBrush", "Captain Storage makes no connections. It only goes online to send a report that you write. Click to go Online.")
            : !Network.Connected
                ? ("No connection", "BadBrush", "BadTagBrush", "Windows has no internet connection. Reports cannot be sent now. Click to go Offline.")
                : ("Online", "OkBrush", "OkTagBrush", "You can send bug reports and feature requests. Nothing else goes online. Click to go Offline.");
        NetworkText.Text = text;
        NetworkButton.SetResourceReference(ForegroundProperty, fg);
        NetworkButton.SetResourceReference(BorderBrushProperty, fg);
        NetworkButton.SetResourceReference(BackgroundProperty, bg);
        NetworkButton.ToolTip = tip;
    }

    // ---------- Settings menu ----------

    private DateTime _menuClosedAt = DateTime.MinValue;

    private void Gear_Click(object sender, RoutedEventArgs e)
    {
        // A click on the gear while the menu is open first closes the menu (click outside it). Do not open it again then.
        if ((DateTime.UtcNow - _menuClosedAt).TotalMilliseconds < 300) return;
        SettingsMenu.IsOpen = !SettingsMenu.IsOpen;
    }

    private void SettingsMenu_Closed(object? sender, EventArgs e) => _menuClosedAt = DateTime.UtcNow;

    private void Theme_Click(object sender, RoutedEventArgs e)
    {
        Theme.Next();
        Log.Info("settings", $"Theme {Theme.Choice}");
        Say(Theme.Choice switch
        {
            ThemeChoice.Light => "Calm seas! The light theme.",
            ThemeChoice.Dark => "Midnight voyage. The dark theme, matey.",
            _ => "I follow the Windows setting for light or dark apps. I only read it.",
        });
    }

    private void RefreshThemeButton()
    {
        ThemeIcon.Text = Theme.IsLight ? "☀" : "\U0001F319";
        ThemeText.Text = "Theme: " + Theme.ChoiceText;
        ThemeButton.ToolTip = "Click to change the colors: Same as Windows, Dark or Light. " +
                              "\"Same as Windows\" follows the Windows setting for light or dark apps. Captain Storage only reads it.";
    }

    private void Costume_Click(object sender, RoutedEventArgs e)
    {
        HolidayCostume.Toggle();
        Log.Info("settings", $"Holiday costumes {(HolidayCostume.Enabled ? "on" : "off")}");
        Say(HolidayCostume.Enabled
            ? "Holiday costumes on! Near a holiday, me parrot and I dress up."
            : "Holiday costumes off. Me normal coat all year.");
    }

    private void RefreshCostumeButton()
    {
        CostumeText.Text = "Holiday Costumes: " + (HolidayCostume.Enabled ? "On" : "Off");
        CostumeButton.ToolTip = "Near a holiday (7 days before to 1 day after), the Captain and Parrot-byte wear costumes: Halloween, Christmas, " +
                                "New Year, Valentine's Day, St. Patrick's Day, Easter, 4th of July and Thanksgiving. " +
                                "Only your PC clock is used. Click to turn costumes on or off." +
                                (HolidayCostume.Current != Holiday.None ? $"\nNow: {HolidayCostume.Name(HolidayCostume.Current)}." : "");
    }

    private void ReportBug_Click(object sender, RoutedEventArgs e)
    {
        SettingsMenu.IsOpen = false;
        ReportDialog.Open(this, ReportKind.Bug, _tab.ToString());
    }

    private void RequestFeature_Click(object sender, RoutedEventArgs e)
    {
        SettingsMenu.IsOpen = false;
        ReportDialog.Open(this, ReportKind.Feature, _tab.ToString());
    }

    private void OpenLogs_Click(object sender, RoutedEventArgs e)
    {
        SettingsMenu.IsOpen = false;
        try
        {
            Directory.CreateDirectory(Log.Folder);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{Log.Folder}\"") { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.ComponentModel.Win32Exception)
        {
            CaptainDialog.Show(this, "The folder did not open.", $"The logs are here:\n{Log.Folder}");
        }
    }

    // ---------- Window size: tall layout and the Captain's size ----------

    private bool? _tall;
    private readonly Dictionary<FrameworkElement, Thickness> _sidebarMargins = new();

    /// <summary>On a narrow window the Captain steps out, so the content and buttons keep their space.</summary>
    private void Main_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var room = e.NewSize.Width >= 900;
        DeckColumn.Width = new GridLength(room ? 300 : 0);
        Captain.Visibility = Waves.Visibility = Vis(room);
        FitCards(e.NewSize.Width - (room ? 300 : 0));
    }

    /// <summary>
    /// Cards fill the page row: as many columns as fit at 340 px or more, then all the same width (max 520 px).
    /// So two drives sit side by side in a normal window, and one card never leaves a big empty gap.
    /// </summary>
    private void FitCards(double pageWidth)
    {
        const double gap = 14, min = 340, max = 520;
        var room = Math.Max(min, pageWidth - 32 - 16 - 2);   // page padding left and right, rounding
        var columns = Math.Max(1, (int)Math.Floor((room + gap) / (min + gap)));
        var width = Math.Min(max, Math.Floor((room + gap) / columns - gap));
        Resources["CardWidth"] = width;
    }

    private void Root_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        Captain.FitTo(e.NewSize.Height);
        var tall = e.NewSize.Height > e.NewSize.Width;
        if (tall == _tall) return;
        _tall = tall;
        UseTallLayout(tall);
    }

    /// <summary>Tall window (vertical monitor): the sidebar becomes a top bar. Wide window: the normal sidebar.</summary>
    private void UseTallLayout(bool tall)
    {
        FrameworkElement[] parts = { LogoBlock, TabList, SidebarFooter };
        if (_sidebarMargins.Count == 0)
            foreach (var p in parts) _sidebarMargins[p] = p.Margin;

        SidebarDock.Children.Clear();
        SidebarWrap.Children.Clear();
        SidebarRight.Children.Clear();
        SidebarWrap.Children.Add(SidebarRight);
        if (tall)
        {
            Place(LogoBlock, SidebarWrap, new Thickness(0, 0, 28, 0));
            Place(TabList, SidebarRight, new Thickness(0, 0, 0, 4));
            Place(SidebarFooter, SidebarRight, new Thickness(2, 0, 0, 0));
        }
        else
        {
            foreach (var p in parts)
            {
                p.Margin = _sidebarMargins[p];
                p.VerticalAlignment = VerticalAlignment.Stretch;
                p.HorizontalAlignment = HorizontalAlignment.Stretch;
                SidebarDock.Children.Add(p);
            }
        }
        FooterNote.Visibility = Vis(!tall);
        SidebarWrap.Visibility = Vis(tall);
        SidebarDock.Visibility = Vis(!tall);
        // Sidebar: one tab per line, as wide as the sidebar. Top bar: tabs side by side, wrapping when the window is narrow.
        if (tall) TabList.ClearValue(WrapPanel.ItemWidthProperty);
        else TabList.SetBinding(WrapPanel.ItemWidthProperty, new System.Windows.Data.Binding(nameof(ActualWidth)) { Source = SidebarDock });
        foreach (var tab in new[] { DrivesTab, CleanTab, DownloadsTab, GamesTab, FilesTab, DupesTab, FoldersTab })
            tab.Margin = tall ? new Thickness(0, 0, 8, 6) : new Thickness(0, 0, 0, 6);
        LogoBlock.Width = tall ? 210 : double.NaN;

        Grid.SetRow(SidebarBorder, 1);
        Grid.SetRowSpan(SidebarBorder, tall ? 1 : 2);
        Grid.SetColumnSpan(SidebarBorder, tall ? 2 : 1);
        SidebarBorder.BorderThickness = tall ? new Thickness(0, 0, 0, 1) : new Thickness(0, 0, 1, 0);

        Grid.SetRow(MainGrid, tall ? 2 : 1);
        Grid.SetRowSpan(MainGrid, tall ? 1 : 2);
        Grid.SetColumn(MainGrid, tall ? 0 : 1);
        Grid.SetColumnSpan(MainGrid, tall ? 2 : 1);
    }

    private static void Place(FrameworkElement part, Panel into, Thickness margin)
    {
        part.Margin = margin;
        part.VerticalAlignment = VerticalAlignment.Center;
        part.HorizontalAlignment = HorizontalAlignment.Left;
        into.Children.Add(part);
    }
}
