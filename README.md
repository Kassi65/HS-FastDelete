# HS-FastDelete

**English** · [Deutsch](README.de.md) · [Español](README.es.md) · [Français](README.fr.md)

Delete files and folders in a flash – permanently or to the Recycle Bin.

HS-FastDelete (**HS-fDel** for short) deletes large folders with many files several times faster than Windows Explorer. Use it through its window, by right-clicking in Explorer or from the command line.

<p>
  <img src="docs/screenshot-en-hell.png" alt="HS-FastDelete, light appearance" width="49%">
  <img src="docs/screenshot-en-dunkel.png" alt="HS-FastDelete, dark appearance" width="49%">
</p>

## Features

- **Delete permanently** or move **to the Recycle Bin** (default). Network drives and removable media have no Recycle Bin – items there are deleted permanently after a confirmation.
- **Explorer context menu:** “Delete with HS-FastDelete” for files and folders; the window opens with all selected items (Windows 11: under “Show more options”).
- **Command line** `HS-fDel.exe` for scripts, with exit codes and Ctrl+C to cancel.
- **Presets** (`*.fdel`): save paths (including wildcards such as `*.tmp`) and options, run them again and automate them with Windows Task Scheduler. The preset used last reappears at the next start.
- **Retry after errors:** if you wish, up to 100 further passes until no more errors occur – for example when a file was briefly locked or a server did not respond for a moment.
- **Log** after every deletion: entries, results, start, end and duration, all errors.
- **Safe:** links (junctions, symbolic links) are only removed as links – their target stays untouched. Drives, the Windows, program and user folders are protected. The program asks before deleting permanently. If you do not want that, switch it off under *Extras → Ask before deleting permanently*; the choice is remembered. If “To Recycle Bin” is selected and items are on a network drive, you are always asked anyway.
- **Write protection is respected:** read-only files (for example in `.git\objects`) are **not** deleted permanently by default – they stay together with their folders, the entry counts as “partial” (not an error), and the log lists each of these files. To delete them too, switch on *Extras → Delete read-only files (remove write protection)* (remembered) or use `/readonly`.
- **Four languages:** English, German, Spanish and French – like Windows on first start (otherwise English), changeable in the *Language* menu; also for setup, command line and Explorer context menu
- Light and dark appearance (follows Windows by default), Windows contrast themes
- Accessible: minimum contrast according to WCAG 2.1 AA, font follows the Windows text size, fully usable with the keyboard, status messages for screen readers
- 64-bit program, no runtime installation required

## How fast?

Measured with `tools\Benchmark.ps1` on an NVMe SSD (Intel Core i7-10750H, 6 cores/12 threads, Windows 11), median of 3 runs, data freshly created each time:

| Scenario | Explorer permanent | `rd /s /q` | HS-fDel permanent | Explorer Recycle Bin | HS-fDel Recycle Bin |
|---|---:|---:|---:|---:|---:|
| 100,000 small files in 1,111 folders | 39.39 s | 19.48 s | **5.99 s** (6.6×) | 20.37 s | **0.22 s** (92×) |
| 29,500 files in 9,841 folders (developer project) | 37.11 s | 9.01 s | **2.89 s** (12.8×) | 13.33 s | **0.51 s** (26×) |
| 1,100 files of 2 MB | 1.03 s | 0.53 s | **0.17 s** (6.0×) | 0.35 s | **0.09 s** (4.0×) |
| Network drive (FRITZ!Box NAS): 1,560 files in 156 folders, 1 run | 19.80 s | 15.34 s | **11.02 s** (1.8×) | – | – |

On the network the server is the main limit. Every file costs a request there, and small servers such as a router NAS answer only a few hundred per second. The lead is therefore smaller than on a local drive, but still clear. Automatic mode uses 8 threads on the network; more does not help on small servers, and some refuse when there are many simultaneous requests. HS-FastDelete then waits briefly and tries again. If errors still occur, reduce the “Threads” setting.

The factor in brackets refers to Explorer with the same delete mode. Measured was Explorer’s delete engine (Windows Shell, as with Del or Shift+Del) without its progress window and without counting everything first in the dialog – in the real Explorer it tends to take longer. Microsoft Defender scans every new file while the test data is created; for your own measurements a Dev Drive or a temporary Defender exclusion for the test folder is recommended.

## Why so fast?

| Explorer | HS-FastDelete |
|---|---|
| counts all files first (progress display, Recycle Bin size) | no counting beforehand when deleting permanently |
| one thread | several threads, preferably in different folders |
| opens every file by its full path | opens every folder **once** and deletes the files relative to that folder (`NtOpenFile` with `RootDirectory`) – Windows does not have to resolve the path again for every file |
| classic deletion (a file disappears only after all handles are closed) | POSIX deletion (`FileDispositionInformationEx`): the name disappears immediately – read-only files too without an extra step, if they are to be deleted |
| Recycle Bin: counts and checks every file individually | Recycle Bin: determines the size in parallel and renames the item on the drive directly into the Recycle Bin – “Restore” works as usual |

## Usage

1. Drag files and folders into the window or choose them with “Add files …” or “Add folders …” – or right-click in Explorer: “Delete with HS-FastDelete”.
2. Choose the delete mode: **To Recycle Bin** or **Delete permanently**. Under **Retries** you set the maximum number of further passes after errors (0 to 100). Only entries whose deletion itself failed are retried. The program waits one second between passes.
3. Click **Delete**. “Show log” then opens the log.

### Presets and automation

