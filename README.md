# RoboLAN

A small Windows app for copying folders and files between your PC and other PCs on your network with robocopy, by drag and drop, in either direction.

![RoboLAN demo: dragging six folders from a network PC and copying them](docs/demo.gif)

The left pane shows the PCs on your network, then their shared folders and subfolders. The right pane shows your own drives and folders. Both panes look like Explorer's Details view (name and date modified), and both have a path bar you can click and type or paste into, including `\\PCNAME` for PCs that Explorer doesn't list.

Drag one or more folders from one pane onto a folder in the other, and RoboLAN runs robocopy for each one, for example:

```
robocopy "\\PC\share\Some folder" "D:\Copies\Some folder" /E /MT:32 /R:3 /W:5 /XJ
```

Copying to a network PC works the same way: drag from the right pane onto a shared folder (or a folder inside one) in the left pane. You can also drag files and folders from Windows Explorer onto either pane: local ones onto a network folder, network ones onto a local folder. Both panes have a New Folder button. If you don't have write access to the share, the copy fails with "no write access".

You can also drag one or more files, on their own or together with folders. Files go straight into the folder you drop them on, with one robocopy run per source folder:

```
robocopy "\\PC\share\Some folder" "D:\Copies" a.jpg b.jpg /MT:32 /R:3 /W:5 /XJ
```

If the "Only copy" or "Exclude" filter leaves out any of the dragged files, RoboLAN asks whether to copy them anyway, copy only the files that match, or cancel. Subfolders (`/E`) don't apply to dragged files, and `/MIR` and `/PURGE` are left out so nothing else in the destination folder gets deleted.

## Download

Get `RoboLAN.exe` from the [latest release](https://github.com/redwo1f/RoboLAN/releases/latest). It's a single file with no installer, so put it in any folder and run it.

It needs the free [.NET Desktop Runtime](https://dotnet.microsoft.com/download/dotnet) (version 7 or later, and the newest one you have is used). If it's missing, Windows offers to download it the first time you run RoboLAN. The exe isn't code-signed, so Windows SmartScreen may warn you the first time; choose "More info", then "Run anyway".

## How it works

![RoboLAN main window](docs/main-window.png)

- **Scan, then copy.** Each dropped folder, or group of dropped files, is first scanned with robocopy's list-only mode (`/L`) to count its files and bytes, then copied for real. That count drives the progress bars.
- **One queue per PC.** Copies to or from the same network PC run one after another, since they share its link. Copies with different PCs run at the same time. The Machine column shows `to PC` for copies going to a network PC.
- **Progress.** The bottom list shows each copy's source PC, destination, status (Waiting, Scanning, Queued, Copying, Done, Failed), files, size, live speed and progress. The line below it shows overall progress, the combined current speed and an estimate of time left.
- **Live speed** comes from the bytes the robocopy process has read (written, for copies to a network PC) over the last 10 seconds, so it stays accurate on slow links where robocopy reports finished files only in batches.
- **Filters.** "Only copy" (e.g. `*.jpg, *.png`) and "Exclude" (e.g. `*.mp4, *.txt`) boxes above the list apply to the next drop. For dragged files you're asked first (see above).
- **Files already in the destination.** Identical files (same size and time) are always skipped. If some existing files are different, RoboLAN asks once per drop, after scanning: skip them, replace the different ones, replace all, or cancel. Settings can make that choice for every copy instead.
- **Cancel and resume.** Cancel stops the copy and keeps partly copied files. Dropping the same folder or files again resumes, since robocopy skips files that are already there. Choose "Replace the different" when resuming. "Skip" leaves the partly copied files as they are.
- **Log.** Start, end, speed every 5 minutes and any robocopy errors go to `RoboLAN-log.txt` beside the exe.

## Settings

The Settings button sets robocopy's thread count (`/MT`), retries (`/R`), wait time (`/W`), subfolders (`/E`), skipping junctions (`/XJ`), what to do with files already in the destination, extra switches, the default local folder (`C:\` until you change it), extra PC names to always list, an optional regex for shortening destination folder names, and dark or light theme. It shows a preview of the full command.

![RoboLAN settings](docs/settings.png)

Settings and the window layout (size, splitters, column widths, sort order) are saved to `%APPDATA%\RoboLAN\settings.json`.

## Requirements and building

- Windows 10 or 11 with robocopy (built in).
- .NET 7 or later Desktop Runtime to run it, and the .NET 7 SDK or later to build it.

Build a single-file exe:

```
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o dist
```

## Notes

- Robocopy flags in "Extra switches" are passed straight through. `/MIR`, `/PURGE`, `/MOV` and `/MOVE` delete files, so RoboLAN asks for confirmation when you save them and again before each copy that uses them.
- Exit codes 0 to 7 count as success and 8 or higher as failure, as robocopy defines them.

## License

MIT. See [LICENSE](LICENSE).
