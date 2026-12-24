# v0.1 preview verification
- Upstream Playnite tag 10.67 + official 10.67 portable archive SHA256 verified against release metadata.
- Core scanner built and executed on .NET 8 Linux using temporary mock game trees: 17 assertions passed.
- Scanner add-on compiled against the official Playnite 10.67 SDK for net462: zero warnings, zero errors.
- Modified XAML parses as XML; package structure, manifests and ZIP CRCs checked.
- Not verified: actual Windows WPF rendering, Playnite runtime loading, controllers, Sunshine streaming, existing library backup/restore, portable install or actual database reconciliation. The fixture suite exercises the scanning strategy but doesn't run Playnite itself.
- No operation has been performed on BobbyOs or its real game library.
