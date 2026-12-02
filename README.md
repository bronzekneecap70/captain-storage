<p align="center"><img src="assets/icon.png" width="128" height="128" alt="Captain Storage icon"></p>

# Captain Storage

**Find the big stuff. You decide.**

Captain Storage is a small, free Windows program that shows what uses the space on your drives. It finds the
biggest files and folders, says which ones look safe to remove, and moves only the files you tick to the
Recycle Bin, where you can restore them. It is one portable `.exe`: no installer and no admin rights.

Your guide is **Captain Gigabeard**, a pixel-art pirate, with his parrot **Parrot-byte** on his shoulder.

<p align="center"><img src="docs/drive-space.png" width="720" alt="Captain Storage, Drive Space page, dark theme"></p>

## Download and start

1. Open the latest [Release](../../releases/latest) and download **CaptainStorage.exe**.
2. Double-click it. There is nothing to install, and it does not ask for admin rights.
3. The first time, Windows may show **"Windows protected your PC"**, because the program is new and not signed.
   Click **More info**, then **Run anyway**.

To remove it, delete `CaptainStorage.exe` and the folder `%LOCALAPPDATA%\CaptainStorage` (settings and logs).

## What it does

| Tab | What you see |
|---|---|
| **Drive Space** | Every internal drive with a used/free bar. Click **Scan This Drive** to read the size of every file on it. |
| **Quick Clean** | Junk that is safe to remove, with no drive scan: temporary files older than 2 days, crash reports, and installer packages (.msi, .msix, .appx) in Downloads. Tick a group and click **Move to Recycle Bin**. |
| **Old Downloads** | The files in your Downloads folder and its subfolders, oldest first, with how long ago each came in. Filter by age (1 month, 6 months, 1 year); **Tick All Shown** ticks the whole list. |
| **Biggest Files** | The 500 biggest files on the scanned drive, each with a tag: **SAFE TO DELETE**, **CHECK FIRST** or **KEEP**. Tick files and click **Move to Recycle Bin**. |
| **Duplicate Files** | Files of 1 MB or more that are saved more than one time in your user folder (same content, byte for byte). **Tick All Extra Copies** keeps the oldest copy. One copy always stays. |
| **Biggest Folders** | Every folder with its size, biggest first. Click a folder to look inside. |

### The tags

- **SAFE TO DELETE**: a leftover that nobody needs again: temporary files, crash reports (memory dumps), and
  installers (`.msi`, `.msix`) in your Downloads folder.
- **CHECK FIRST**: your own files (videos, archives, disk images, backups, everything else). Only you know if
  you still need them.
- **KEEP**: Windows, an installed program or a game needs it. These cannot be ticked. Examples: the Windows
  folder, Program Files, ProgramData, program data in AppData, game libraries (Steam, Epic, Xbox and others),
  the page file and the sleep file.

Hover a tag to see the reason for that file.

<p align="center"><img src="docs/quick-clean.png" width="720" alt="Captain Storage, Quick Clean page, light theme"></p>

## Safety

- **Read only until you choose.** A scan reads file sizes. It opens no file and changes nothing.
- **Recycle Bin only.** Captain Storage never deletes a file for good. Before a move it checks the Recycle Bin
  of the drive: if the drive has no bin, or the file is bigger than the bin, the file is not touched.
- **You confirm every move.** A window lists every ticked file and the total size first. After the move, a
  window says what was moved and what was not (and why).
- **Undo.** **Undo Last Move** puts the files from your last move back in their old folders, from the Recycle Bin.
- **No admin rights.** Folders that Windows locks for normal users are skipped and marked **LOCKED**.
- **Offline by default.** When you switch it Online, the program uses the internet for two things only: to send a
  bug report or a feature request that you wrote, read and sent, and to check for a newer version. It sends no
  file names, no user name and no PC name.

## Settings (the gear next to Online/Offline)

- **Theme:** Same as Windows (start), Dark ("Midnight voyage") or Light ("Calm seas").
- **Holiday Costumes:** near 8 holidays the Captain and Parrot-byte dress up. Uses only the PC clock.
- **Report a Bug / Request a Feature:** you see the whole text before you click Send.
- **Check for Updates:** asks for the newest version. If there is one and you click **Update**, the program downloads
  it, checks its SHA-256, replaces itself and starts the new version; the old window closes by itself.
- **Open Logs Folder:** one log file per day, kept 7 days, on this PC only, without file names or user names.

## Build

Windows, .NET 8 SDK and Python 3:

```
python assets/fetch_fonts.py
dotnet run --project tests/CaptainStorage.Core.Tests
dotnet publish src/CaptainStorage.App -c Release -o out
```

`out/CaptainStorage.exe` is the whole program. The mascot pictures, the icon and the sprite code come from
`assets/make_art.py` (Python + Pillow).

Layout check: `CaptainStorage.exe --screenshots <folder>` scans C: (read only, at most 2 minutes), saves a
screenshot of every page at three window sizes in dark and light, and closes. `tools/test-layout.bat` does this
next to the `.exe`.

Releases: when the `<Version>` in `src/CaptainStorage.App/CaptainStorage.App.csproj` changes on `main`, the
Release workflow builds the program and publishes `CaptainStorage.exe`, a `.zip` and the `.sha256` checksum.
Test versions with a `-` (for example `0.1.0-beta`) get no Release.

## Credits

- Fonts (SIL Open Font License 1.1): Pirata One, Alegreya Sans, Pixelify Sans. The license texts are inside
  the program.
- Part of the Pixel Posse family of small PC helpers.
