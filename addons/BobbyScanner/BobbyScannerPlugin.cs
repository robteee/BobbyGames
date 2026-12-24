using BobbyGames;
using Playnite.SDK;
using Playnite.SDK.Events;
using Playnite.SDK.Models;
using Playnite.SDK.Plugins;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace BobbyGames.ScannerAddon
{
    public sealed class BobbyScannerPlugin : GenericPlugin
    {
        private static readonly ILogger Logger = LogManager.GetLogger();
        private int busy;
        private volatile bool closing;
        public override Guid Id { get; } = new Guid("88ae6988-76e8-4a52-a7e5-ad8d3e7deb21");
        public BobbyScannerPlugin(IPlayniteAPI api) : base(api)
        {
            Properties = new GenericPluginProperties { HasSettings = false };
        }

        public override void OnApplicationStarted(OnApplicationStartedEventArgs args)
        {
            // Only brand the isolated BobbyGames installation, not a regular Playnite instance.
            if (!File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "BobbyGames.install"))) return;
            try
            {
                var app = Application.Current;
                app?.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (app.MainWindow != null) app.MainWindow.Title = "BobbyGames";
                }));
            }
            catch (Exception ex) { Logger.Error(ex, "Could not set BobbyGames window title."); }
        }

        private string IgnoredFile => Path.Combine(GetPluginUserDataPath(), "ignored.txt");
        private HashSet<string> ReadIgnored() => new HashSet<string>(File.Exists(IgnoredFile) ? File.ReadAllLines(IgnoredFile) : new string[0], StringComparer.OrdinalIgnoreCase);
        private string RootFile => Path.Combine(GetPluginUserDataPath(), "roots.txt");
        private string[] ReadRoots() => File.Exists(RootFile)
            ? File.ReadAllLines(RootFile).Select(s => s.Trim()).Where(s => s.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray()
            : new string[0];
        private string Expand(Game game, string value) => string.IsNullOrEmpty(value) ? value : PlayniteApi.ExpandGameVariables(game, value);
        private void Notice(string text) => PlayniteApi.Dialogs.ShowMessage(text, "BobbyGames");
        private MainMenuItem Entry(string description, Action action) => new MainMenuItem
        {
            MenuSection = "@BobbyGames", Description = description, Action = _ => action()
        };

        public override IEnumerable<MainMenuItem> GetMainMenuItems(GetMainMenuItemsArgs args)
        {
            yield return Entry("Smart scan a game folder…", () => ScanOne(false));
            yield return Entry("Add an automatic scan folder…", () => ScanOne(true));
            yield return Entry("Refresh watched folders now", () => Refresh(true));
            yield return Entry("View watched folders", () => Notice(string.Join(Environment.NewLine, ReadRoots().DefaultIfEmpty("No folders configured."))));
            yield return Entry("Clear watched folders (keep games)", () =>
            {
                if (PlayniteApi.Dialogs.ShowMessage("Stop automatic scanning of all configured roots? Existing games and playtime are kept.",
                    "BobbyGames", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                    File.WriteAllLines(RootFile, new string[0]);
            });
        }

        private void ScanOne(bool watch)
        {
            if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) { Notice("A scan is already running."); return; }
            try
            {
                var root = PlayniteApi.Dialogs.SelectFolder();
                if (string.IsNullOrWhiteSpace(root)) return;
                root = Path.GetFullPath(root);
                if (string.Equals(root.TrimEnd(Path.DirectorySeparatorChar), Path.GetPathRoot(root).TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase))
                { Notice("Choose a specific game folder, not an entire drive."); return; }
                SmartScanResult result = null;
                var operation = PlayniteApi.Dialogs.ActivateGlobalProgress(args =>
                    result = SmartGameScanner.Scan(root, args.CancelToken), new GlobalProgressOptions("Scanning game folders…", true));
                if (operation.Canceled || operation.Error != null || result == null) return;
                var existing = PlayniteApi.Database.Games.ToList();
                var candidates = result.Candidates.Where(c => !LibrarySync.IsKnown(c, existing, Expand)).OrderBy(c => c.Name).ToList();
                var selected = Review(candidates, result);
                if (selected == null) return;
                List<Game> added;
                using (PlayniteApi.Database.BufferedUpdate())
                    added = LibrarySync.AddCandidates(PlayniteApi.Database, selected, Expand);
                if (watch && result.Complete &&
                    PlayniteApi.Dialogs.ShowMessage("Automatically import high-confidence new games from this folder on future library updates? Existing records are never deleted.",
                        "BobbyGames", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                {
                    var roots = ReadRoots().Concat(new[] {root}).Distinct(StringComparer.OrdinalIgnoreCase);
                    var ignored = ReadIgnored();
                    foreach (var candidate in candidates)
                    {
                        var id = LibrarySync.CandidateId(candidate);
                        if (selected.Contains(candidate)) ignored.Remove(id);
                        else if (candidate.Recommended) ignored.Add(id);
                    }
                    File.WriteAllLines(IgnoredFile, ignored);
                    File.WriteAllLines(RootFile, roots);
                }
                Notice($"{added.Count} game(s) added. Existing games and playtime were preserved.");
            }
            catch (OperationCanceledException) { }
            catch (Exception ex) { Logger.Error(ex, "BobbyGames scan failed."); Notice("Scan failed: " + ex.Message); }
            finally { Interlocked.Exchange(ref busy, 0); }
        }

        private List<SmartGameCandidate> Review(List<SmartGameCandidate> candidates, SmartScanResult result)
        {
            var window = PlayniteApi.Dialogs.CreateWindow(new WindowCreationOptions());
            window.Title = "BobbyGames • Smart scan";
            window.Width = 850; window.Height = 620;
            window.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            window.Owner = PlayniteApi.Dialogs.GetCurrentAppWindow();
            var panel = new DockPanel { Margin = new Thickness(18) };
            var summary = new TextBlock { Text = $"{candidates.Count} new candidates from {result.ExecutablesConsidered} eligible executables. Recommended games are checked; review uncertain titles before adding." +
                (!result.Complete ? " Some locations could not be accessed." : ""), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0,0,0,14) };
            DockPanel.SetDock(summary, Dock.Top); panel.Children.Add(summary);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0,14,0,0) };
            var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 100, Padding = new Thickness(12,8,12,8), Margin = new Thickness(0,0,8,0) };
            var add = new Button { Content = "Add checked games", IsDefault = true, MinWidth = 150, Padding = new Thickness(12,8,12,8) };
            add.Click += (_, __) => window.DialogResult = true;
            buttons.Children.Add(cancel); buttons.Children.Add(add);
            DockPanel.SetDock(buttons, Dock.Bottom); panel.Children.Add(buttons);
            var list = new StackPanel();
            var boxes = new List<KeyValuePair<SmartGameCandidate, CheckBox>>();
            foreach (var candidate in candidates)
            {
                var details = new StackPanel();
                details.Children.Add(new TextBlock { Text = candidate.Name + "  ·  " + candidate.Confidence, FontWeight = FontWeights.SemiBold });
                details.Children.Add(new TextBlock { Text = candidate.Path, TextWrapping = TextWrapping.Wrap, FontSize = 12, Opacity = .75 });
                var box = new CheckBox { IsChecked = candidate.Recommended, Content = details, Margin = new Thickness(0,4,0,12), VerticalContentAlignment = VerticalAlignment.Center };
                boxes.Add(new KeyValuePair<SmartGameCandidate, CheckBox>(candidate, box));
                list.Children.Add(box);
            }
            if (candidates.Count == 0) list.Children.Add(new TextBlock {Text = "No new games found."});
            panel.Children.Add(new ScrollViewer { Content = list, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            window.Content = panel;
            return window.ShowDialog() == true ? boxes.Where(b => b.Value.IsChecked == true).Select(b => b.Key).ToList() : null;
        }

        public override void OnLibraryUpdated(OnLibraryUpdatedEventArgs args) { Refresh(false); }
        public override void OnApplicationStopped(OnApplicationStoppedEventArgs args) { closing = true; }

        private async void Refresh(bool interactive)
        {
            if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) return;
            try
            {
                var roots = ReadRoots();
                if (roots.Length == 0) { if (interactive) Notice("Add an automatic scan folder first."); return; }
                var results = await Task.Run(() => roots.Select(root => new KeyValuePair<string, SmartScanResult>(root, SmartGameScanner.Scan(root, CancellationToken.None))).ToList());
                if (closing || !PlayniteApi.Database.IsOpen) return;
                int added = 0, updated = 0, review = 0, incomplete = 0;
                var ignored = ReadIgnored();
                var activeRoots = new HashSet<string>(ReadRoots(), StringComparer.OrdinalIgnoreCase);
                using (PlayniteApi.Database.BufferedUpdate())
                {
                    foreach (var pair in results)
                    {
                        if (!activeRoots.Contains(pair.Key)) continue;
                        if (!pair.Value.Complete) incomplete++;
                        review += pair.Value.Candidates.Count(c => !c.Recommended && !LibrarySync.IsKnown(c, PlayniteApi.Database.Games, Expand));
                        // Import only completed scans to avoid ambiguous partial state.
                        if (!pair.Value.Complete) continue;
                        added += LibrarySync.AddCandidates(PlayniteApi.Database, pair.Value.Candidates.Where(c => c.Recommended && !ignored.Contains(LibrarySync.CandidateId(c))), Expand).Count;
                        updated += LibrarySync.Reconcile(PlayniteApi.Database, pair.Key, pair.Value, Expand);
                    }
                }
                var info = $"{added} added, {updated} install states updated, {review} uncertain candidates, {incomplete} unavailable or incomplete folders.";
                if (interactive) Notice(info);
                else if (added + updated > 0) PlayniteApi.Notifications.Add("BobbyGamesScan", info, NotificationType.Info);
            }
            catch (Exception ex) { Logger.Error(ex, "BobbyGames refresh failed."); if (interactive) Notice("Refresh failed: " + ex.Message); }
            finally { Interlocked.Exchange(ref busy, 0); }
        }
    }
}
