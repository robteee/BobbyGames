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
        public static string CandidateId(SmartGameCandidate candidate)
        {
            using (var hash = SHA256.Create())
            {
                var path = Path.GetFullPath(candidate.IdentityPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).ToUpperInvariant();
                return IdentityPrefix + BitConverter.ToString(hash.ComputeHash(Encoding.UTF8.GetBytes(path))).Replace("-", "").ToLowerInvariant();
            }
        }

        public static bool IsKnown(SmartGameCandidate candidate, IEnumerable<Game> games, Func<Game, string, string> expand)
        {
            var id = CandidateId(candidate);
            var isLoose = string.Equals(candidate.IdentityPath, candidate.Path, StringComparison.OrdinalIgnoreCase);
            foreach (var game in games)
            {
                if (game.GameId == id) return true;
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

        public static GameMetadata CreateMetadata(SmartGameCandidate candidate)
        {
            return new GameMetadata
            {
                Name = candidate.Name,
                GameId = CandidateId(candidate),
                IsInstalled = true,
                InstallDirectory = candidate.InstallFolder,
                Platforms = new HashSet<MetadataProperty> { new MetadataSpecProperty("pc_windows") },
                GameActions = new List<GameAction>
                {
                    new GameAction { Name = candidate.Name, Path = candidate.Path, WorkingDir = Path.GetDirectoryName(candidate.Path),
                        Type = GameActionType.File, IsPlayAction = true }
                }
            };
        }

        public static List<Game> AddCandidates(IGameDatabase database, IEnumerable<SmartGameCandidate> candidates,
            Func<Game, string, string> expand)
        {
            var added = new List<Game>();
            var existing = database.Games.ToList();
            foreach (var candidate in candidates)
            {
                if (!File.Exists(candidate.Path) || IsKnown(candidate, existing, expand) ||
                    database.ImportExclusions[ImportExclusionItem.GetId(CandidateId(candidate), Guid.Empty)] != null)
                    continue;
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
