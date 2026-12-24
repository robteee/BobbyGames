ROB HOLDINGS / BOBBYGAMES v0.3.2-rc.1
================================

START HERE: INSTALL OR UPGRADE (Windows 10/11)
1. Use the installer candidate from a successful Windows validation run.
   The release candidate is not a published stable release.
2. Open the file directly from the browser's Downloads list (Ctrl+J).
3. Choose the program installation mode. Upgrade uses the existing program
   folder; New installation uses a new or empty program folder. The latter
   requirement is for PROGRAM files, not your existing library. Exit all
   Playnite/BobbyGames processes before installing or upgrading.
4. Separately choose your library. Upgrade allows Keep current BobbyGames
   library, Copy existing library, or Start fresh. New install allows Copy
   or Start fresh. Copy accepts a populated Playnite profile folder or its
   library folder (database.json). The database and library assets are copied
   to new, isolated data; the source and previous BobbyGames data are retained.
   Application settings, extensions and store credentials are not copied.
   Start fresh creates an empty library; do not select it to migrate history.
5. On Discovery sources, enter one folder per line or Add folders. Open a
   parent folder and Ctrl/Shift-select multiple sibling folders at once:
     Installed game folders: C:\Games, D:\Games, etc.
     Game download/archive folders: NOT installed games; review only.
     Desktop game shortcut folders: Completed, In Progress, Upcoming, etc.
   Do not select whole drives or folders overlapping the program/data folder.
   All sources are optional and can be configured later.
6. Review the exact PROGRAM folder, DATA folder, every source path, explicit
   library choice and shortcut options. Click Install BobbyGames and confirm.
7. When setup finishes click Open BobbyGames. Complete or skip optional
   store integrations in the engine's desktop first-run wizard, then review
   your configured sources when prompted.
8. Next time search Windows Start for BobbyGames or BobbyGames Fullscreen
   (if Start menu shortcuts were selected). Or use the desktop shortcut.
   Close ordinary Playnite before starting BobbyGames.

No PowerShell, ZIP extraction, manual .pthm/.pext installation, theme
selection, or File Explorer navigation is necessary. The unsigned preview
may display a Windows unknown-publisher warning. Setup downloads the official
Playnite 10.67 engine and verifies its SHA-256; in-place upgrades reuse it.
Windows' built-in tar.exe or an already installed 7-Zip extracts it silently.
Install is per-user and needs a writable directory; no admin prompt.

GAME SCANNING
Main menu > Extensions > BobbyGames:
- Configure discovery sources: add/edit installed, download and shortcut roots.
- Review detected games and downloads: scan all configured sources and review.
- Smart scan a game folder: one-off scan; choose Add an automatic scan folder
  to keep it watched on library updates.
- Refresh watched folders now: review all configured roots now.
- The Add Game scanner in the pinned engine is redirected to BobbyGames'
  smart scan / source configuration by the extension; ordinary manual Browse
  remains available. If the Windows UI redirect fails, use Extensions >
  BobbyGames directly. Never use Playnite's generic installed-program list.
- Game-folder evidence (engine files, game assets, Unreal shipping layout)
  and name/size checks are required for automatic recommendations. Ordinary
  apps, helper executables and weak matches are excluded or review-only.
- Alternate render executables are grouped under one entry. Nested
  collections can be traversed separately. No heuristics are perfect:
  standalone games lacking evidence can be omitted or require review.
- New high-confidence installed games are imported on library updates.
  Downloads, repacks, torrent references and unknown shortcuts are always
  review-only. They do NOT get executable play actions unless a separately
  reviewed installed game is linked. No installer or torrent is run.
- Shortcut collections can add their folder's category to a matching game
  through an exact executable target; non-game targets are never auto-added.
- An unambiguous possible moved/reinstalled game is offered for explicit
  review; confirming relinks the existing record without resetting playtime.
  Same-location reinstalls preserve identity. Inaccessible/incomplete
  roots never mark everything uninstalled. No fuzzy title merges.

UNINSTALL / REINSTALL
Windows Settings > Apps > Installed apps > BobbyGames > Uninstall.
Choose YES to keep data (recommended), NO to remove data (second confirmation),
or Cancel. External game folders and databases outside BobbyGames are not
deleted. Fresh v0.3.2-rc.1 installs have a unique separate user data directory,
shown during setup. To restore kept library data, select Copy an existing
library and browse to its library folder. New settings are generated.
Upgraded v0.2 installs
have a mixed portable layout: keeping data renames the entire installation
to a clearly labeled Retained recovery folder instead of guessing which
files to delete. You can later import its library folder into a new install.
The uninstaller removes BobbyGames' registry entry and its own shortcuts.

MOONLIGHT / SUNSHINE
After desktop first-run setup, add ONE app named BobbyGames in Sunshine.
Use a detached command for the launcher (which is short-lived). Example
for default installation:
  "%LOCALAPPDATA%\Rob Holdings\BobbyGames\BobbyGames.exe" --fullscreen
For a custom install, replace the path with the actual program folder shown
in the installer. If Sunshine does not expand local env vars, use the actual
user path. Do not point Sunshine at the underlying EXE because the launcher
passes the separate user data location. Select BobbyGames in Moonlight.
Setup does not silently edit Sunshine settings.

CURRENT LIMITS
- v0.3 uses the pinned official Playnite engine beneath the BobbyGames
  launcher and compiled add-on; some engine dialogs/processes still use
  Playnite branding. It is not a full native WPF rebuild.
- Store integrations, emulators and ROM scanning use existing Playnite
  features. Dedicated BobbyGames setup for all store/emulator profiles and
  automatic artwork/metadata enrichment for newly scanned standalone games
  are not implemented yet. Use the existing library/metadata UI for now.
- Scanner fixtures and compilation are tested; actual Windows setup,
  upgrade/uninstall, migration, database updates, UI redirects and Moonlight
  require a Windows smoke test. The installer is unsigned.
- No continuous watcher yet; configured roots are refreshed when the engine
  updates its library, or on request. Downloads are never auto-imported.

Source: https://github.com/robteee/BobbyGames
Upstream: https://github.com/JosefNemec/Playnite (MIT; copyright Josef Nemec)
