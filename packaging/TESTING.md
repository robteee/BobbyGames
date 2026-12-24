# v0.1 preview verification
- Upstream Playnite tag 10.67 + official 10.67 portable archive SHA256 verified against release metadata.
- Core scanner built and executed on .NET 8 Linux using temporary mock game trees: 17 assertions passed.
- Scanner add-on compiled against the official Playnite 10.67 SDK for net462: zero warnings, zero errors.
- Modified XAML parses as XML; package structure, manifests and ZIP CRCs checked.
- Not verified: actual Windows WPF rendering, Playnite runtime loading, controllers, Sunshine streaming, existing library backup/restore, portable install or actual database reconciliation. The fixture suite exercises the scanning strategy but doesn't run Playnite itself.
- No operation has been performed on BobbyOs or its real game library.

# v0.2 installer verification
- Scanner add-on and Windows GUI installer compile against .NET Framework
  4.6.2 references. Installer is a Windows PE WinExe with all three packages
  and the setup guide embedded.
- The pinned official 10.67 archive's SHA-256 and engine executable layout
  were checked; installer validates this hash before extraction.
- Fresh theme config uses the official settings schema and manifest IDs;
  standard desktop onboarding is retained for optional integrations.
- On re-run, existing installation files are retained; only shortcuts are
  recreated. A partial/unknown destination is refused rather than erased.
- Windows smoke test pending: double-click installer, install, start desktop,
  confirm both themes, add a game, start fullscreen via Start and Moonlight,
  confirm playtime tracking, verify regular Playnite remains unchanged.

# v0.3 preview
- Scanner fixtures exercise game evidence, false positives, DX alternatives,
  nested collections, download/torrent distinction, grouped multipart
  archives, cancellation and offline/drive-root rejection.
- Scanner and installer build against official SDK/.NET Framework 4.6.2.
- In-place upgrade stages only BobbyGames payload files, not the game
  database; original payload backed up during replacement and restored if
  replacement fails. New installs separate data from program files.
- Windows smoke test still REQUIRED: install to custom path, confirm data
  path, compare original Playnite library before/after import, scan known
  folders, verify legacy scanner buttons redirect, upgrade v0.2, check
  Windows Installed apps, uninstall keep data/reinstall, uninstall remove
  data, run fullscreen with Sunshine/Moonlight. No Windows runtime test
  performed from the Linux build host.

# v0.3.1 setup patch
- Setup targets .NET Framework 4.6.2; unchanged v0.3.0 scanner/theme payloads.
- Regression fixtures verify explicit mode validation, fresh/copy/keep review
  differences, exact source paths and shortcut choices, duplicate-free
  multi-folder selection.
- Windows smoke test: open installer alongside v0.2; verify neither option
  is silently chosen; select New installation, type/browse a new path, choose
  Start fresh or Copy, test source multi-selection of Completed/In Progress/
  Upcoming with Ctrl-click, check Review changes after Back, then cancel.
  Test Upgrade separately (fixed existing folder, explicit Keep).
- Actual Windows UI, install, upgrade, registry and uninstall runtime checks
  remain pending; Linux fixtures validate selection logic and build only.

# v0.3.2-rc.1 regression gate
- `bobbygames-tests`: independent mode/library selection, populated profile and
  library resolution, exact copied bytes, source isolation, occupied destination.
- `packaging/installer-tests`: disposable Windows runner only. Opens actual
  WinForms setup against mock new/legacy profiles, checks controls and review,
  creates separate copied data, applies the actual payload upgrade (stub engine
  files), and verifies both prior libraries remain intact. Produces form images.
- `.github/workflows/bobbygames-installer.yml`: gates candidate artifact on
  fixture tests, installer build and Windows form/migration tests. No public
  release, tag or automatic merge.
- Full engine download/extraction, actual Playnite database deserialization,
  registration/shortcuts, uninstall/reinstall and Moonlight are NOT exercised
  by these fixtures. A full disposable Windows installation smoke test is
  required before promotion to a release.
