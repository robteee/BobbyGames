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
