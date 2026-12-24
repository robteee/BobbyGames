# BobbyGames
**Version 0.1.0 preview — part of the BobbyOs ecosystem.**

A Playnite 10.67 fork focused on controller-first gaming, smarter standalone game discovery and preserving the library features that already work.

## Get started
Download [BobbyGames-v0.1.0-Preview.zip](dist/BobbyGames-v0.1.0-Preview.zip) (use the Download raw file button in GitHub), extract it and read README.txt.

The preview includes a compiled .NET Framework add-on and two installable themes. It can run on the official Playnite 10.67 engine, including a separate portable setup. No Windows source build is required for the preview. The full native fork is source-only in this release.

### What changed
- Smart scan: one best executable per game folder, confidence ranking, game-specific helper exclusion, cancellation, and manual review.
- Optional auto-import on Playnite library updates for explicitly watched roots. Uncertain or unchecked entries remain unimported. Existing database entries and playtime are preserved.
- Uninstalled BobbyGames-managed folders are marked unavailable, not removed. Incomplete or missing roots do not trigger removals.
- Modern charcoal/mint desktop and OLED-oriented controller themes, fullscreen BobbyGames branding.
- Native fork source also replaces the folder import default with the new scanner; legacy scan remains selectable. Separate default data folder and application identity, with upstream program auto-update disabled in the native fork.
- Native Playnite game tracking, platform integrations, metadata, favorites, emulation, fullscreen and controller navigation retained.

### On BobbyOs
Install the preview add-on into your existing Playnite or use the separate portable setup. **Back up your original library first.** Never point two installations at the same writable database. Reuse your backup/restore to keep historical playtime. Configure one Sunshine app pointing at Playnite.FullscreenApp.exe; see packaging/README.txt.

### Build & test
- Scanner test harness: `dotnet run --project bobbygames-tests/Scanner.Tests.csproj`
- Add-on: `dotnet build addons/BobbyScanner/BobbyScanner.csproj -c Release -p:PlayniteSDKPath="C:\path\to\Playnite.SDK.dll"` (the official 10.67 SDK DLL)
- Package: `python packaging/package.py`
- Full WPF native build: Windows with Visual Studio 2026/.NET Framework 4.6.2 targeting pack, PowerShell 7 and upstream build prerequisites. See [original project instructions](README.Playnite.md). Licensed controller-font/audio resources are not supplied or recreated. The portable add-on route avoids rebuilding those dependencies.

### Status and constraints
Core scanner fixture tests pass; add-on compiles with zero warnings and errors against the actual Playnite 10.67 SDK. The Windows runtime, database reconciliation, WPF theme rendering, portable installation and controller/Sunshine behavior still require a Windows smoke test. Heuristics need real-world tuning for game collections; no live filesystem watcher, automatic move matching, advanced analytics or separate native executable yet.

Upstream source: [Playnite](https://github.com/JosefNemec/Playnite), tag 10.67, commit 167c9ca1ad416cbd1febb08fbcc3b3942a9d31a8. MIT license, copyright Josef Nemec. Original documentation and copyright notices retained; BobbyGames is an independent project, not an official Playnite release.
