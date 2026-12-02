using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Windows;
using CaptainStorage.Core;
using CaptainStorage.Core.Cleanup;
using CaptainStorage.Core.Games;
using CaptainStorage.Core.Scanning;

namespace CaptainStorage.App.Views;

/// <summary>One internal drive on the Drive Space page.</summary>
public sealed class DriveCard
{
    public DriveCard(DriveInfo drive, ScanResult? lastScan)
    {
        Root = drive.RootDirectory.FullName;
        var label = SafeLabel(drive);
        // A drive without a name: Windows itself calls it "Local Disk".
        if (label.Length == 0) label = "Local Disk";
        Title = label.Length > 0 ? $"{Root.TrimEnd('\\')}  {label}" : Root.TrimEnd('\\');
        Total = drive.TotalSize;
        Free = drive.AvailableFreeSpace;
        LastScan = lastScan;
    }

    public string Root { get; }
    public string Title { get; }
    public long Total { get; }
    public long Free { get; }
    public long Used => Math.Max(0, Total - Free);
    public ScanResult? LastScan { get; }

    public bool AlmostFull => Total > 0 && Free < Total / 10;
    public GridLength UsedWidth => new(Math.Max(0.0001, Sizes.Share(Used, Total)), GridUnitType.Star);
    public GridLength FreeWidth => new(Math.Max(0.0001, 1 - Sizes.Share(Used, Total)), GridUnitType.Star);
    public string SpaceText => $"{Sizes.Text(Free)} free of {Sizes.Text(Total)}";
    public string BarHelp => $"Used: {Sizes.Text(Used)} ({Sizes.Share(Used, Total):P0}). Free: {Sizes.Text(Free)}.";
    public string ScanText => LastScan is null ? "Scan This Drive" : "Scan Again";
    public string LastScanText => LastScan is null ? "" :
        $"Last scan {LastScan.When:HH:mm}: {LastScan.FileCount.ToString("N0", CultureInfo.CurrentCulture)} files";

    private static string SafeLabel(DriveInfo drive)
    {
        try { return drive.VolumeLabel; }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { return ""; }
    }
}

/// <summary>One file on the Biggest Files page.</summary>
public sealed class FileRow : INotifyPropertyChanged
{
    private bool _isTicked;

    public FileRow(FoundFile file, FileVerdict verdict, string? note = null, bool showSize = true)
    {
        File = file;
        Verdict = verdict;
        Note = note;
        ShowSize = showSize;
    }

    /// <summary>False on Duplicate Files: the size is in the group header, not on every copy.</summary>
    public bool ShowSize { get; }

    /// <summary>A line shown in place of the folder (Old Downloads shows the age there).</summary>
    public string? Note { get; }
    public string SubText => Note ?? Folder;

    public FoundFile File { get; }
    public FileVerdict Verdict { get; }

    public string Name => File.Name;
    public string Folder => File.Folder;
    public string SizeText => Sizes.Text(File.Size);
    public string Kind => Verdict.Verdict.ToString();
    public bool CanMove => Verdict.CanMove;
    public string Reason => Verdict.Reason;

    public string TagText => Verdict.Verdict switch
    {
        Core.Cleanup.Verdict.Safe => "SAFE TO DELETE",
        Core.Cleanup.Verdict.Keep => "KEEP",
        _ => "CHECK FIRST",
    };

    public string TickHelp => CanMove
        ? "Tick to move this file to the Recycle Bin. Nothing moves until you click Move to Recycle Bin."
        : "This file cannot be ticked. " + Reason;

    public string Details => File.LastWrite == DateTime.MinValue
        ? File.Path
        : $"{File.Path}\nLast changed: {File.LastWrite:d}";

