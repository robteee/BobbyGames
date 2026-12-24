using Playnite;
using Playnite.SDK;
using Playnite.SDK.Models;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace BobbyGames
{
    public static class LibrarySync
    {
        public const string IdentityPrefix = "bobbygames:v1:";
        public const string DownloadPrefix = "bobbygames:download:";
        public const string TorrentPrefix = "bobbygames:torrent:";
        public static bool IsDownload(SmartGameCandidate c) => c.Kind == DiscoveryKind.Download || c.Kind == DiscoveryKind.TorrentReference;
        public static string CandidateId(SmartGameCandidate candidate)
        {
            using (var hash = SHA256.Create())
            {
                var path = Path.GetFullPath(candidate.IdentityPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).ToUpperInvariant();
                return (candidate.Kind == DiscoveryKind.Download ? DownloadPrefix : candidate.Kind == DiscoveryKind.TorrentReference ? TorrentPrefix : IdentityPrefix) + BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(path))).Replace("-", "").ToLowerInvariant();
            }
        }

        public static bool IsKnown(SmartGameCandidate candidate, IEnumerable<Game> games, Func<Game, string, string> expand)
        {
            var id = CandidateId(candidate);
            var isLoose = candidate.Kind == DiscoveryKind.Shortcut || string.Equals(candidate.IdentityPath, candidate.Path, StringComparison.OrdinalIgnoreCase);
            foreach (var game in games)
            {
                if (game.GameId == id) return true;
                if (IsDownload(candidate))
                {
                    // Never create a second record for a known matching title. Do not overwrite store metadata.
                    if (SmartGameScanner.Normalize(game.Name) == SmartGameScanner.Normalize(candidate.Name)) return true;
                    continue;
                }
                var install = expand(game, game.InstallDirectory);
                if (!isLoose && !string.IsNullOrWhiteSpace(install) && Path.IsPathRooted(install) &&
                    SmartGameScanner.IsInside(install, candidate.InstallFolder))
                    return true;
                foreach (var action in game.GameActions ?? new System.Collections.ObjectModel.ObservableCollection<GameAction>())
                {
                    if (action.Type != GameActionType.File || string.IsNullOrWhiteSpace(action.Path)) continue;
                    var path = expand(game, action.Path);
                    if (string.Equals(path, candidate.Path, StringComparison.OrdinalIgnoreCase) ||
                        (!isLoose && Path.IsPathRooted(path ?? "") && SmartGameScanner.IsInside(path, candidate.InstallFolder)))
                        return true;
                }
            }
            return false;
        }

        private static GameAction Action(SmartGameCandidate c, string path, bool play) => new GameAction
        {
            Name = play ? c.Name : Path.GetFileNameWithoutExtension(path),
            Path = path, WorkingDir = play && !string.IsNullOrWhiteSpace(c.WorkingDir) ? c.WorkingDir : Path.GetDirectoryName(path),
            Arguments = play ? c.Arguments : null, Type = GameActionType.File, IsPlayAction = play
        };

        public static GameMetadata CreateMetadata(SmartGameCandidate candidate)
        {
            var download = IsDownload(candidate);
            var actions = new List<GameAction>();
            if (!download)
            {
                actions.Add(Action(candidate, candidate.Path, true));
                actions.AddRange(candidate.Alternatives.Where(File.Exists).Select(p=>Action(candidate,p,false)));
            }
            var status = candidate.Kind == DiscoveryKind.TorrentReference ? "BobbyGames: Torrent reference" :
                download ? "BobbyGames: Downloaded / not installed" : "BobbyGames: Local game";
            return new GameMetadata
            {
                Name = candidate.Name,
                GameId = CandidateId(candidate),
                IsInstalled = !download,
                InstallDirectory = download ? null : candidate.InstallFolder,
                Platforms = new HashSet<MetadataProperty> { new MetadataSpecProperty("pc_windows") },
                GameActions = actions,
                Tags = new HashSet<MetadataProperty>{new MetadataNameProperty(status)},
                Categories = string.IsNullOrWhiteSpace(candidate.Category) ? null : new HashSet<MetadataProperty>{new MetadataNameProperty(candidate.Category)}
            };
        }

        // A potential moved/reinstalled game must be explicitly approved; never merge by a fuzzy name.
        public static Game FindRelink(SmartGameCandidate candidate, IEnumerable<Game> games, Func<Game,string,string> expand)
        {
            if (IsDownload(candidate)) return null;
            var title = SmartGameScanner.Normalize(candidate.Name);
            var matches = games.Where(g=>g.IsCustomGame && !g.IsRunning && !g.IsLaunching && !g.OverrideInstallState &&
                !string.IsNullOrWhiteSpace(g.GameId) && SmartGameScanner.Normalize(g.Name)==title &&
                (g.GameId.StartsWith(DownloadPrefix,StringComparison.Ordinal) || g.GameId.StartsWith(TorrentPrefix,StringComparison.Ordinal) ||
                (g.GameId.StartsWith(IdentityPrefix,StringComparison.Ordinal) && g.GameActions != null &&
                 g.GameActions.Count(a=>a.Type==GameActionType.File && a.IsPlayAction)==1 &&
                 g.GameActions.Where(a=>a.Type==GameActionType.File && a.IsPlayAction).All(a=>
                    !File.Exists(expand(g,a.Path)) && string.Equals(Path.GetFileName(expand(g,a.Path)),Path.GetFileName(candidate.Path),StringComparison.OrdinalIgnoreCase))))).Take(2).ToList();
            return matches.Count==1 ? matches[0] : null;
        }

        public static List<Game> AddCandidates(IGameDatabase database, IEnumerable<SmartGameCandidate> candidates,
            Func<Game, string, string> expand, bool allowRelink = false)
        {
            var added = new List<Game>();
            var existing = database.Games.ToList();
            foreach (var candidate in candidates)
            {
                if (!File.Exists(candidate.Path) || IsKnown(candidate, existing, expand) ||
                    database.ImportExclusions[ImportExclusionItem.GetId(CandidateId(candidate), Guid.Empty)] != null)
                    continue;
                var relink = FindRelink(candidate,existing,expand);
                if (relink != null)
                {
                    if (!allowRelink) continue;
                    var wasDownload = relink.GameId.StartsWith(DownloadPrefix,StringComparison.Ordinal) || relink.GameId.StartsWith(TorrentPrefix,StringComparison.Ordinal);
                    var oldPlay = relink.GameActions?.FirstOrDefault(a=>a.IsPlayAction && a.Type==GameActionType.File);
                    if (wasDownload || oldPlay == null) relink.GameActions = new System.Collections.ObjectModel.ObservableCollection<GameAction>{Action(candidate,candidate.Path,true)};
                    else { oldPlay.Path = candidate.Path; oldPlay.WorkingDir = Path.GetDirectoryName(candidate.Path); }
                    relink.GameId = CandidateId(candidate);
                    relink.InstallDirectory = candidate.InstallFolder;
                    relink.IsInstalled = true;
                    var tags = new HashSet<Guid>(database.Tags.Where(t=>t.Name=="BobbyGames: Downloaded / not installed" || t.Name=="BobbyGames: Torrent reference").Select(t=>t.Id));
                    if (relink.TagIds != null) relink.TagIds = relink.TagIds.Where(id=>!tags.Contains(id)).ToList();
                    database.Games.Update(relink);
                    added.Add(relink);
                    continue;
                }
                // When there are ambiguous same-name managed games, don't silently create another on auto scan.
                if (!allowRelink && existing.Any(g=>SmartGameScanner.Normalize(g.Name)==SmartGameScanner.Normalize(candidate.Name))) continue;
                var game = database.ImportGame(CreateMetadata(candidate));
                added.Add(game);
                existing.Add(game);
            }
            return added;
        }

        // Only manage games BobbyGames created; do not rewrite launch actions, metadata or playtime.
        // A missing root/incomplete traversal must never be interpreted as uninstalling everything.
        public static int Reconcile(IGameDatabase database, string root, SmartScanResult result, Func<Game, string, string> expand)
        {
            if (!result.Complete || !Directory.Exists(root)) return 0;
            int changed = 0;
            foreach (var game in database.Games.ToList())
            {
                if (game.GameId == null || !game.GameId.StartsWith(IdentityPrefix, StringComparison.Ordinal) ||
                    game.OverrideInstallState || game.IsRunning || game.IsLaunching || !game.IsCustomGame) continue;
                var install = expand(game, game.InstallDirectory);
                if (string.IsNullOrWhiteSpace(install) || !Path.IsPathRooted(install) ||
                    !SmartGameScanner.IsInside(install, root)) continue;
                var actions = game.GameActions?.Where(a => a.IsPlayAction && a.Type == GameActionType.File).ToList();
                if (actions == null || actions.Count != 1) continue;
                var executable = expand(game, actions[0].Path);
                if (string.IsNullOrWhiteSpace(executable) || !Path.IsPathRooted(executable) || !SmartGameScanner.IsInside(executable, install)) continue;

                // If the folder still exists but the executable disappeared, leave the entry untouched for manual review.
                // A known existing executable may restore a previously uninstalled entry.
                bool exists = File.Exists(executable);
                bool installMissing = !Directory.Exists(install);
                if ((exists && !game.IsInstalled) || (installMissing && game.IsInstalled))
                {
                    game.IsInstalled = exists;
                    database.Games.Update(game);
                    changed++;
                }
            }
            return changed;
        }
    }
}
