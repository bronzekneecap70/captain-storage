@echo off
rem Layout check on this PC: Captain Storage scans C: (read only, at most 2 minutes), saves a screenshot of every
rem page at three window sizes into the "shots" folder next to this file, and closes. It moves no files and
rem needs no admin rights. Put this file next to CaptainStorage.exe.
cd /d "%~dp0"
if not exist CaptainStorage.exe (
  echo CaptainStorage.exe is not in this folder.
  exit /b 1
)
if not exist shots mkdir shots
start "" /wait CaptainStorage.exe --screenshots "%~dp0shots"
echo Done. The screenshots are in "%~dp0shots".