    public bool IsTicked
    {
        get => _isTicked;
        set
        {
            if (_isTicked == value || (value && !CanMove)) return;
            _isTicked = value;
            OnChanged();
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void OnChanged([CallerMemberName] string? name = null) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>One line on the Biggest Folders page: a folder, the files right in the folder, or the small folders together.</summary>
public sealed class FolderRow
{
    public FolderRow(FolderNode? node, string name, long size, long parentSize, string icon, string help, bool locked = false)
    {
        Node = node;
        Name = name;
        Size = size;
        Share = Sizes.Share(size, parentSize);
        Icon = icon;
        Help = help;
        Locked = locked;
    }

    public FolderNode? Node { get; }
    public string Name { get; }
    public long Size { get; }
    public double Share { get; }
    public string Icon { get; }
    public string Help { get; }
    public bool Locked { get; }

    /// <summary>A real folder that the scan could read and that has something in it.</summary>
    public bool CanOpen => Node is { Locked: false } n && (n.Children.Count > 0 || n.SmallFolders.Count > 0 || n.OwnFiles > 0);
    public string SizeText => Locked ? "Unknown" : Sizes.Text(Size);
    public string ShareText => Share < 0.01 && Size > 0 ? "under 1%" : Share.ToString("P0", CultureInfo.CurrentCulture);
    public GridLength UsedWidth => new(Math.Max(0.0001, Share), GridUnitType.Star);
    public GridLength RestWidth => new(Math.Max(0.0001, 1 - Share), GridUnitType.Star);
}

/// <summary>One group card on the Quick Clean page (for example all old temporary files).</summary>
public sealed class CleanRow : INotifyPropertyChanged
{
    private bool _isTicked;

    public CleanRow(CleanGroup group)
    {
        Group = group;
        _isTicked = group.Files.Count > 0;
    }

    public CleanGroup Group { get; }
    public string Title => Group.Title;
    public string Line => Group.Line;
    public string Help => Group.Help;
    public bool HasFiles => Group.Files.Count > 0;
    public string Icon => Group.Kind switch
    {
        CleanKind.TempFiles => "\U0001F9F9",
        CleanKind.CrashDumps => "\U0001F4A5",
        _ => "\U0001F4E5",
    };

    public string SizeText => HasFiles ? Sizes.Text(Group.Size) : "Nothing found";

    public string CountText => HasFiles
        ? $"{Group.Files.Count.ToString("N0", CultureInfo.CurrentCulture)} file{(Group.Files.Count == 1 ? "" : "s")}"
        : "";

    public string TickHelp => HasFiles
        ? "Tick to move these files to the Recycle Bin. Nothing moves until you click Move to Recycle Bin."
        : "There is nothing in this group right now.";

    public bool IsTicked
    {
        get => _isTicked;
        set
        {
            if (_isTicked == value || (value && !HasFiles)) return;
            _isTicked = value;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsTicked)));
        }
    }

    public event PropertyChangedEventHandler? PropertyChanged;
}

/// <summary>One set of copies on the Duplicate Files page.</summary>
public sealed class DuplicateRow
{
    public DuplicateRow(DuplicateGroup group, IReadOnlyList<FileRow> rows)
    {
        Group = group;
        Rows = rows;
    }

    public DuplicateGroup Group { get; }
    public IReadOnlyList<FileRow> Rows { get; }
    public string Header => $"{Rows.Count} copies of {Rows[0].Name}";
    public string SubHeader => $"{Sizes.Text(Group.Size)} each · {Sizes.Text(Group.Size * (Rows.Count - 1))} in extra copies · oldest first";
}

/// <summary>One installed game on the Game Space page.</summary>
public sealed class GameRow
{
    public GameRow(InstalledGame game, DateTime now)
    {
        Game = game;
        PlayedText = GameLibrary.PlayedText(game, now);
        NotPlayedLately = GameLibrary.NotPlayedFor(game, 6, now);
    }

    public InstalledGame Game { get; }
    public string Name => Game.Name;
    public string SizeText => Sizes.Text(Game.Size);
    public string PlayedText { get; }
    public bool NotPlayedLately { get; }
    public string Folder => Game.Folder;

    public string StoreText => Game.Store switch { GameStore.Steam => "STEAM", GameStore.Epic => "EPIC", _ => "GOG" };

    public string StoreHelp => Game.Store switch
    {
        GameStore.Steam => "Installed with Steam.",
        GameStore.Epic => "Installed with the Epic Games Launcher.",
        _ => "Installed from GOG.",
    };

    public string UninstallText => Game.Store switch
    {
        GameStore.Steam => "Uninstall in Steam",
        GameStore.Epic => "Open Epic Games",
        _ => "Open Installed Apps",
    };

    public string UninstallHelp => Game.Store switch
    {
        GameStore.Steam => "Steam removes the game, after you confirm two times. Captain Storage itself deletes nothing.",
        GameStore.Epic => "Opens your Epic Games library, where you can uninstall the game. Captain Storage itself deletes nothing.",
        _ => "Opens Windows Installed apps, where you can uninstall the game. Captain Storage itself deletes nothing.",
    };

    public string PlayedHelp => NotPlayedLately
        ? "Not played for 6 months or more. A game you do not play is often the biggest space saver."
        : Game.LastPlayed is null && !Game.NeverPlayed
            ? "This store does not save when you last played a game."
            : "From the store's own records on this PC.";
}
