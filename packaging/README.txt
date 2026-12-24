BOBBYGAMES 0.1.0 PREVIEW • based on Playnite 10.67
================================================

Fastest way to test on your existing Playnite:
1. Back up your library using Playnite's built-in backup (close/finish it first).
2. Extract this ZIP; double-click BobbyGames-SmartScanner-0.1.0.pext.
3. Install both .pthm theme packages if wanted; restart Playnite.
4. In Desktop mode select Settings > Appearance > BobbyGames Desktop.
   In Fullscreen mode select Settings > Visuals > BobbyGames Fullscreen.
5. Main menu > Extensions > BobbyGames > Smart scan a game folder.
   Choose a folder containing one subfolder per installed game.
   Review the recommendations and click Add checked games.
6. For future automatic scans select Add an automatic scan folder.
   Recommended entries are imported after a Playnite library update, while
   uncertain/unchecked candidates are not automatically imported.
   Use Refresh watched folders now whenever desired. No continuous watcher yet.

Separate portable preview:
Right-click Install-BobbyGames.ps1 and Run with PowerShell (or open PowerShell
in this folder and run .\Install-BobbyGames.ps1).
It fetches the pinned official Playnite 10.67 portable package, verifies its
SHA256, extracts it into a NEW folder under LocalAppData\BobbyGames, and
adds BobbyGames scanner and themes. Nothing is copied from your existing
Playnite library. Use Playnite backup/restore to import your history into
the preview, only after backing up and ensuring paths are distinct.
Close regular Playnite before opening this portable preview (same upstream
single-instance lock). If you restore settings pointing to an external
database, change the database path to a copy before launching either instance.

Sunshine: create ONE entry named BobbyGames using the portable
Playnite.FullscreenApp.exe as the command; set working directory to its folder.
Or use your existing Playnite.FullscreenApp.exe with the extension installed.
Moonlight sends controller input to the host; Playnite handles game
launching, process tracking and returning to fullscreen on game exit.
For native gaming on your LG C1, start the fullscreen launcher directly.

Notes:
- Standalone, clearly named game folders work best. Scan each actual library
  directory, not an entire disk. A parent with multiple nesting layers may
  need separate roots. This is a conservative heuristic, not a game catalog.
- Raw scan and manual executable selection remain available in Playnite.
- Existing records, favorites, artwork and playtime are not reset. New
  unmanaged games start at zero unless historical data can be recovered.
- Automatic reconciliation only touches games created by BobbyGames, and
  only on accessible roots with complete scans. A removed game directory
  is marked uninstalled, never deleted. Reinstalling at the same location
  preserves identity. Moved games and renamed folders need manual attention.
- Plugin compiled against official Playnite 10.67 SDK; full native fork,
  WPF visuals and controller/Sunshine behavior have NOT been run on Windows.
- This preview uses the original Playnite engine; not a fully recompiled
  standalone BobbyGames exe yet. Only the separately compiled extension
  and theme overrides are bundled; upstream portable files download from
  official GitHub. No proprietary controller fonts are redistributed here.

Source: https://github.com/robteee/BobbyGames
Upstream: https://github.com/JosefNemec/Playnite (MIT; copyright Josef Nemec)
