using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace BobbyGames
{
    public enum DiscoveryKind { Installed, Download, TorrentReference, Shortcut }
    public sealed class SmartGameCandidate
    {
        public string Path { get; set; }
        public string InstallFolder { get; set; }
        public string IdentityPath { get; set; }
        public string Name { get; set; }
        public int Score { get; set; }
        public bool Recommended { get; set; }
        public DiscoveryKind Kind { get; set; }
        public string Evidence { get; set; }
        public string Category { get; set; }
        public string Arguments { get; set; }
        public string WorkingDir { get; set; }
        public List<string> Alternatives { get; } = new List<string>();
        public string Confidence => Recommended ? "Recommended" : "Review";
    }

    public sealed class SmartScanResult
    {
        public List<SmartGameCandidate> Candidates { get; } = new List<SmartGameCandidate>();
        public bool Complete { get; internal set; } = true;
        public int ExecutablesConsidered { get; internal set; }
        public int Excluded { get; internal set; }
        public int LowConfidence { get; internal set; }
    }

    public static class SmartGameScanner
    {
        private const int MaxDepth = 9;
        private static readonly HashSet<string> IgnoredFolders = new HashSet<string>(
            new[] { "_commonredist", "_redist", "redist", "redists", "redistributables", "prerequisites", "support",
                "supportfiles", "installers", "uninstall", "crashreporter", "tools", "sdk", "easyanticheat", "battleye",
                "directx", "dotnet", "vcredist", "cef", "logs", "plugins", "thirdparty", "third-party", "node_modules",
                "documentation", "windows", "system32", "program files", "program files (x86)", "appdata", "$recycle.bin",
                "system volume information", "windowsapps", "packagecache", "temp", "mods", "modding tools",
                "savegames", "saves", "screenshots", "backup", "backups", "downloads", "repacks", "torrent downloads" },
            StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> Structure = new HashSet<string>(
            new[] { "bin", "binaries", "win32", "win64", "x64", "x86", "data", "content", "paks", "engine", "game",
                "gamesettings", "assets", "managed", "streamingassets", "movies", "audio", "resources" },
            StringComparer.OrdinalIgnoreCase);
        private static readonly Regex ExcludedName = new Regex(
            @"^(?:unins(?:tall|\d*)|uninstaller|setup|install(?:er)?|dxsetup|vc_redist|vcredist|dotnet|ue4prereq|ueprereq|crash(?:report|handler|pad|sender)|reporter|config(?:uration)?|settings|benchmark|updat(?:e|er)|patcher|helper|notification_helper|easyanticheat|eac_|battleye|beservice|steamwebhelper|steamservice|unrealcefsubprocess|unitycrashhandler|werfault|ffmpeg|pythonw?|7z|unarc|isdone|dxdiag|editor|shadercompileworker|vc_red|vulkaninfo|vulkanconfig|directx|d3dconfig|redist|prerequisite|unpack|verify|checksum|readme|launcherhelper)(?:$|[\W_\d]|x86|x64|win32|win64|[a-z]*helper|[a-z]*reporter)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex HelperName = new Regex(
            @"(?:crashreport|crashhandler|crashpad|uninstall|benchmark|redistributable|prerequisite|shadercompileworker|anticheat|cefsubprocess|webhelper|bootstrapper|configtool|configurationtool|settingsutility|launcherhelper|modmanager|dedicatedserver|saveeditor|associatedloader|_config$|_editor$)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly HashSet<string> Utilities = new HashSet<string>(new[] {
            "chrome", "msedge", "firefox", "brave", "opera", "discord", "steam", "steamcmd", "epicgameslauncher",
            "goggalaxy", "galaxyclient", "ubisoftconnect", "uplay", "eadesktop", "origin", "battle.net", "battlenet",
            "playnite", "playnitedesktopapp", "playnitefullscreenapp", "bobbygames", "notepad", "notepadpp", "notepad++",
            "explorer", "cmd", "powershell", "pwsh", "taskmgr", "regedit", "control", "obs", "obs64", "vlc",
            "7zfm", "winrar", "qbittorrent", "utorrent", "transmission", "everything", "msiexec", "rundll32",
            "msiafterburner", "rtss", "hwinfo", "hwinfo64", "cpu-z", "cpuz", "gpu-z", "gpuz", "fiddler",
            "teams", "spotify", "citraqt", "retroarch", "pcsx2qt", "rpcs3", "dolphin", "moonlight", "sunshine"
        }.Select(Normalize), StringComparer.OrdinalIgnoreCase);
        private static readonly Regex VariantSuffix = new Regex(@"(?:[-_ ]?(?:win(?:32|64)|x(?:86|64)|shipping|release|retail|dx(?:11|12)|d3d(?:11|12)|vulkan|opengl))+$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex StrongAsset = new Regex(@"\.(?:pak|ucas|utoc|unity3d|assets|archive|vpk|rpf|bundle|bsa|ba2|pck|wad|big)$", RegexOptions.IgnoreCase);
        private static readonly Regex DownloadAsset = new Regex(@"\.(?:bin|iso|mdf|img|rar|7z|zip|r\d\d|part\d+\.rar)$", RegexOptions.IgnoreCase);

        public static string Normalize(string value) => Regex.Replace((value ?? "").ToLowerInvariant(), @"[^\p{L}\p{Nd}]", "");
        private static string Stem(string file) => Path.GetFileNameWithoutExtension(file);
        private static string Variant(string file) => Normalize(VariantSuffix.Replace(Stem(file), ""));
        public static bool IsExcluded(string filename)
        {
            var stem = Stem(filename);
            // Control.exe is both a game and Windows utility; reject by path/other evidence, not by name alone.
            return string.IsNullOrWhiteSpace(stem) || ExcludedName.IsMatch(stem) || HelperName.IsMatch(stem) ||
                (Normalize(stem) != "control" && Utilities.Contains(Normalize(stem)));
        }
        public static bool IsInside(string child, string parent)
        {
            if (string.IsNullOrWhiteSpace(child) || string.IsNullOrWhiteSpace(parent)) return false;
            try
            {
                var c = Path.GetFullPath(child).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                var p = Path.GetFullPath(parent).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                return string.Equals(c, p, StringComparison.OrdinalIgnoreCase) || c.StartsWith(p + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception) { return false; }
        }

        private static string[] Entries(string directory, bool files, SmartScanResult result)
        {
            try { return files ? Directory.GetFiles(directory) : Directory.GetDirectories(directory); }
            catch (IOException) { result.Complete = false; return new string[0]; }
            catch (UnauthorizedAccessException) { result.Complete = false; return new string[0]; }
        }
        private static bool IsReparse(string path, SmartScanResult result)
        {
            try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0; }
            catch (IOException) { result.Complete = false; return true; }
            catch (UnauthorizedAccessException) { result.Complete = false; return true; }
        }
        private static bool IsIgnoredDir(string path) => IgnoredFolders.Contains(Path.GetFileName(path));
        private static bool IsStructure(string path) => Structure.Contains(Path.GetFileName(path)) || Path.GetFileName(path).EndsWith("_Data", StringComparison.OrdinalIgnoreCase);
        private static bool IsExe(string file) => Path.GetExtension(file).Equals(".exe", StringComparison.OrdinalIgnoreCase);
        private static long Size(string file)
        {
            try { return new FileInfo(file).Length; } catch (IOException) { return 0; } catch (UnauthorizedAccessException) { return 0; }
        }
        private static bool IsNameMatch(string a, string b) => a.Length >= 3 && b.Length >= 3 &&
            (a == b || (a.Length >= 4 && b.StartsWith(a, StringComparison.Ordinal)) || (b.Length >= 4 && a.StartsWith(b, StringComparison.Ordinal)));

        private sealed class FolderInfo
        {
            public List<string> Exes = new List<string>();
            public HashSet<string> Evidence = new HashSet<string>();
            public bool HasGameEvidence => Evidence.Count > 0;
        }

        // Inspect a plausible single game tree. Do not recurse through helper or system directories.
        private static void Collect(string directory, string gameRoot, FolderInfo info, SmartScanResult result, CancellationToken token, int depth)
        {
            token.ThrowIfCancellationRequested();
            if (depth > MaxDepth) { result.Complete = false; return; }
            foreach (var file in Entries(directory, true, result))
            {
                token.ThrowIfCancellationRequested();
                if (IsReparse(file, result)) continue;
                var name = Path.GetFileName(file);
                if (name.Equals("UnityPlayer.dll", StringComparison.OrdinalIgnoreCase) || name.Equals("GameAssembly.dll", StringComparison.OrdinalIgnoreCase))
                    info.Evidence.Add("Unity runtime");
                if (name.Equals("steam_appid.txt", StringComparison.OrdinalIgnoreCase))
                    info.Evidence.Add("Steam app ID");
                if (StrongAsset.IsMatch(name) && (IsStructure(directory) || Size(file) >= 4 * 1024 * 1024))
                    info.Evidence.Add("Game asset files");
                if (!IsExe(file)) continue;
                if (IsExcluded(file)) { result.Excluded++; continue; }
                if (Regex.IsMatch(name, @"[-_]Shipping\.exe$", RegexOptions.IgnoreCase) &&
                    file.IndexOf(Path.DirectorySeparatorChar + "Binaries" + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) >= 0)
                    info.Evidence.Add("Unreal shipping executable");
                info.Exes.Add(file);
                result.ExecutablesConsidered++;
            }
            foreach (var child in Entries(directory, false, result))
            {
                token.ThrowIfCancellationRequested();
                if (IsIgnoredDir(child) || IsReparse(child, result)) continue;
                if (Path.GetFileName(child).EndsWith("_Data", StringComparison.OrdinalIgnoreCase)) info.Evidence.Add("Unity game data");
                Collect(child, gameRoot, info, result, token, depth + 1);
            }
        }

        // Folder names alone are not proof. A matching executable without engine evidence is review-only.
        private static SmartGameCandidate Rank(string file, string folder, FolderInfo info)
        {
            var stem = Stem(file); var folderName = new DirectoryInfo(folder).Name;
            var normalizedStem = Variant(file); var normalizedFolder = Normalize(folderName);
            var score = 0;
            var evidence = new List<string>();
            var matched = IsNameMatch(normalizedStem, normalizedFolder);
            if (matched) { score += normalizedStem == normalizedFolder ? 55 : 35; evidence.Add("Name matches folder"); }
            if (Path.GetDirectoryName(file).Equals(folder, StringComparison.OrdinalIgnoreCase)) score += 12;
            if (info.HasGameEvidence) { score += 45; evidence.AddRange(info.Evidence.OrderBy(x=>x)); }
            if (Regex.IsMatch(stem, @"[-_]shipping$", RegexOptions.IgnoreCase)) score += 18;
            if (Regex.IsMatch(stem, @"(?:launcher|editor|server|dedicated|modtool|config|settings)$", RegexOptions.IgnoreCase)) score -= 50;
            if (VariantSuffix.IsMatch(stem) && Regex.IsMatch(stem, @"dx(?:11|12)|d3d(?:11|12)|vulkan|opengl", RegexOptions.IgnoreCase)) score -= 12;
            if (Regex.IsMatch(stem, @"^(?:start|play|game|launcher)$", RegexOptions.IgnoreCase)) score -= 15;
            if (Size(file) >= 1024 * 1024) score += 8;
            if (Size(file) >= 16L * 1024 * 1024) score += 5;
            string product = null, description = null;
            try
            {
                var version = FileVersionInfo.GetVersionInfo(file); product = version.ProductName; description = version.FileDescription;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is System.ComponentModel.Win32Exception || ex is ArgumentException) { }
            if (IsExcluded((product ?? "") + ".exe") && !string.IsNullOrWhiteSpace(product)) score -= 100;
            if (!string.IsNullOrWhiteSpace(description) && Regex.IsMatch(description, @"\b(?:installer|uninstaller|crash reporter|updater|redistributable|configuration utility|web browser)\b", RegexOptions.IgnoreCase)) score -= 120;
            if (!string.IsNullOrWhiteSpace(product) && Normalize(product) == normalizedFolder) score += 8;
            return new SmartGameCandidate { Path = file, InstallFolder = folder, IdentityPath = folder, Name = folderName,
                Score = score, Evidence = string.Join("; ", evidence), Kind = DiscoveryKind.Installed };
        }

        private static void Pick(FolderInfo info, string folder, SmartScanResult result)
        {
            var ranked = info.Exes.Select(f => Rank(f, folder, info)).Where(c => c.Score >= 35).OrderByDescending(c => c.Score)
                .ThenBy(c => c.Path, StringComparer.OrdinalIgnoreCase).ToList();
            if (ranked.Count == 0) { if (info.Exes.Count > 0) result.LowConfidence += info.Exes.Count; return; }
            var best = ranked[0];
            // Group true rendering/platform variants. Unrelated executables remain a confidence penalty.
            var distinct = ranked.Skip(1).Where(c => Variant(c.Path) != Variant(best.Path)).ToList();
            best.Alternatives.AddRange(ranked.Skip(1).Where(c => Variant(c.Path) == Variant(best.Path)).Select(c => c.Path));
            best.Recommended = info.HasGameEvidence && best.Score >= 90 && (distinct.Count == 0 || best.Score - distinct[0].Score >= 20);
            result.Candidates.Add(best);
            result.LowConfidence += Math.Max(0, info.Exes.Count - ranked.Count);
        }

        private static bool OwnGameShape(string folder, string[] files, string[] children)
        {
            var name = Normalize(new DirectoryInfo(folder).Name);
            return files.Any(f => IsExe(f) && !IsExcluded(f) && IsNameMatch(Variant(f), name))
                || files.Any(f => Path.GetFileName(f).Equals("UnityPlayer.dll", StringComparison.OrdinalIgnoreCase) ||
                    Path.GetFileName(f).Equals("steam_appid.txt", StringComparison.OrdinalIgnoreCase))
                || children.Any(IsStructure);
        }

        private static void ScanContainer(string folder, SmartScanResult result, CancellationToken token, int depth, bool root)
        {
            token.ThrowIfCancellationRequested();
            if (depth > 5) { result.Complete = false; return; }
            var files = Entries(folder, true, result).Where(f => !IsReparse(f, result)).ToArray();
            var children = Entries(folder, false, result).Where(d => !IsIgnoredDir(d) && !IsReparse(d, result)).ToArray();
            if (OwnGameShape(folder, files, children) && !IsGenericContainer(folder))
            {
                var info = new FolderInfo();
                Collect(folder, folder, info, result, token, 0);
                Pick(info, folder, result);
                return;
            }
            // A collection may contain multiple nested groups; never collapse a whole library into a single game.
            foreach (var child in children.OrderBy(x=>x,StringComparer.OrdinalIgnoreCase))
                ScanContainer(child, result, token, depth + 1, false);
            // Loose executables have no trustworthy game context. Only expose them for deliberate review if large,
            // not from every nested helper folder. Never auto-import loose files.
            if (root)
                foreach (var f in files.Where(IsExe))
                {
                    if (IsExcluded(f)) { result.Excluded++; continue; }
                    result.ExecutablesConsidered++;
                    if (Size(f) < 1024*1024) { result.LowConfidence++; continue; }
                    result.Candidates.Add(new SmartGameCandidate { Name = Stem(f), Path = f, InstallFolder = folder,
                        IdentityPath = f, Evidence = "Loose executable; no game evidence", Score = 35, Kind = DiscoveryKind.Installed });
                }
            else if (files.Any(IsExe) && children.Length == 0)
            {
                // Unknown folder with multiple plausible binaries is review-only if it has useful assets, else omit.
                var info = new FolderInfo();
                Collect(folder, folder, info, result, token, 0);
                if (info.HasGameEvidence) Pick(info, folder, result);
                else result.LowConfidence += info.Exes.Count;
            }
        }

        private static bool IsGenericContainer(string folder)
        {
            var name = Normalize(new DirectoryInfo(folder).Name);
            return new[] {"games", "pcgames", "installedgames", "gaming", "downloads", "repacks", "torrents", "torrentdownloads", "steamapps", "common"}.Contains(name);
        }

        public static SmartScanResult Scan(string root, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            var result = new SmartScanResult();
            root = Path.GetFullPath(root);
            if (!Directory.Exists(root) || IsReparse(root, result)) { result.Complete = false; return result; }
            if (string.Equals(root.TrimEnd(Path.DirectorySeparatorChar), Path.GetPathRoot(root).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
            { result.Complete = false; return result; }
            ScanContainer(root, result, cancellation, 0, true);
            return result;
        }

        public static SmartScanResult ScanDownloads(string root, CancellationToken cancellation)
        {
            var result = new SmartScanResult();
            root = Path.GetFullPath(root);
            if (!Directory.Exists(root) || IsReparse(root, result) ||
                string.Equals(root.TrimEnd(Path.DirectorySeparatorChar), Path.GetPathRoot(root).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
            { result.Complete = false; return result; }
            ScanDownloadFolder(root, result, cancellation, 0, true);
            return result;
        }

        private static void ScanDownloadFolder(string folder, SmartScanResult result, CancellationToken token, int depth, bool root)
        {
            token.ThrowIfCancellationRequested();
            if (depth > 4) { result.Complete = false; return; }
            var files = Entries(folder, true, result).Where(f=>!IsReparse(f,result)).ToArray();
            var children = Entries(folder, false, result).Where(d=>!IsReparse(d,result) && (!IgnoredFolders.Contains(Path.GetFileName(d)) || new[]{"downloads","repacks","torrent downloads"}.Contains(Path.GetFileName(d),StringComparer.OrdinalIgnoreCase))).ToArray();
            var setup = files.FirstOrDefault(f => IsExe(f) && Regex.IsMatch(Stem(f), @"^(?:setup|install(?:er)?)(?:[-_ .\d].*)?$", RegexOptions.IgnoreCase));
            var assets = files.Where(f=>DownloadAsset.IsMatch(f) && Size(f)>0).ToArray();
            if (setup != null && assets.Length > 0)
            {
                result.Candidates.Add(new SmartGameCandidate { Name = CleanDownloadName(new DirectoryInfo(folder).Name), Path = setup,
                    InstallFolder = folder, IdentityPath = folder, Kind = DiscoveryKind.Download, Evidence = "Installer + accompanying archive files; not installed", Recommended = false, Score = 60 });
                return;
            }
            foreach (var file in files.Where(f=>Path.GetExtension(f).Equals(".torrent",StringComparison.OrdinalIgnoreCase) || (DownloadAsset.IsMatch(f) && Size(f)>=1024*1024)).GroupBy(f=>Regex.Replace(Stem(f),@"(?:[._-]part\d+|[._-]\d{3})$","",RegexOptions.IgnoreCase)+"|"+Path.GetExtension(f).Equals(".torrent",StringComparison.OrdinalIgnoreCase),StringComparer.OrdinalIgnoreCase).Select(g=>g.OrderBy(f=>f,StringComparer.OrdinalIgnoreCase).First()))
            {
                var torrent = Path.GetExtension(file).Equals(".torrent",StringComparison.OrdinalIgnoreCase);
                result.Candidates.Add(new SmartGameCandidate { Name = CleanDownloadName(Regex.Replace(Stem(file),@"(?:[._-]part\d+|[._-]\d{3})$","",RegexOptions.IgnoreCase)), Path = file,
                    InstallFolder = folder, IdentityPath = file, Kind = torrent ? DiscoveryKind.TorrentReference : DiscoveryKind.Download,
                    Evidence = torrent ? "Torrent reference only; payload not verified" : "Archive; not installed", Score = 35, Recommended = false });
            }
            foreach (var child in children) ScanDownloadFolder(child, result, token, depth + 1, false);
        }

        private static string CleanDownloadName(string name) => Regex.Replace(name, @"\s*\[(?:[^\]]*(?:repack|fitgirl|dodi)[^\]]*)\]\s*$", "", RegexOptions.IgnoreCase).Trim();
    }
}
