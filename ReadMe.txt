HS-FastDelete 1.5.0
===================
HubeSoft – MIT License – https://hubesoft.de

Delete files and folders in a flash – permanently or to the Recycle Bin

HS-FastDelete (HS-fDel for short) deletes large folders with many files several
times faster than Windows Explorer – to the Recycle Bin or permanently.
Network drives and removable media have no Recycle Bin; items there are always
deleted permanently.

Installation
------------
Requirement: Windows 10 or 11 (64-bit).

With the installer (recommended):
  Run HS-FastDelete_Setup.exe and follow the wizard. No administrator rights
  are needed. HS-FastDelete then appears in the Start menu; remove it via
  Windows Settings > Apps.

Note on Windows SmartScreen:
  Program and installer are not digitally signed. On first start Windows may
  therefore report "Windows protected your PC" or "Unknown publisher". Start
  it via "More info" > "Run anyway".

Without installation (portable):
  Unzip the ZIP file and double-click HS-FastDelete.exe.

Language
--------
English, German, Spanish and French. On first start the Windows display
language applies (other languages: English); change it in the "Language" menu.
The choice also applies to the command line and to the entry in the Explorer
context menu. For a single start: /lang:de|en|es|fr.

Usage
-----
1. Drag files and folders into the window or choose them with "Add files" or
   "Add folders".
2. Choose the delete mode: "To Recycle Bin" (default) or "Delete permanently".
   "Retries": after errors, up to that many further passes (0 to 100) until no
   more errors occur. Only entries whose deletion itself failed are retried.
3. Click "Delete". The program asks before deleting permanently. You can switch
   this off under Extras > "Ask before deleting permanently" (remembered).
   Only if "To Recycle Bin" is selected and items are on a network drive, you
   are always asked. "Cancel" stops at once; what is already deleted stays
   deleted.
4. "Show log" opens the log of the deletion.

Read-only files:
  By default, read-only files (for example in .git\objects) are NOT deleted
  permanently. They stay together with their folders; the entry counts as
  "partial" (not an error), and the log lists each of these files. To delete
  them too: Extras > "Delete read-only files (remove write protection)"
  (remembered) or /readonly on the command line. This does not apply to moving
  to the Recycle Bin - everything can be restored from there.

Presets (*.fdel) for recurring deletions:
  "File > Save preset" saves the list with delete mode, threads, retries and
  "close window". The preset used last reappears at the next normal start (not
  when called from the Explorer context menu). Wildcards such as
  D:\Temp\*.tmp are allowed; entries that do not exist at a later run are
  skipped.
  Run automatically (for example Windows Task Scheduler; "Extras > Copy
  command for Task Scheduler" puts the command on the clipboard):
    HS-fDel.exe "D:\Presets\Cleanup.fdel" /yes /silent   (without a window)
    HS-FastDelete.exe "D:\Presets\Cleanup.fdel" /auto    (with a window)
  Automatic runs do not ask; items on network drives are only deleted if the
  preset says "permanently".

Log:
  After every deletion a log is written (entries, result, start, end,
  duration, errors, read-only files) to
  %LOCALAPPDATA%\HubeSoft\HS-FastDelete\Protokolle
  The last 200 logs are kept.

In Explorer (right-click):
  During installation (or in the program via "Extras > Add to the Explorer
  context menu") "Delete with HS-FastDelete" appears in the context menu of
  files and folders. On Windows 11 the entry is under "Show more options" (or
  Shift+F10). The window opens with all selected items.

Command line (without a window, for scripts):
  HS-fDel.exe <path> [<path> ...] [/recycle | /permanent] [/yes]
              [/parallel:<n>] [/silent]
  HS-fDel.exe <preset.fdel> [/yes] [/silent]
  HS-fDel.exe /contextmenu:on | /contextmenu:off
  Further switches: /readonly (delete read-only files too), /retry:<n> (after
  errors up to n further passes, 0-100), /save:<file.fdel> (create a preset
  without deleting), /nolog, /lang:de|en|es|fr (language for this call).
  The German switches of earlier versions (/endgueltig, /ja, /ruhig,
  /papierkorb, /schreibschutz, /wiederholen, /speichern, /keinprotokoll,
  /kontextmenue:ein|aus) are still understood.
  Examples:
    HS-fDel.exe "D:\Projects\old"                  (to the Recycle Bin)
    HS-fDel.exe D:\Build\obj D:\Build\bin /permanent /yes
  Exit codes: 0 = no errors, 1 = with errors, 2 = cancelled,
              3 = invalid call, path or delete mode.
  Full help: HS-fDel.exe /?

Why so fast?
  - Every folder is opened and read only once; the files in it are deleted
    relative to that folder - Windows does not have to resolve the full path
    again for every file.
  - Several threads delete in different folders at the same time.
  - No long counting beforehand as in Explorer.
  - Recycle Bin: the item is renamed on the drive directly into the Recycle Bin
    (as Windows itself does); "Restore" works as usual.

Safety:
  - Links (junctions, symbolic links) are only removed as links; their target
    stays untouched.
  - Drives, shares, the Windows folder, the program folders and the user profile
    with its main folders are not deleted.
  - If something does not fit into the Recycle Bin, Windows asks instead of
    silently deleting it permanently.

Notes
-----
- "Appearance" menu: "System" (default) follows the Windows setting for light
  or dark app mode; alternatively "Light" or "Dark". The choice is stored in
  %APPDATA%\HubeSoft\HS-FastDelete\einstellungen.ini
- The delete mode, the number of threads and the retries are stored in the same
  file.
- Keyboard: Alt shows the access keys; Tab moves between the fields.
- Accessibility: the font follows the Windows "Text size" setting (at least
  10 pt), all text meets the minimum contrast of WCAG 2.1 AA, status messages
  are announced to screen readers. A Windows contrast theme is applied
  automatically.

Licence
-------
HS-FastDelete: MIT License, Copyright (c) 2026 HubeSoft (see LICENSE.txt).

Program page: https://hubesoft.de/projekte/hs-fastdelete/
Description:  https://github.com/Kassi65/HS-FastDelete#readme

Versions
--------
1.5.0  Presets (.fdel) now use English keys (Mode, Close, Retries). Presets with
       the German keys can still be opened; versions before 1.5 do not
       understand the new keys and would use the Recycle Bin.
1.4.0  Multilingual: English, German, Spanish and French in the window, command
       line, logs and installer; "Language" menu, /lang switch.
1.3.0  Command line with English switches (/permanent, /yes, /silent,
       /recycle, /readonly, /retry, /save, /nolog, /contextmenu:on|off); the
       German switches still work.
1.2.1  Help menu: program page on hubesoft.de and description on GitHub; fixed
       a duplicate access key in the Help menu.
1.2.0  By default, read-only files are not deleted permanently and are listed
       in the log; delete them via Extras or /readonly (also on FRITZ!Box NAS
       and other Samba servers). New "Retries" option: up to 100 further passes
       after errors.
1.1.1  Fixed a crash in "Remove selected"; directly selected files now count
       their size when deleted permanently.
1.1.0  The confirmation before permanent deletion can be switched off (Extras,
       remembered).
1.0.0  First version.
