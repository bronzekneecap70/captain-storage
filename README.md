<div align="center">

<img src="assets/icon.png" width="140" alt="Captain Storage icon: Captain Gigabeard, a pixel-art pirate captain">

# Captain Storage

**Find the big stuff on your PC. You decide what goes.**
*Arr! Ye be sailin' a full drive!*

![Windows 10/11](https://img.shields.io/badge/Windows-10%20%7C%2011-0078D6)
![No install](https://img.shields.io/badge/install-none%20needed-2ea44f)
![Recycle Bin only](https://img.shields.io/badge/deletes-Recycle%20Bin%20only-B23A3A)
![Sends nothing](https://img.shields.io/badge/your%20files-stay%20on%20your%20PC-1F3A5F)
![Free](https://img.shields.io/badge/price-free-E8DCC4)

</div>

<p align="center"><a href="https://github.com/bronzekneecap70/PixelPosse"><b>🔥 Part of the Pixel Posse</b></a>: eight free Windows helpers with pixel-art mascots. Get them all in one download.</p>

> [!WARNING]
> **This is a very early version.** Not all features are fully tested yet. Use Captain Storage at your own risk and be careful: look at every file before you move it. The **Undo** button is there to help, but do not count on it.

---

## 🏴‍☠️ What is this?

Is your drive full again? What uses all that space? Is it safe to remove? Captain Storage answers those questions in plain words.

It shows how full each drive is, finds the biggest files and folders, and gives each file a tag:

| Tag | What it means |
|---|---|
| 🟢 **SAFE TO DELETE** | A leftover that nobody needs again: old temporary files, crash reports, installers you already used. |
| 🟡 **CHECK FIRST** | Your own files: videos, archives, disk images, backups. Only you know if you still need them. |
| 🔴 **KEEP** | Windows, a program or a game needs it. These cannot be ticked. |

Hover a tag in the program to see the reason for that file.

Your guide is **Captain Gigabeard**, a pixel-art pirate, with his parrot **Parrot-byte** on his shoulder. The Captain tells you what he finds, and Parrot-byte has a word now and then.

<p align="center"><img src="assets/full-body.png" height="220" alt="Captain Gigabeard with Parrot-byte on his shoulder"></p>

> **Captain Storage never deletes a file for good.** Files you tick go to the **Recycle Bin**, after you confirm, and **Undo Last Move** puts them back. It never touches Windows, programs, games or system files.

<p align="center"><img src="docs/drive-space.png" width="720" alt="Captain Storage, Drive Space page, dark theme"></p>

---

## 🗺️ What you get

**Drive Space.** Every internal drive with a used/free bar. Click **Scan This Drive** to see where the space goes. A scan only reads file sizes. You can stop it at any time.

**Quick Clean.** Junk that is safe to remove, with no scan: temporary files older than 2 days, crash reports, and installer packages (`.msi`, `.msix`, `.appx`) in Downloads. Tick a group and click **Move to Recycle Bin**. Hundreds of small files move in seconds.

**Old Downloads.** The files in your Downloads folder and its subfolders, oldest first, with how long ago each one came in ("Downloaded 8 months ago"). Filter by age (1 month, 6 months, 1 year) and use **Tick All Shown** for the whole list.

**Game Space.** Your installed Steam, Epic Games and GOG games, biggest first, with when you last played each one (Steam saves this; Epic and GOG do not). **Not Played in 6 Months** shows the games you may not miss. To remove one, click **Uninstall in Steam** (or **Open Epic Games** / **Open Installed Apps**): the store itself uninstalls the game after you confirm. Captain Storage deletes no game file.

**Biggest Files.** The 500 biggest files on the scanned drive, each with its tag. Click the 📂 folder button to see a file in File Explorer.

**Duplicate Files.** Files of 1 MB or more that are saved more than one time in your user folder, with exactly the same content. **Tick All Extra Copies** keeps the oldest copy of each. One copy always stays.

**Biggest Folders.** Every folder with its size, biggest first. Click a folder to look inside, **Up One Folder** to go back.

<p align="center"><img src="docs/quick-clean.png" width="720" alt="Captain Storage, Quick Clean page, light theme"></p>

---

## 🛡️ Safety

- **Read only until you choose.** A scan reads file names and sizes. It opens no file and changes nothing.
- **You confirm every move.** A window lists every ticked file and the total size first. After the move, a window says what moved and what did not (and why).
- **Recycle Bin only.** Before a move, Captain Storage checks the Recycle Bin of the drive. If the drive has no bin (USB sticks, network drives), if the bin is set to delete at once, or if the file is bigger than the bin, the file is not touched.
- **Undo.** **Undo Last Move** (bottom right) puts the files from your last move back in their old folders.
- **Games are uninstalled by their store.** Captain Storage only opens the store's own uninstall, after you confirm. Because an uninstalled game does not go to the Recycle Bin, a last window says that this cannot be undone.
- **Open files stay.** A file that another program has open is not moved. The result window tells you which ones.
- **No admin rights.** Captain Storage never asks for them. Folders that Windows locks for normal users are skipped and marked **LOCKED**.

---

## 🌗 Light, dark and vertical monitors

- Click the **gear** (top left, next to Online), then **Theme**, to choose **Same as Windows**, **Dark** ("Midnight voyage") or **Light** ("Calm seas"). Captain Storage only reads the Windows setting. It never changes it.
- On a vertical monitor (or any window that is taller than it is wide), the tabs move to the top and the pages use the full width.

## 🎃 Holiday costumes

Near Halloween, Christmas, New Year, Valentine's Day, St. Patrick's Day, Easter, 4th of July and Thanksgiving, the Captain and Parrot-byte wear costumes and have holiday lines. It starts 7 days before the holiday and stops 1 day after it. Captain Storage uses only your PC clock. Turn it off in the **gear** menu.

<p align="center"><img src="assets/holiday-preview.png" width="360" alt="The Captain and Parrot-byte in their holiday costumes"></p>

---

## 🔒 Privacy

Short version: **your files stay your business.**

- ❌ No account, no ads, no tracking.
- ❌ It never sends file names, a file list, folder names, your user name or your PC name.
- ✅ **You control the network with one button.** The button at the top left shows **Online** or **Offline**. Every new download starts **Offline**. When it is Offline, Captain Storage makes no connections at all.
- ✅ Online, Captain Storage connects only for these:

| Feature | What is sent |
|---|---|
| Check for updates | Nothing. It asks GitHub for the newest version number. With **Update**, it downloads the new `CaptainStorage.exe` from this page and checks its SHA-256 before use. |
| Report a Bug | Only what you type, plus (if you tick the box) the end of today's log. You see the full text before you click **Send**. |
| Request a Feature | Only what you type, plus the program version. |

The request relay does not store IP addresses or anything else about you.

**Logs:** Captain Storage writes one small log file per day and deletes it after 7 days. The log has no file names, no user name and no PC name, and it stays on your PC. Click the **gear**, then **Open Logs Folder**, to read it.

---

## 🚀 Get started

1. Open the [**Releases**](../../releases/latest) page and download **`CaptainStorage.exe`**.
2. Double-click it. You do not need to install anything.

**Updates:** Captain Storage can update itself. Click the **gear**, then **Check for Updates**. The old version closes by itself after the update.

**Requirements:** Windows 10 or 11 (64-bit).

**To remove it:** delete `CaptainStorage.exe` and the folder `%LOCALAPPDATA%\CaptainStorage` (settings and logs).

### First start: Chrome and Windows warnings

Captain Storage is a small free program. It does not have a paid certificate, so Chrome and Windows do not know it yet. They show a warning the first time. The warning does not mean that the file is dangerous.

**Chrome says "CaptainStorage.exe isn't commonly downloaded"**

1. Open the downloads list (**Ctrl+J**) or click the download icon at the top right.
2. Click **⋮** (three dots) next to `CaptainStorage.exe`.
3. Click **Keep**. If Chrome asks again, click **Keep anyway**.

**Windows says "Windows protected your PC"**

1. Click **More info**.
2. Click **Run anyway**.

Windows asks only the first time for each version.

> Only do this for a copy that you got from the Releases page. Never run a copy from another website.

---

## 🛠️ Build it yourself

You need Windows, the .NET 10 SDK and Python 3 with Pillow.

```
python assets/fetch_fonts.py
dotnet run --project tests/CaptainStorage.Core.Tests
dotnet publish src/CaptainStorage.App -c Release -o out
```

`out/CaptainStorage.exe` is the whole program. `assets/make_art.py` draws the pixel art and makes the icon.

Layout check: `CaptainStorage.exe --screenshots <folder>` scans C: (read only, at most 2 minutes), saves a screenshot of every page at three window sizes in dark and light, and closes.

Releases: when the `<Version>` in `src/CaptainStorage.App/CaptainStorage.App.csproj` changes on `main`, the Release workflow builds the program and publishes `CaptainStorage.exe`, a `.zip` and the `.sha256` checksum.

---

## ⚠️ Good to know

Tags are guides, not promises: look at a CHECK FIRST file before you move it. A file in the Recycle Bin still uses space until you empty the bin; Captain Storage never empties it for you. All product names are trademarks of their owners.

**Credits:**
- Fonts: [Pirata One](https://fonts.google.com/specimen/Pirata+One), [Alegreya Sans](https://fonts.google.com/specimen/Alegreya+Sans) and [Pixelify Sans](https://fonts.google.com/specimen/Pixelify+Sans), SIL Open Font License 1.1 (the license texts are built into the program).
- Part of the **Pixel Posse** family of small PC helpers.

---

## 💬 A note from the creator

This program is part of the Pixel Posse, a side project I built to make game settings and everyday PC problems easier to figure out.

A heads-up: I don't have the time to learn all of this on my own, so AI helped write the code. If that's not for you, this is your warning.

This is my first time making something like this, so please be careful. Read what the program tells you before you click, and don't push any changes you're unsure about.

If something could be easier, please send a **Request a Feature**. Your idea might help you and a lot of other people too. If something goes wrong, please send a **Report a Bug** so I can track it down and fix it. You'll find both in the gear menu.

Thanks for giving the posse a try!

<div align="center">

*Fair winds and free space, matey.* ⚓

</div>
