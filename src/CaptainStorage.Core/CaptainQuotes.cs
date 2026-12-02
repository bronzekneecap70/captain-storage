namespace CaptainStorage.Core;

/// <summary>
/// What Captain Gigabeard and Parrot-byte say. The Captain speaks in the first person and talks like a pirate,
/// but every line that gives information stays easy to read. Parrot-byte only squawks short jokes, now and then,
/// after the Captain speaks. The bubble shows all text in capital letters.
/// </summary>
public static class CaptainQuotes
{
    public const string Catchphrase = "Arr! Ye be sailin' a full drive!";

    /// <summary>Idle sayings: one every minute or so when nothing else happens.</summary>
    public static readonly string[] Idle =
    {
        Catchphrase,
        "A tidy drive be a fast drive, matey.",
        "I never sink a file. I send it to the Recycle Bin, where ye can fish it back.",
        "Big files hide in Downloads. Always check Downloads.",
        "Arr, I smell an old installer from here.",
        "Free space be the finest treasure.",
        "Me parrot counts in bytes. I count in gigs.",
        "Ye tick, I move. Nothing goes overboard without ye.",
        "Yo ho ho and a drive at fifty percent.",
        "When in doubt, leave it on the ship.",
        "Hover the little (i) marks if ye want the long story.",
        "A pirate never touches Windows files. Too many curses on 'em.",
    };

    /// <summary>Parrot-byte's squawks. He says one now and then, after the Captain.</summary>
    public static readonly string[] Parrot =
    {
        "Squawk! 8 gigs! 8 gigs!",
        "Squawk! Pieces of eight! Pieces of eight bytes!",
        "Squawk! Clean the Downloads!",
        "Squawk! Polly wants a cracker. Polly wants space!",
        "Squawk! Big file! Big file!",
        "Squawk! Recycle Bin! Recycle Bin!",
        "Squawk! Who's a good captain?",
        "Squawk! Arr! Arr! Arr!",
    };

    public static string DrivesPage(bool anyDrive) => anyDrive
        ? "Pick a drive and I'll hunt for the big stuff, matey."
        : "Arr, I see no drives. That be strange, matey.";

    public const string FilesEmpty = "No map yet! Scan a drive first, on the Drive Space tab.";
    public const string FilesPage = "Big cargo first! Hover a tag and I'll tell ye why I think so.";
    public const string FoldersEmpty = "No map yet! Scan a drive first, and I'll show where the space goes.";
    public const string FoldersPage = "Follow the biggest folder, matey. That be where the treasure hides.";

    public const string CleanPage = "Arr, the bilge be full o' junk again. No sailor needs it.";
    public const string CleanLooking = "Searchin' the bilge for junk...";

    public static string CleanFound(long bytes) => bytes > 0
        ? $"Found {Sizes.Spoken(bytes)} of junk. Tick what ye want gone."
        : "Shipshape! No junk to clean right now.";

    public static string DownloadsPage(int files) => files > 0
        ? "Forgotten cargo, most of it. Who needs a setup file from last year?"
        : "Yer Downloads be empty. A clean deck!";

    public const string DupesPage = "Same treasure, buried twice? That be wasted space in the hold.";
    public const string DupesSearching = "Comparin' every byte. This may take a while, matey...";
    public const string KeepOneCopy = "Avast! One copy stays. I won't let ye sink every one.";

    public static string DupesFound(int groups, long extra) => groups > 0
        ? $"Found {groups} file{(groups == 1 ? "" : "s")} with copies. The extras use {Sizes.Spoken(extra)}."
        : "No copies found. Yer hold be tidy!";

    public const string GamesLooking = "Countin' the games in yer hold...";
    public static string GamesPage(int games, int notPlayed) => games == 0
        ? "No Steam, Epic or GOG games aboard. A rare ship, that!"
        : notPlayed > 0
            ? "Some o' these games ain't seen the sea in months. Big cargo, matey!"
            : "Games be the heaviest cargo aboard. Ye still play these, aye?";
    public const string GameUninstall = "Yer launcher does the work. Read its question well before ye click!";

    public static string ScanStart(string drive) => $"Hoist the sails! Searching {drive} for treasure...";

