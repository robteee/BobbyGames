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
using System.Windows.Automation;
using System.Windows.Data;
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
                    if(PlayniteApi.ApplicationInfo.Mode==ApplicationMode.Desktop)
                        EventManager.RegisterClassHandler(typeof(Window),FrameworkElement.LoadedEvent,new RoutedEventHandler(ReplaceNativeScanner));
                    if (PlayniteApi.ApplicationInfo.Mode == ApplicationMode.Desktop &&
                        File.Exists(SourcesFile) && !File.Exists(FirstReviewFile))
                    {
                        File.WriteAllText(FirstReviewFile, "Initial review offered");
                        if (PlayniteApi.Dialogs.ShowMessage("Your BobbyGames discovery sources are configured. Review your detected games and downloads now?", "BobbyGames", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                            Refresh(true);
                    }
                }));
            }
            catch (Exception ex) { Logger.Error(ex, "Could not set BobbyGames window title."); }
        }

        // The portable 10.67 engine exposes a legacy Add Game scanner. Redirect its two known
        // buttons only in the isolated BobbyGames installation; leave manual Browse unchanged.
        // This uses the pinned engine's actual automation ID and named controls, not global reflection.
        private void ReplaceNativeScanner(object sender,RoutedEventArgs e)
        {
            try
            {
                if(!(sender is Window window)||!ReferenceEquals(e.OriginalSource,window)||
                    AutomationProperties.GetAutomationId(window)!="WindowInstalledGames")return;
                var scan=window.FindName("ButtonScan") as Button;
                var detect=window.FindName("ButtonDetectInstalled") as Button;
                if(scan!=null && !Equals(scan.Content,"Smart scan games…"))
                {
                    BindingOperations.ClearBinding(scan,Button.CommandProperty);
                    scan.Command=null;scan.Content="Smart scan games…";
                    scan.Click+=(_,__)=>{window.Close();Application.Current.Dispatcher.BeginInvoke(new Action(()=>ScanOne(false)));};
                }
                if(detect!=null && !Equals(detect.Content,"Configure game sources…"))
                {
                    BindingOperations.ClearBinding(detect,Button.CommandProperty);
                    detect.Command=null;detect.Content="Configure game sources…";
                    detect.ToolTip="Generic Windows installed-program detection is disabled in BobbyGames.";
                    detect.Click+=(_,__)=>{window.Close();Application.Current.Dispatcher.BeginInvoke(new Action(ConfigureSources));};
                }
            }
            catch(Exception ex){Logger.Error(ex,"Could not redirect optional legacy scanner UI. Use Extensions > BobbyGames.");}
        }

        private string IgnoredFile => Path.Combine(GetPluginUserDataPath(), "ignored.txt");
        private HashSet<string> ReadIgnored() => new HashSet<string>(File.Exists(IgnoredFile) ? File.ReadAllLines(IgnoredFile) : new string[0], StringComparer.OrdinalIgnoreCase);
        private string RootFile => Path.Combine(GetPluginUserDataPath(), "roots.txt");
        private string SourcesFile => Path.Combine(PlayniteApi.Paths.ConfigurationPath, "BobbyGames.sources");
        private string FirstReviewFile => Path.Combine(GetPluginUserDataPath(), "first-review-v03.txt");
        private IEnumerable<KeyValuePair<string,string>> ReadSources()
        {
            if (File.Exists(SourcesFile))
                foreach(var line in File.ReadAllLines(SourcesFile))
                {
                    var parts=line.Split(new[]{'|'},2);
                    if(parts.Length==2 && new[]{"I","D","S"}.Contains(parts[0]) && Path.IsPathRooted(parts[1]) && !IsDriveRoot(parts[1]))
                        yield return new KeyValuePair<string,string>(parts[0],parts[1]);
                }
            if(File.Exists(RootFile))
                foreach(var line in File.ReadAllLines(RootFile).Where(p=>Path.IsPathRooted(p)&&!IsDriveRoot(p)))
                    yield return new KeyValuePair<string,string>("I",line);
        }
        private static bool IsDriveRoot(string p) => string.Equals(p.TrimEnd(Path.DirectorySeparatorChar),Path.GetPathRoot(p).TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase);
        private string[] SourceRoots(string kind) => ReadSources().Where(p=>p.Key==kind).Select(p=>p.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        private string[] ReadRoots() => SourceRoots("I");
        private string Expand(Game game, string value) => string.IsNullOrEmpty(value) ? value : PlayniteApi.ExpandGameVariables(game, value);
        private void Notice(string text) => PlayniteApi.Dialogs.ShowMessage(text, "BobbyGames");
        private MainMenuItem Entry(string description, Action action) => new MainMenuItem
        {
            MenuSection = "@BobbyGames", Description = description, Action = _ => action()
        };

        public override IEnumerable<MainMenuItem> GetMainMenuItems(GetMainMenuItemsArgs args)
        {
            yield return Entry("Configure discovery sources…", ConfigureSources);
            yield return Entry("Review detected games and downloads…", () => Refresh(true));
            yield return Entry("Smart scan a game folder…", () => ScanOne(false));
            yield return Entry("Add an automatic scan folder…", () => ScanOne(true));
            yield return Entry("Refresh watched folders now", () => Refresh(true));
            yield return Entry("View watched sources", () => Notice(string.Join(Environment.NewLine, ReadSources().Select(x=>x.Key+": "+x.Value).DefaultIfEmpty("No folders configured."))));
            yield return Entry("Clear watched folders (keep games)", () =>
            {
                if (PlayniteApi.Dialogs.ShowMessage("Stop automatic scanning of all configured roots? Existing games and playtime are kept.",
                    "BobbyGames", MessageBoxButton.YesNo) == MessageBoxResult.Yes)
                {
                    File.WriteAllLines(RootFile, new string[0]);
                    File.WriteAllLines(SourcesFile, new string[0]);
                }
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
                    added = LibrarySync.AddCandidates(PlayniteApi.Database, selected, Expand, true);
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
            var summary = new TextBlock { Text = $"{candidates.Count} candidates • {result.Excluded} helpers excluded • {result.LowConfidence} low-confidence binaries omitted. Only game-evidenced, non-ambiguous recommendations are checked." +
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
                var relink = LibrarySync.FindRelink(candidate,PlayniteApi.Database.Games,Expand);
                var possibleDuplicate=PlayniteApi.Database.Games.Any(g=>SmartGameScanner.Normalize(g.Name)==SmartGameScanner.Normalize(candidate.Name)) ||
                    candidates.Count(c=>SmartGameScanner.Normalize(c.Name)==SmartGameScanner.Normalize(candidate.Name))>1;
                details.Children.Add(new TextBlock { Text = candidate.Name + "  ·  " + candidate.Kind + "  ·  " + (relink!=null ? "Possible move/reinstall: confirm to keep existing record" : possibleDuplicate ? "Possible duplicate title; review" : candidate.Confidence), FontWeight = FontWeights.SemiBold, TextWrapping=TextWrapping.Wrap });
                details.Children.Add(new TextBlock{Text=candidate.Evidence+(candidate.Alternatives.Count>0 ? $" • {candidate.Alternatives.Count} alternate executable(s) grouped" : ""), FontSize=12, TextWrapping=TextWrapping.Wrap});
                details.Children.Add(new TextBlock { Text = candidate.Path, TextWrapping = TextWrapping.Wrap, FontSize = 12, Opacity = .75 });
                var box = new CheckBox { IsChecked = candidate.Recommended && relink==null && !possibleDuplicate, Content = details, Margin = new Thickness(0,4,0,12), VerticalContentAlignment = VerticalAlignment.Center };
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

        private void ConfigureSources()
        {
            var window=PlayniteApi.Dialogs.CreateWindow(new WindowCreationOptions());
            window.Title="BobbyGames • Discovery sources"; window.Width=760; window.Height=620;
            window.WindowStartupLocation=WindowStartupLocation.CenterOwner; window.Owner=PlayniteApi.Dialogs.GetCurrentAppWindow();
            var panel=new DockPanel{Margin=new Thickness(18)};
            var buttons=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right,Margin=new Thickness(0,12,0,0)};
            var cancel=new Button{Content="Cancel",IsCancel=true,Padding=new Thickness(15,8,15,8),Margin=new Thickness(0,0,8,0)};
            var save=new Button{Content="Save sources",IsDefault=true,Padding=new Thickness(15,8,15,8)};
            save.Click+=(_,__)=>window.DialogResult=true; buttons.Children.Add(cancel);buttons.Children.Add(save);
            DockPanel.SetDock(buttons,Dock.Bottom);panel.Children.Add(buttons);
            var stack=new StackPanel();
            var boxes=new Dictionary<string,TextBox>();
            foreach(var item in new[]{new[]{"I","Installed game folders"},new[]{"D","Torrent download / repack folders (review only)"},new[]{"S","Desktop shortcut collections"}})
            {
                stack.Children.Add(new TextBlock{Text=item[1],FontWeight=FontWeights.SemiBold,Margin=new Thickness(0,10,0,4)});
                var box=new TextBox{Text=string.Join(Environment.NewLine,SourceRoots(item[0])),AcceptsReturn=true,Height=95,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
                boxes[item[0]]=box;stack.Children.Add(box);
                var add=new Button{Content="Browse and add folder",HorizontalAlignment=HorizontalAlignment.Left,Margin=new Thickness(0,4,0,8)};
                add.Click+=(_,__)=>{ var path=PlayniteApi.Dialogs.SelectFolder(); if(!string.IsNullOrWhiteSpace(path))box.AppendText((box.Text.Length>0?Environment.NewLine:"")+path);};
                stack.Children.Add(add);
            }
            stack.Children.Add(new TextBlock{Text="Store integrations, emulators and ROM scanning are configured through Playnite's existing Add-ons and Library menus. Avoid scanning entire drives or general installed programs.",TextWrapping=TextWrapping.Wrap});
            panel.Children.Add(new ScrollViewer{Content=stack,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
            window.Content=panel;
            if(window.ShowDialog()!=true)return;
            try
            {
                var lines=new List<string>();
                foreach(var pair in boxes)
                    foreach(var value in pair.Value.Text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(p=>p.Trim()).Where(p=>p.Length>0).Distinct(StringComparer.OrdinalIgnoreCase))
                    {
                        if(!Path.IsPathRooted(value)||IsDriveRoot(value)||value.Contains("|"))throw new ArgumentException("Choose individual absolute game folders, not whole drives: "+value);
                        lines.Add(pair.Key+"|"+Path.GetFullPath(value));
                    }
                File.WriteAllLines(SourcesFile,lines);
                File.WriteAllLines(RootFile,new string[0]);
                Refresh(true);
            }
            catch(Exception ex){Notice("Sources were not saved: "+ex.Message);}
        }

        private int ApplyShortcutCategories(IEnumerable<SmartGameCandidate> candidates)
        {
            int updated=0;
            foreach(var candidate in candidates.Where(c=>c.Kind==DiscoveryKind.Shortcut&&!string.IsNullOrWhiteSpace(c.Category)))
            {
                var game=PlayniteApi.Database.Games.FirstOrDefault(g=>g.GameActions!=null && g.GameActions.Any(a=>a.Type==GameActionType.File &&
                    string.Equals(Expand(g,a.Path),candidate.Path,StringComparison.OrdinalIgnoreCase)));
                if(game==null)continue;
                var category=PlayniteApi.Database.Categories.FirstOrDefault(c=>string.Equals(c.Name,candidate.Category,StringComparison.OrdinalIgnoreCase));
                if(category==null){category=new Category(candidate.Category);PlayniteApi.Database.Categories.Add(category);}
                if(game.CategoryIds==null)game.CategoryIds=new List<Guid>();
                if(!game.CategoryIds.Contains(category.Id)){game.CategoryIds.Add(category.Id);PlayniteApi.Database.Games.Update(game);updated++;}
            }
            return updated;
        }

        private async void Refresh(bool interactive)
        {
            if (Interlocked.CompareExchange(ref busy, 1, 0) != 0) { if(interactive)Notice("A scan is already running."); return; }
            try
            {
                var sources = ReadSources().GroupBy(x=>x.Key+"|"+x.Value,StringComparer.OrdinalIgnoreCase).Select(g=>g.First()).ToList();
                if (sources.Count == 0) { if (interactive) Notice("Configure discovery sources first."); return; }
                var results = await Task.Run(() => sources.Select(source=>new KeyValuePair<KeyValuePair<string,string>,SmartScanResult>(source,
                    source.Key=="D"?SmartGameScanner.ScanDownloads(source.Value,CancellationToken.None):
                    source.Key=="S"?ShortcutReader.Scan(source.Value,CancellationToken.None):SmartGameScanner.Scan(source.Value,CancellationToken.None))).ToList());
                if (closing || !PlayniteApi.Database.IsOpen) return;
                var aggregate=new SmartScanResult();
                foreach(var pair in results)
                {
                    aggregate.Complete &= pair.Value.Complete;
                    aggregate.ExecutablesConsidered += pair.Value.ExecutablesConsidered;
                    aggregate.Excluded += pair.Value.Excluded;
                    aggregate.LowConfidence += pair.Value.LowConfidence;
                    if(pair.Value.Complete)aggregate.Candidates.AddRange(pair.Value.Candidates);
                }
                var existing=PlayniteApi.Database.Games.ToList();
                var ignored=ReadIgnored();
                var candidates=aggregate.Candidates.Where(c=>!LibrarySync.IsKnown(c,existing,Expand) && (!ignored.Contains(LibrarySync.CandidateId(c))||interactive))
                    .GroupBy(c=>c.Path+"|"+c.Kind,StringComparer.OrdinalIgnoreCase).Select(g=>g.OrderByDescending(c=>c.Score).First()).OrderBy(c=>c.Name).ToList();
                // Prefer installed candidate if the same executable was found through a shortcut.
                candidates=candidates.Where(c=>c.Kind!=DiscoveryKind.Shortcut || !candidates.Any(i=>i.Kind==DiscoveryKind.Installed&&string.Equals(i.Path,c.Path,StringComparison.OrdinalIgnoreCase))).ToList();
                int added=0,updated=0;
                List<SmartGameCandidate> selected;
                if(interactive)
                {
                    selected=Review(candidates,aggregate);
                    if(selected==null)return;
                    foreach(var c in candidates.Where(c=>c.Recommended))
                        if(selected.Contains(c))ignored.Remove(LibrarySync.CandidateId(c));else ignored.Add(LibrarySync.CandidateId(c));
                    File.WriteAllLines(IgnoredFile,ignored);
                }
                else selected=candidates.Where(c=>c.Recommended && c.Kind==DiscoveryKind.Installed &&
                    LibrarySync.FindRelink(c,existing,Expand)==null && !existing.Any(g=>SmartGameScanner.Normalize(g.Name)==SmartGameScanner.Normalize(c.Name)) &&
                    candidates.Count(other=>SmartGameScanner.Normalize(other.Name)==SmartGameScanner.Normalize(c.Name))==1).ToList();
                using(PlayniteApi.Database.BufferedUpdate())
                {
                    added=LibrarySync.AddCandidates(PlayniteApi.Database,selected,Expand,interactive).Count;
                    updated+=ApplyShortcutCategories(aggregate.Candidates);
                    foreach(var pair in results.Where(x=>x.Key.Key=="I"&&ReadRoots().Contains(x.Key.Value,StringComparer.OrdinalIgnoreCase)))
                        updated+=LibrarySync.Reconcile(PlayniteApi.Database,pair.Key.Value,pair.Value,Expand);
                }
                var review=candidates.Count(c=>!selected.Contains(c));
                var info=$"{added} added/relinked, {updated} records updated, {review} candidates awaiting review, {aggregate.Excluded} helpers excluded, {aggregate.LowConfidence} weak matches omitted.";
                if(interactive)Notice(info);
                else if(added+updated+review>0)PlayniteApi.Notifications.Add("BobbyGamesScan",info+" Open Extensions > BobbyGames > Review detected games and downloads.",NotificationType.Info);
            }
            catch(Exception ex){Logger.Error(ex,"BobbyGames refresh failed.");if(interactive)Notice("Refresh failed: "+ex.Message);}
            finally{Interlocked.Exchange(ref busy,0);}
        }
    }
}
