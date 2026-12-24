using BobbyGames.Setup;
using BobbyGames;
using System.Threading;
var root = Path.Combine(Path.GetTempPath(), "bobby-test-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(root);
int assertions = 0;
void Assert(bool condition, string message)
{
    if (!condition) throw new Exception(message);
    assertions++;
    Console.WriteLine("PASS " + message);
}
void Exe(string relative)
{
    var p = Path.Combine(root, relative);
    Directory.CreateDirectory(Path.GetDirectoryName(p)!);
    File.WriteAllBytes(p, new byte[1024 * 1024]);
}
try
{
    Exe("Cyberpunk 2077/bin/x64/Cyberpunk2077.exe");
    Exe("Cyberpunk 2077/content/base.archive");
    Exe("Cyberpunk 2077/bin/x64/CrashReporter.exe");
    Exe("Cyberpunk 2077/_CommonRedist/setup.exe");
    Exe("Control/Control.exe");
    Exe("Control/content/base.pak");
    Exe("Control/Control_DX12.exe");
    Exe("Control/engine/tools/ShaderCompileWorker.exe");
    Exe("Space Odyssey/Binaries/Win64/SpaceOdyssey-Win64-Shipping.exe");
    Exe("Space Odyssey/Binaries/Win64/CrashReportClient.exe");
    Exe("Ambiguous/Alpha.exe");
    Exe("Ambiguous/Beta.exe");
    Exe("Ambiguous/content/game.pak");
    Exe("Ordinary App/OrdinaryApp.exe");
    Exe("Discord/Discord.exe");
    Exe("Collection/Racing Game/RacingGame.exe");
    Exe("Collection/Racing Game/UnityPlayer.dll");
    Exe("Collection/Adventure Game/AdventureGame.exe");
    Exe("Collection/Adventure Game/AdventureGame_Data/sharedassets0.assets");
    Exe("Only Tools/tools/Editor.exe");
    Exe("Only Tools/Uninstall.exe");
    Exe("_CommonRedist/VC_redist.x64.exe");
    Exe("LooseGame.exe");
    var r = SmartGameScanner.Scan(root, CancellationToken.None);
    Assert(r.Complete, "scan completed");
    Assert(r.Candidates.Count == 8, "one candidate per game folder, nested collection, review-only ordinary executable and loose executable");
    Assert(r.Candidates.Single(c => c.Name == "Cyberpunk 2077").Recommended, "nested named executable recommended");
    Assert(r.Candidates.Single(c => c.Name == "Control").Path.EndsWith("Control.exe"), "main executable ranks above DX alternative");
    Assert(r.Candidates.Single(c => c.Name == "Space Odyssey").Recommended, "Unreal shipping executable recommended");
    Assert(!r.Candidates.Single(c => c.Name == "Ambiguous").Recommended, "ties stay unselected");
    Assert(!r.Candidates.Single(c => c.Name == "Ordinary App").Recommended, "matching ordinary application is never automatically imported");
    Assert(!r.Candidates.Any(c=>c.Name == "Discord"), "known non-game utility excluded");
    Assert(r.Candidates.Single(c=>c.Name=="Racing Game").Recommended && r.Candidates.Single(c=>c.Name=="Adventure Game").Recommended, "nested collection discovered separately");
    Assert(r.Candidates.Single(c=>c.Name=="Control").Alternatives.Count==1, "DX alternate grouped");
    Assert(!r.Candidates.Single(c => c.Name == "LooseGame").Recommended, "loose executables need review");
    Assert(!r.Candidates.Any(c => SmartGameScanner.IsExcluded(c.Path)), "helper names excluded");
    Assert(!r.Candidates.Any(c => c.Path.Contains("Only Tools")), "tool-only folder excluded");
    Assert(SmartGameScanner.Scan(Path.Combine(root,"Control"), CancellationToken.None).Candidates.Count == 1, "single game root supported");
    Assert(SmartGameScanner.Scan(Path.Combine(root,"Space Odyssey"), CancellationToken.None).Candidates.Count == 1, "nested single-game root supported");
    Assert(!SmartGameScanner.Scan(Path.Combine(root,"offline"), CancellationToken.None).Complete, "missing root cannot trigger removals");
    Assert(!SmartGameScanner.IsInside(Path.Combine(root,"Control2"), Path.Combine(root,"Control")), "path prefix boundary");
    Assert(SmartGameScanner.IsInside(Path.Combine(root,"Control","Control.exe"), Path.Combine(root,"Control")), "path descendant recognized");
    Assert(SmartGameScanner.IsExcluded("UnityCrashHandler64.exe"), "Unity crash handler excluded");
    Assert(!SmartGameScanner.IsExcluded("SetupAndPunch.exe"), "legitimate title not rejected simply for starting with setup");
    var downloads=Path.Combine(root,"Downloads");
    Exe("Downloads/Example Game [Repack]/setup.exe"); Exe("Downloads/Example Game [Repack]/data.bin");
    Exe("Downloads/Reference Game.torrent");
    var dr=SmartGameScanner.ScanDownloads(downloads,CancellationToken.None);
    Assert(dr.Candidates.Count==2 && dr.Candidates.All(c=>!c.Recommended), "downloads and torrent references never auto-import");
    Assert(dr.Candidates.Any(c=>c.Kind==DiscoveryKind.Download && c.Name=="Example Game"), "repack marked download not installed");
    Assert(dr.Candidates.Any(c=>c.Kind==DiscoveryKind.TorrentReference), "torrent reference distinguished");
    Assert(!SmartGameScanner.Scan(root,CancellationToken.None).Candidates.Any(c=>c.Path.Contains("Downloads")), "installed scan excludes download folder");
    Exe("Downloads/Repacks/Sample Game/setup.exe");
    Exe("Downloads/Repacks/Sample Game/data.bin");
    Exe("Downloads/Large Game.part01.rar");
    Exe("Downloads/Large Game.part02.rar");
    var grouped=SmartGameScanner.ScanDownloads(downloads,CancellationToken.None);
    Assert(grouped.Candidates.Any(c=>c.Name=="Sample Game"),"download scan traverses nested repack grouping");
    Assert(grouped.Candidates.Count(c=>c.Name=="Large Game")==1,"multipart archives grouped");
    Exe("Strange/SomeToolHelper.exe");
    Exe("Strange/SomeTool.exe");
    Assert(!SmartGameScanner.Scan(root,CancellationToken.None).Candidates.Any(c=>c.Name=="Strange"),"unrelated helper binaries without game evidence omitted");
    Assert(!SmartGameScanner.Scan(Path.GetPathRoot(root)!,CancellationToken.None).Complete,"drive root rejected");
    using var cancelled = new CancellationTokenSource();
    cancelled.Cancel();
    try { SmartGameScanner.Scan(root, cancelled.Token); throw new Exception("cancellation ignored"); }
    catch (OperationCanceledException) { assertions++; Console.WriteLine("PASS cancellation honored"); }
    var categories=new[]{@"C:\Users\Rob\Desktop\Completed",@"C:\Users\Rob\Desktop\In Progress",@"C:\Users\Rob\Desktop\Upcoming"};
    var selected=InstallOptions.MergeFolders(categories[0]+"\r\n ",categories);
    Assert(selected.SequenceEqual(categories),"multi-folder selection appends all three categories without duplicates");
    Assert(InstallOptions.MergeFolders(" \n"+categories[0],new[]{categories[0].ToLowerInvariant()}).Length==1,"folder merge trims and deduplicates case-insensitively");
    var plan=new InstallOptions{Mode=InstallMode.New,LibraryMode=LibraryMode.Fresh,Root=@"D:\BobbyGames",Data=@"C:\Users\Rob\AppData\Local\Rob Holdings\BobbyGames Data Instances\new",PreviousRoot=@"C:\BobbyGames",DesktopShortcut=false,StartShortcuts=true,ImportLibrary="",Sources=selected.Select(x=>"S|"+x).ToArray()};
    var summary=plan.Describe();
    Assert(summary.Contains("Start fresh — empty library")&&!summary.Contains("Keep existing BobbyGames library"),"fresh review never claims library retained");
    Assert(summary.Contains("Previous installation and data will be left in place")&&summary.Contains(@"C:\BobbyGames")&&summary.Contains(@"D:\BobbyGames"),"new destination and preservation of old installation disclosed");
    Assert(categories.All(x=>summary.Contains(x))&&summary.Contains("Game shortcut folders (3)"),"review lists all selected folders by name and count");
    Assert(summary.Contains("Desktop shortcut: No")&&summary.Contains("Start menu shortcuts: Yes"),"review reflects shortcut selections");
    plan.LibraryMode=LibraryMode.Copy;plan.ImportLibrary=@"C:\Playnite\library";summary=plan.Describe();
    Assert(summary.Contains("Copy selected library")&&summary.Contains(plan.ImportLibrary)&&!summary.Contains("Start fresh"),"copy review gives exact source, not fresh or retain");
    plan.Mode=InstallMode.Upgrade;plan.LibraryMode=LibraryMode.Keep;plan.Root=plan.PreviousRoot;plan.ImportLibrary="";summary=plan.Describe();
    Assert(summary.Contains("UPGRADE EXISTING INSTALLATION")&&summary.Contains("Keep existing BobbyGames library")&&!summary.Contains("Previous installation and data will be left in place"),"upgrade review accurately describes retention");
    plan.ValidateSelection();
    Assert(true,"explicit keep selection is valid for upgrade");
    void InvalidPlan(InstallMode mode,LibraryMode library,string import,string name)
    {
        plan.Mode=mode;plan.LibraryMode=library;plan.ImportLibrary=import;
        try{plan.ValidateSelection();throw new Exception("Invalid plan accepted: "+name);}catch(InvalidOperationException){Assert(true,name);}
    }
    InvalidPlan(InstallMode.Unselected,LibraryMode.Fresh,"","detected install does not choose an upgrade implicitly");
    plan.Mode=InstallMode.Upgrade;plan.LibraryMode=LibraryMode.Copy;plan.ImportLibrary=@"C:\Playnite\library";plan.PreviousData=@"C:\OriginalData";plan.Data=@"C:\NewData";
    plan.ValidateSelection();
    Assert(plan.Describe().Contains("previous BobbyGames data will be retained")&&plan.Describe().Contains(plan.PreviousData)&&plan.Describe().Contains(plan.ImportLibrary),"upgrade can copy another populated library and review retains previous data");
    plan.LibraryMode=LibraryMode.Fresh;plan.ImportLibrary="";
    plan.ValidateSelection();
    Assert(plan.Describe().Contains("Start fresh")&&plan.Describe().Contains(plan.PreviousData),"upgrade can start fresh only in separate data");
    InvalidPlan(InstallMode.Upgrade,LibraryMode.Copy,"","upgrade copy requires explicit source");
    InvalidPlan(InstallMode.New,LibraryMode.Keep,"","new installation cannot silently retain existing data");
    InvalidPlan(InstallMode.New,LibraryMode.Copy,"","copy mode requires explicit library source");
    InvalidPlan(InstallMode.New,LibraryMode.Fresh,@"C:\Playnite\library","fresh mode cannot silently import a source");
    var profile=Path.Combine(root,"Playnite profile");
    var library=Path.Combine(profile,"library");
    Directory.CreateDirectory(Path.Combine(library,"games"));
    Directory.CreateDirectory(Path.Combine(library,"files","artwork"));
    Directory.CreateDirectory(Path.Combine(library,"categories"));
    File.WriteAllText(Path.Combine(library,"database.json"),"{\"Version\":7}");
    File.WriteAllText(Path.Combine(library,"games","mock.json"),"{\"Name\":\"Mock game\",\"Playtime\":3600}");
    File.WriteAllText(Path.Combine(library,"categories","category.json"),"{\"Name\":\"Completed\"}");
    File.WriteAllBytes(Path.Combine(library,"files","artwork","cover.png"),new byte[]{1,2,3,4});
    string DetectFixture(string path)=>Path.Combine(path,"library");
    Assert(LibraryMigration.Resolve(library,DetectFixture)==library,"populated library directory accepted directly");
    Assert(LibraryMigration.Resolve(profile,DetectFixture)==library,"populated profile parent resolves to actual database");
    var empty=Path.Combine(root,"Empty");Directory.CreateDirectory(empty);
    try{LibraryMigration.Resolve(empty,DetectFixture);throw new Exception("empty source accepted");}
    catch(IOException ex){Assert(ex.Message.Contains("Source library")&&ex.Message.Contains(empty),"invalid source error names field and path");}
    var clone=Path.Combine(root,"Copy");
    LibraryMigration.CopyTree(library,clone);
    foreach(var file in Directory.GetFiles(library,"*",SearchOption.AllDirectories))
        Assert(File.ReadAllBytes(file).SequenceEqual(File.ReadAllBytes(Path.Combine(clone,Path.GetRelativePath(library,file)))),"copy preserves "+Path.GetRelativePath(library,file));
    File.WriteAllText(Path.Combine(clone,"games","mock.json"),"changed copy");
    Assert(File.ReadAllText(Path.Combine(library,"games","mock.json")).Contains("3600"),"editing imported record never modifies source");
    try{LibraryMigration.CopyTree(library,clone);throw new Exception("overwrite accepted");}
    catch(IOException){Assert(File.ReadAllText(Path.Combine(clone,"games","mock.json"))=="changed copy","existing copy destination never overwritten");}
    Assert(LibraryMigration.AvailableSibling(empty)==empty,"empty destination allowed");
    Assert(LibraryMigration.AvailableSibling(profile)==profile+"-New","occupied default suggests separate new folder");
    Console.WriteLine($"{assertions} assertions passed.");
}
finally { Directory.Delete(root, true); }
