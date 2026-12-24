# BobbyGames
**Version 0.3.0 preview — part of the BobbyOs ecosystem.**

A Playnite 10.67 fork and portable launcher focused on controller-first gaming, accurate standalone game discovery and keeping your existing library history.

## Get started

Download [BobbyGames-v0.3.0-Setup.exe](https://github.com/robteee/BobbyGames/releases/tag/v0.3.0) from release Assets. Open the download, choose the program directory and shortcuts, configure discovery sources, review and confirm. Click **Open BobbyGames**. Next time, use Windows Start or the optional desktop shortcut.

**No PowerShell, manual ZIP extraction, File Explorer navigation or separate theme/add-on setup.**

## v0.3 changes

- Branded installer with editable destination, folder picker, dedicated source configuration step and review/confirmation.
- In-place v0.2 upgrade detection, isolated optional read-only Playnite library copy, separate data path for fresh installations, Windows Installed apps registration and keep/remove-data uninstaller.
- Strict installed-game evidence, helper exclusions, nested collection traversal, DX alternatives grouped, uncertain candidates require review. Generic installed-program UI redirected by the extension in the pinned 10.67 engine.
- Separate installed, download/repack and shortcut sources; torrent references distinguished from downloaded game archives. No downloaded installers executed. Downloaded games remain uninstalled with no play action.
- Shortcut-folder categories, duplicate checks, same-location reinstall and confirmed possible move/reinstall relinking; original playtime and game GUID preserved.
- Desktop/fullscreen themes, native library integrations, controller navigation, playtime and emulation remain available through the official engine.

See [README.txt](packaging/README.txt) for full installation, upgrade, scanning, uninstall and Sunshine/Moonlight instructions.

## Build and test (development only)

- Scanner fixture tests: `dotnet run --project bobbygames-tests/Scanner.Tests.csproj`
- Add-on: `dotnet build addons/BobbyScanner/BobbyScanner.csproj -c Release -p:PlayniteSDKPath=path/to/Playnite.SDK.dll` (official 10.67 SDK)
- Payloads: `python packaging/package.py`
- Installer: `dotnet build packaging/installer/BobbyGames.Setup.csproj -c Release` after packaging payloads. Copy the resulting Windows executable to `BobbyGames-v0.3.0-Setup.exe`.
- Full native WPF fork: requires upstream Windows build resources; see [original documentation](README.Playnite.md). Licensed controller-font/audio resources are not supplied or reconstructed.

## Preview limitations

Installer and scanner compile against .NET Framework 4.6.2; scanner fixtures run on .NET 8. Windows runtime smoke tests (including upgrade/uninstall, library copy, theme and UI redirect, controller/Sunshine) remain pending. This is an unsigned launcher for the official portable engine, not a fully rebuilt independent native application. Some engine dialogs still say Playnite. Fully unified store/ROM onboarding and automatic standalone-game metadata enrichment remain follow-up work. The review queue is intentionally conservative and download/torrent records are never launched.

Upstream: [Playnite](https://github.com/JosefNemec/Playnite), tag 10.67, commit 167c9ca1ad416cbd1febb08fbcc3b3942a9d31a8. MIT license, copyright Josef Nemec. Original documentation and copyright notices retained. BobbyGames is an independent project, not an official Playnite release.