*File › Save preset* stores the list entries together with delete mode, thread count, retries and “close window” as an `*.fdel` file. At the next normal start HS-FastDelete opens the preset used last; when called from the Explorer context menu it only shows the items selected there. Entries that do not exist (any more) at a later run are skipped – that is not an error.

Run automatically, for example in Windows Task Scheduler (*Extras › Copy command for Task Scheduler* puts the matching command on the clipboard):

```powershell
HS-fDel.exe "D:\Presets\Cleanup.fdel" /yes /silent   # without a window
HS-FastDelete.exe "D:\Presets\Cleanup.fdel" /auto    # with a window, closes afterwards
```

Automatic runs do not ask for confirmation. Items on network drives are then only deleted if the preset says “permanently”.

A preset is a simple text file (the key names are the same in all languages):

```text
# HS-FastDelete preset
#Mode = Permanent
#Parallel = 0
#Close = 0
#Retries = 3
D:\Projects\App\obj
D:\Projects\App\bin
D:\Temp\*.tmp
```

`#Mode` is the delete mode (`Recycle` = Recycle Bin, `Permanent` = permanent), `#Close` closes the window afterwards, `#Retries` is the number of retries. Presets with the German keys of earlier versions can still be opened; saving writes the English keys, which versions before 1.5 do not understand (they would use the Recycle Bin).

### Log

After every deletion (window and command line) a log is written to `%LOCALAPPDATA%\HubeSoft\HS-FastDelete\Protokolle` – with preset, delete mode, start, end, duration, every entry with its result, the summary, all errors and all read-only files (kept, or write protection removed). The last 200 logs are kept.

### Command line

```text
HS-fDel.exe <path> [<path> ...] [/recycle | /permanent] [/yes] [/parallel:<n>] [/silent]
HS-fDel.exe <preset.fdel> [/yes] [/silent] [further switches override the preset]
HS-fDel.exe /contextmenu:on | /contextmenu:off
```

| Switch | Meaning |
|---|---|
| `/recycle` | move to the Recycle Bin (default) |
| `/permanent` | delete permanently (asks y/n unless `/yes` is given) |
| `/yes` | no confirmation, for scripts |
| `/parallel:<n>` | number of threads 1–64 (default: automatic) |
| `/readonly` | delete read-only files too (remove write protection); without the switch they stay and are listed in the log |
| `/retry:<n>` | after errors up to n further passes until no more errors occur (0–100, default 0) |
| `/silent` | print only the result |
| `/save:<file.fdel>` | save paths and options as a preset without deleting |
| `/nolog` | write no log |
| `/contextmenu:on\|off` | add or remove the Explorer context menu for the signed-in user |
| `/lang:de\|en\|es\|fr` | language for this call (also for `HS-FastDelete.exe`) |

Without `/lang` the language chosen in the program applies, otherwise that of Windows. The German switches of earlier versions (`/endgueltig`, `/ja`, `/ruhig`, `/papierkorb`, `/schreibschutz`, `/wiederholen`, `/speichern`, `/keinprotokoll`, `/kontextmenue:ein|aus`) are still understood – existing scripts and scheduled tasks keep running unchanged.

Wildcards in the last part of a path are allowed (`D:\Temp\*.tmp`). Paths given directly must exist; missing paths of a preset are skipped. Exit codes: 0 = no errors, 1 = with errors, 2 = cancelled, 3 = invalid call, path or delete mode.

```powershell
HS-fDel.exe "D:\Projects\old"                       # to the Recycle Bin
HS-fDel.exe D:\Build\obj D:\Build\bin /permanent /yes
HS-fDel.exe \\nas\data\temp /permanent
HS-fDel.exe D:\Build\obj D:\Temp\*.tmp /permanent /save:D:\Presets\Cleanup.fdel
```

## Download and installation

Requirement: Windows 10 or 11 (64-bit). The required .NET Framework 4.8 is part of Windows.

| File | Description |
|---|---|
| `HS-FastDelete_Setup.exe` | Installer (recommended), in four languages. Installs for the current user without administrator rights, adds the Explorer context menu if you wish, opens `*.fdel` presets by double-click; uninstall via *Settings › Apps*. |
| `HS-FastDelete.zip` | Portable version: unzip and start `HS-FastDelete.exe`. Context menu via *Extras › Add to the Explorer context menu*. |

The files are available under [Releases](../../releases).

> **Note on SmartScreen:** program and setup are not digitally signed. Windows may therefore report “Windows protected your PC” on first start. Start it via *More info › Run anyway*.

## Build it yourself

Required: a current [.NET SDK](https://dotnet.microsoft.com/download) and, for the setup, [Inno Setup 6](https://jrsoftware.org/isinfo.php) (`winget install JRSoftware.InnoSetup --scope user`).

```powershell
.\build.ps1                                   # tests, program, ZIP and setup → dist\
powershell -File tools\Benchmark.ps1          # your own timing against Explorer
```

## Code signing policy

Free code signing provided by [SignPath.io](https://about.signpath.io), certificate by [SignPath Foundation](https://signpath.org).

- Committers and reviewers: [Kassi65](https://github.com/Kassi65)
- Approvers: [Kassi65](https://github.com/Kassi65)

Program files and setup are built from this repository by GitHub Actions ([release.yml](.github/workflows/release.yml)) and signed through SignPath; every signing request is approved manually.

Privacy policy: This program will not transfer any information to other networked systems unless specifically requested by the user or the person installing or operating it.

## Licence

HS-FastDelete is released under the [MIT License](LICENSE.txt) – © 2026 [HubeSoft](https://hubesoft.de).
Program page: [hubesoft.de/projekte/hs-fastdelete](https://hubesoft.de/projekte/hs-fastdelete/)
