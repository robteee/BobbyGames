using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;

namespace BobbyGames
{
    // No dependency on Playnite or WPF: this engine can be tested separately.
    public sealed class SmartGameCandidate
    {
        public string Path { get; set; }
        public string InstallFolder { get; set; }
        public string IdentityPath { get; set; }
        public string Name { get; set; }
        public int Score { get; set; }
        public bool Recommended { get; set; }
        public string Confidence { get { return Recommended ? "Recommended" : "Review"; } }
    }

    public sealed class SmartScanResult
    {
        public List<SmartGameCandidate> Candidates { get; } = new List<SmartGameCandidate>();
        public bool Complete { get; internal set; } = true;
        public int ExecutablesConsidered { get; internal set; }
    }

    public static class SmartGameScanner
    {
        private static readonly HashSet<string> IgnoredFolders = new HashSet<string>(
            new[] { "_commonredist", "_redist", "redist", "redists", "redistributables", "prerequisites",
                "support", "supportfiles", "installers", "uninstall", "crashreporter", "tools", "sdk",
                "easyanticheat", "battleye", "directx", "dotnet", "vcredist", "cef", "engine", "logs",
                "plugins", "thirdparty", "third-party", "node_modules", "documentation", "windows",
                "system32", "program files", "program files (x86)", "appdata", "$recycle.bin",
                "system volume information", "windowsapps", "packagecache", "temp" },
            StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> GameStructure = new HashSet<string>(
            new[] { "bin", "binaries", "win32", "win64", "x64", "x86", "data", "content", "paks",
                "engine", "game", "gamesettings", "assets" }, StringComparer.OrdinalIgnoreCase);
        private static readonly Regex ExcludedName = new Regex(
            @"^(?:unins(?:tall|\d*)|uninstaller|setup|install(?:er)?|dxsetup|vc_redist|vcredist|dotnet|ue4prereq|ueprereq|crash(?:report|handler|pad|sender)|reporter|config(?:uration)?|settings|benchmark|updat(?:e|er)|patcher|helper|notification_helper|easyanticheat|eac_|battleye|beservice|steamwebhelper|steamservice|unrealcefsubprocess|unitycrashhandler|werfault|ffmpeg|pythonw?|7z|unarc|isdone|dxdiag|editor|shadercompileworker)(?:$|[\W_\d]|x86|x64|win32|win64|[a-z]*helper|[a-z]*reporter)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex HelperName = new Regex(
            @"(?:crashreport|crashhandler|crashpad|uninstall|benchmark|redistributable|prerequisite|shadercompileworker|anticheat|cefsubprocess|webhelper|bootstrapper|^config(?:uration)?(?:tool|utility|manager|editor)$)",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static string Normalize(string value)
        {
            return Regex.Replace((value ?? "").ToLowerInvariant(), @"[^\p{L}\p{Nd}]", "");
        }

        public static bool IsExcluded(string filename)
        {
            var stem = System.IO.Path.GetFileNameWithoutExtension(filename);
            return string.IsNullOrWhiteSpace(stem) || ExcludedName.IsMatch(stem) || HelperName.IsMatch(stem);
        }

        public static bool IsInside(string child, string parent)
        {
            if (string.IsNullOrWhiteSpace(child) || string.IsNullOrWhiteSpace(parent)) return false;
            try
            {
                var c = System.IO.Path.GetFullPath(child).TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar);
                var p = System.IO.Path.GetFullPath(parent).TrimEnd(System.IO.Path.DirectorySeparatorChar, System.IO.Path.AltDirectorySeparatorChar);
                return string.Equals(c, p, StringComparison.OrdinalIgnoreCase) ||
                    c.StartsWith(p + System.IO.Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception) { return false; }
        }

        private static string[] Entries(string directory, bool files, SmartScanResult result)
        {
            try
            {
                return files ? Directory.GetFiles(directory, "*.exe") : Directory.GetDirectories(directory);
            }
            catch (IOException) { result.Complete = false; return new string[0]; }
            catch (UnauthorizedAccessException) { result.Complete = false; return new string[0]; }
        }

        private static bool IsReparse(string path, SmartScanResult result)
        {
            try { return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0; }
            catch (IOException) { result.Complete = false; return true; }
            catch (UnauthorizedAccessException) { result.Complete = false; return true; }
        }

        private static SmartGameCandidate Rank(string file, string folder, string identity, int depth)
        {
            var stem = System.IO.Path.GetFileNameWithoutExtension(file);
            var folderName = new DirectoryInfo(folder).Name;
            var normalizedStem = Normalize(Regex.Replace(stem, @"(?:[-_ ]?(?:win(?:32|64)|x(?:86|64)|shipping|release|retail))+$", "", RegexOptions.IgnoreCase));
            var normalizedFolder = Normalize(folderName);
            string product = null;
            try { product = FileVersionInfo.GetVersionInfo(file).ProductName; }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            catch (System.ComponentModel.Win32Exception) { }
            catch (ArgumentException) { }
            if (string.IsNullOrWhiteSpace(product) || IsExcluded(product + ".exe") ||
                new[] { "unrealengine", "unity", "microsoftwindows", "application", "game", "launcher" }.Contains(Normalize(product)))
            {
                product = null;
            }
            var productNormalized = Normalize(product);
            var score = 15;
            if (depth == 0) score += 20;
            if (normalizedStem.Length >= 3 && normalizedStem == normalizedFolder) score += 65;
            else if (normalizedStem.Length >= 4 && normalizedFolder.StartsWith(normalizedStem, StringComparison.Ordinal)) score += 45;
            else if (normalizedFolder.Length >= 4 && normalizedStem.StartsWith(normalizedFolder, StringComparison.Ordinal)) score += 35;
            if (productNormalized.Length >= 4 && productNormalized == normalizedFolder) score += 35;
            if (productNormalized.Length >= 4 && productNormalized == normalizedStem) score += 15;
            if (Regex.IsMatch(stem, @"[-_]shipping$", RegexOptions.IgnoreCase)) score += 25;
            if (Regex.IsMatch(stem, @"^launcher$|^start$|^play$", RegexOptions.IgnoreCase)) score -= 15;
            if (Regex.IsMatch(stem, @"(?:launcher|editor|server|dedicated|modtool|config|settings)$", RegexOptions.IgnoreCase)) score -= 25;
            try
            {
                var length = new FileInfo(file).Length;
                if (length >= 1024 * 1024) score += 10;
                if (length >= 16L * 1024 * 1024) score += 5;
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            var name = product != null && productNormalized == normalizedFolder ? product : folderName;
            if (identity == file) name = product ?? stem;
            return new SmartGameCandidate { Path = file, InstallFolder = folder, IdentityPath = identity,
                Name = name, Score = score };
        }

        private static void Collect(string directory, string folder, string identity, int depth,
            List<SmartGameCandidate> candidates, SmartScanResult result, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            foreach (var file in Entries(directory, true, result))
            {
                cancellation.ThrowIfCancellationRequested();
                if (!IsExcluded(file) && !IsReparse(file, result))
                {
                    result.ExecutablesConsidered++;
                    candidates.Add(Rank(file, folder, identity, depth));
                }
            }
            foreach (var child in Entries(directory, false, result))
            {
                cancellation.ThrowIfCancellationRequested();
                if (!IgnoredFolders.Contains(System.IO.Path.GetFileName(child)) && !IsReparse(child, result))
                    Collect(child, folder, identity, depth + 1, candidates, result, cancellation);
            }
        }

        private static void Pick(List<SmartGameCandidate> candidates, SmartScanResult result)
        {
            var sorted = candidates.OrderByDescending(c => c.Score).ThenBy(c => c.Path, StringComparer.OrdinalIgnoreCase).ToList();
            if (sorted.Count == 0) return;
            var best = sorted[0];
            best.Recommended = best.Score >= 75 && (sorted.Count == 1 || best.Score - sorted[1].Score >= 15);
            result.Candidates.Add(best);
            // Alternatives remain available via the legacy full scan or manual executable selection.
        }

        public static SmartScanResult Scan(string root, CancellationToken cancellation)
        {
            cancellation.ThrowIfCancellationRequested();
            var result = new SmartScanResult();
            root = System.IO.Path.GetFullPath(root);
            if (!Directory.Exists(root) || IsReparse(root, result))
            {
                result.Complete = false;
                return result;
            }
            var directFiles = Entries(root, true, result).Where(f => !IsExcluded(f) && !IsReparse(f, result)).ToArray();
            var children = Entries(root, false, result);
            // A single game may be selected directly, or a parent folder containing games.
            var rootName = Normalize(new DirectoryInfo(root).Name);
            var rootLooksLikeGame = children.Any(c => GameStructure.Contains(System.IO.Path.GetFileName(c))) ||
                directFiles.Any(f => rootName.Length >= 4 && Normalize(System.IO.Path.GetFileNameWithoutExtension(f)) == rootName);
            if (rootLooksLikeGame)
            {
                var candidates = new List<SmartGameCandidate>();
                Collect(root, root, root, 0, candidates, result, cancellation);
                Pick(candidates, result);
            }
            else
            {
                // Loose .exe files at the root are independent, never collapsed into a fictitious game.
                foreach (var file in directFiles)
                {
                    cancellation.ThrowIfCancellationRequested();
                    result.ExecutablesConsidered++;
                    var candidate = Rank(file, root, file, 0);
                    candidate.Recommended = false;
                    result.Candidates.Add(candidate);
                }
                foreach (var directory in children.OrderBy(c => c, StringComparer.OrdinalIgnoreCase))
                {
                    cancellation.ThrowIfCancellationRequested();
                    if (IgnoredFolders.Contains(System.IO.Path.GetFileName(directory)) || IsReparse(directory, result)) continue;
                    var candidates = new List<SmartGameCandidate>();
                    Collect(directory, directory, directory, 0, candidates, result, cancellation);
                    Pick(candidates, result);
                }
            }
            return result;
        }
    }
}
