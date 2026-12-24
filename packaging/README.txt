ROB HOLDINGS / BOBBYGAMES v0.2.0
=================================

INSTALL (Windows 10/11)
1. On the BobbyGames GitHub Releases page, download
   BobbyGames-v0.2.0-Setup.exe under Assets.
2. Open it directly from your browser's Downloads list (Ctrl+J).
3. Click Install BobbyGames. Wait for the progress bar to finish.
   The installer downloads and SHA-256 verifies the official 10.67 portable
   engine, installs the scanner and activates both BobbyGames themes.
4. Click Open BobbyGames (desktop mode) on the completion screen.
   On first launch, the engine may show its optional game-store integration
   wizard. Choose the stores you use, or skip them.
5. Next time, open Start, type BobbyGames and press Enter.
   For TV/controller mode search Start for BobbyGames Fullscreen.
   Both shortcuts live under Rob Holdings in the Start menu.

No PowerShell, ZIP extraction, .pthm/.pext installation, command prompts,
theme selection or File Explorer navigation is needed. Windows may display
a standard unknown-publisher warning because this preview has no signing
certificate. Verify the release/installer checksum before running.
An internet connection is needed for initial installation; Windows' built-in
archive extractor (tar.exe) or an existing 7-Zip installation is used silently.
The installer is per-user, with no administrator privileges requested.

START YOUR GAME LIBRARY
- Start BobbyGames in desktop mode the first time.
- Main menu > Extensions > BobbyGames > Smart scan a game folder.
- Choose a folder containing one subfolder per installed game, review the
  suggestions, then click Add checked games. Do not scan a whole drive.
- Choose Add an automatic scan folder to remember a library root. New
  high-confidence candidates will be imported on library updates.
- Use Refresh watched folders now when you want an immediate rescan.
- Open BobbyGames Fullscreen from Start when ready to use a controller.

PLAYTIME AND YOUR EXISTING LIBRARY
This install is separate. It does not change your original Playnite
installation or your v0.1 preview. Existing records and playtime are not
copied unless you explicitly migrate them. New games start at zero; normal
game tracking works through the underlying Playnite engine.
To carry over existing playtime, use the original Playnite's built-in Backup,
then BobbyGames' Restore only after ensuring the restored database points to
a separate copy. A restored config may also reset the selected theme.
Never share one writable database between the two installations.
Exit regular Playnite (including its tray icon) before opening BobbyGames;
the original engine uses a shared single-instance lock.

MOONLIGHT / SUNSHINE
After the desktop first-run setup, you can stream the entire BobbyGames
fullscreen interface instead of adding each game individually to Sunshine.
In Sunshine's Applications page, add one app named BobbyGames.
Use a detached command for the launcher (so Sunshine does not treat its
short-lived process as game exit). The command is:
  "%LOCALAPPDATA%\Rob Holdings\BobbyGames\BobbyGames.exe" --fullscreen
Replace %LOCALAPPDATA% with your Windows account's actual LocalAppData path
if Sunshine runs under another account or does not expand it.
Then select BobbyGames in Moonlight with your controller. Launch games from
BobbyGames; the engine tracks playtime and returns to the library on exit.
This installer does not silently edit Sunshine's settings.

NOTES
- Start menu > Rob Holdings > BobbyGames Setup Guide opens this file.
- Re-running the installer recreates shortcuts if the installation is
  already present. It never overwrites an existing library/configuration.
- The scanner does not import ambiguous helpers or delete missing game
  records. Inaccessible roots are not treated as uninstalled.
- This is a v0.2 preview. The branded BobbyGames.exe is a launcher for the
  official Playnite 10.67 engine, not the fully rebuilt native fork yet.
  Some engine dialogs or processes may still say Playnite.
- The scanner and installer compile against the official SDK and .NET
  Framework targeting references. Windows installation, WPF rendering,
  library tracking and Sunshine behavior still need a real Windows test.
- The bundled files are BobbyGames' extension, theme overrides, installer
  code and MIT license. The original engine is downloaded from its official
  project, verified by SHA-256, and never bundled in Setup.exe.
- Program update checks are set to manual to avoid an upstream update
  overwriting the preview; add-on update behavior is unchanged.

Source: https://github.com/robteee/BobbyGames
Upstream: https://github.com/JosefNemec/Playnite (MIT; copyright Josef Nemec)