    public static string ScanDone(long bytes, int safeFiles, long safeBytes) => safeFiles > 0
        ? $"Done! I found {Sizes.Spoken(safeBytes)} that look safe to remove. Check the Biggest Files tab."
        : $"Done! I searched {Sizes.Spoken(bytes)}. Nothing looks safe for sure, so check the big ones yerself.";

    public const string ScanStopped = "Scan stopped. I'll show what I found so far.";

    public static string Moved(int files, long bytes) =>
        $"Arr! {files} file{(files == 1 ? "" : "s")} sent to the Recycle Bin. {Sizes.Spoken(bytes)} freed. Ye can still get them back.";

    public static string PutBack(int files) =>
        $"Arr, {files} file{(files == 1 ? "" : "s")} back aboard. No harm done.";

    public const string NothingMoved = "Nothing moved. Yer files be where they were.";
    public const string NothingTicked = "Tick a file first, matey. I move only what ye pick.";

    public static string Holiday(Holiday holiday) => holiday switch
    {
        Core.Holiday.Halloween => "Arr! Even ghosts need disk space!",
        Core.Holiday.Christmas => "Ho ho ho and a bottle o' gigs!",
        Core.Holiday.NewYear => "A new year o' plunder, matey!",
        Core.Holiday.Valentine => "Me heart be full. Unlike yer drive!",
        Core.Holiday.StPatrick => "Arr! The gold be mine, leprechaun!",
        Core.Holiday.Easter => "A chest o' eggs! Finest treasure!",
        Core.Holiday.July4 => "Fire the cannons, matey!",
        Core.Holiday.Thanksgiving => "Pass the gravy, matey. Not the parrot.",
        _ => Catchphrase,
    };

    /// <summary>Extra holiday sayings, used now and then while the costume shows.</summary>
    public static IReadOnlyList<string> HolidayExtras(Holiday holiday) => holiday switch
    {
        Core.Holiday.Halloween => new[]
        {
            "Boo! Did I scare a few gigs off yer drive?",
            "The scariest thing on a ship? A drive at 99 percent.",
            "I be a ghost pirate now. I still don't delete for good.",
        },
        Core.Holiday.Christmas => new[]
        {
            "I wrapped me chest. Don't peek!",
            "The best gift for a PC? Free space, matey.",
            "Santa's sleigh has no room. Like yer Downloads.",
        },
        Core.Holiday.NewYear => new[]
        {
            "New year, clean drive. That be me resolution.",
            "Ten, nine, eight gigs... Happy New Year!",
            "Out with the old installers, in with the new year!",
        },
        Core.Holiday.Valentine => new[]
        {
            "Roses be red, the Recycle Bin be blue.",
            "I love ye more than free space. Almost.",
            "Me parrot brought a rose. He ate half of it.",
        },
        Core.Holiday.StPatrick => new[]
        {
            "A pot o' gold, and not a single old installer in it.",
            "Luck o' the pirates to ye, matey!",
            "Green be the color o' free space.",
        },
        Core.Holiday.Easter => new[]
        {
            "I hid some eggs in yer Downloads. Arr, just kidding.",
            "An egg hunt? I prefer a file hunt.",
            "Me parrot wears an eggshell. Fashion, matey.",
        },
        Core.Holiday.July4 => new[]
        {
            "Free space and freedom, matey!",
            "Fireworks in the sky, free gigs on the drive!",
            "Boom! That be the sound of a clean drive.",
        },
        Core.Holiday.Thanksgiving => new[]
        {
            "I be thankful for every free gig.",
            "Stuff the turkey, not yer drive.",
            "Me parrot be nervous today. I can't think why.",
        },
        _ => Array.Empty<string>(),
    };

    /// <summary>Parrot-byte's holiday squawk (Thanksgiving: he wears a NOT A TURKEY sign).</summary>
    public static string? HolidayParrot(Holiday holiday) => holiday switch
    {
        Core.Holiday.Thanksgiving => "Squawk! Not a turkey! NOT A TURKEY!",
        Core.Holiday.Halloween => "Squawk! Boo! Boo!",
        Core.Holiday.Christmas => "Squawk! Jingle bytes! Jingle bytes!",
        Core.Holiday.Valentine => "Squawk! Love ya! Love ya!",
        _ => null,
    };
}
