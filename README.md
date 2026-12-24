# BobbyGames
**Version 0.2.0 preview — part of the BobbyOs ecosystem.**

A Playnite 10.67 fork focused on controller-first gaming, smarter standalone game discovery and preserving the library features that already work.

## Get started
1. Download [BobbyGames-v0.2.0-Setup.exe](https://github.com/robteee/BobbyGames/releases/tag/v0.2.0) from the release Assets.
2. Open the download, click **Install BobbyGames**, then **Open BobbyGames**.
3. On first launch, choose or skip the optional store integrations. Next time, search Windows Start for **BobbyGames** or **BobbyGames Fullscreen**.

**No PowerShell, ZIP extraction, manual theme/add-on installation, or File Explorer navigation.** The installer selects both themes, installs the smart scanner, and creates shortcuts. The official Playnite 10.67 engine downloads automatically and is SHA-256 verified. The install is isolated in your user profile; existing Playnite files are untouched.

See [setup guide](packaging/README.txt) for library import, playtime migration and Sunshine. The guide is also in the Rob Holdings Start menu.

### What changed
- Smart scan: one best executable per game folder, confidence ranking, game-specific helper exclusion, cancellation, and manual review.
- Optional auto-import on Playnite library updates for explicitly watched roots. Uncertain or unchecked entries remain unimported. Existing database entries and playtime are preserved.
- Uninstalled BobbyGames-managed folders are marked unavailable, not removed. Incomplete or missing roots do not trigger removals.
- Modern charcoal/mint desktop and OLED-oriented controller themes, fullscreen BobbyGames branding.
- Native fork source also replaces the folder import default with the new scanner; legacy scan remains selectable. Separate default data folder and application identity, with upstream program auto-update disabled in the native fork.
- Native Playnite game tracking, platform integrations, metadata, favorites, emulation, fullscreen and controller navigation retained.

### On BobbyOs
Run the installer and use the Start menu shortcuts. **Back up your original library before migrating history.** Never point two installations at the same writable database. Configure one Sunshine app named BobbyGames to open the fullscreen interface, using the detached launcher command in the setup guide.

### Build & test
- Scanner test harness: `dotnet run --project bobbygames-tests/Scanner.Tests.csproj`
- Add-on: `dotnet build addons/BobbyScanner/BobbyScanner.csproj -c Release -p:PlayniteSDKPath="C:\path\to\Playnite.SDK.dll"` (the official 10.67 SDK DLL)
- Package payloads: `python packaging/package.py`
- Installer: `dotnet build packaging/installer/BobbyGames.Setup.csproj -c Release` after packaging payloads. Copy the resulting WinExe to `BobbyGames-v0.2.0-Setup.exe`. The installer is unsigned; no signing certificate is configured.
- Full WPF native build: Windows with Visual Studio 2026/.NET Framework 4.6.2 targeting pack, PowerShell 7 and upstream build prerequisites. See [original project instructions](README.Playnite.md). Licensed controller-font/audio resources are not supplied or recreated. The portable add-on route avoids rebuilding those dependencies.

### Status and constraints
Core scanner fixture tests pass; add-on compiles against the actual Playnite 10.67 SDK. The v0.2 Windows GUI installer builds against .NET Framework 4.6.2. The Windows runtime, database reconciliation, WPF theme rendering, installation and controller/Sunshine behavior still require a Windows smoke test. Heuristics need real-world tuning for game collections; no live filesystem watcher, automatic move matching, advanced analytics or fully rebuilt native engine yet. The branded BobbyGames.exe launcher calls the official portable engine.

Upstream source: [Playnite](https://github.com/JosefNemec/Playnite), tag 10.67, commit 167c9ca1ad416cbd1febb08fbcc3b3942a9d31a8. MIT license, copyright Josef Nemec. Original documentation and copyright notices retained; BobbyGames is an independent project, not an official Playnite release.
