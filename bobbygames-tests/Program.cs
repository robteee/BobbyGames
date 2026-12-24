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
    Console.WriteLine($"{assertions} assertions passed.");
}
finally { Directory.Delete(root, true); }
