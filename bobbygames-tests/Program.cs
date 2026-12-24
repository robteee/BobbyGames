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
    Exe("Cyberpunk 2077/bin/x64/CrashReporter.exe");
    Exe("Cyberpunk 2077/_CommonRedist/setup.exe");
    Exe("Control/Control.exe");
    Exe("Control/Control_DX12.exe");
    Exe("Control/engine/tools/ShaderCompileWorker.exe");
    Exe("Space Odyssey/Binaries/Win64/SpaceOdyssey-Win64-Shipping.exe");
    Exe("Space Odyssey/Binaries/Win64/CrashReportClient.exe");
    Exe("Ambiguous/Alpha.exe");
    Exe("Ambiguous/Beta.exe");
    Exe("Only Tools/tools/Editor.exe");
    Exe("Only Tools/Uninstall.exe");
    Exe("_CommonRedist/VC_redist.x64.exe");
    Exe("LooseGame.exe");
    var r = SmartGameScanner.Scan(root, CancellationToken.None);
    Assert(r.Complete, "scan completed");
    Assert(r.Candidates.Count == 5, "one candidate per game folder plus loose executable");
    Assert(r.Candidates.Single(c => c.Name == "Cyberpunk 2077").Recommended, "nested named executable recommended");
    Assert(r.Candidates.Single(c => c.Name == "Control").Path.EndsWith("Control.exe"), "main executable ranks above DX alternative");
    Assert(r.Candidates.Single(c => c.Name == "Space Odyssey").Recommended, "Unreal shipping executable recommended");
    Assert(!r.Candidates.Single(c => c.Name == "Ambiguous").Recommended, "ties stay unselected");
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
    using var cancelled = new CancellationTokenSource();
    cancelled.Cancel();
    try { SmartGameScanner.Scan(root, cancelled.Token); throw new Exception("cancellation ignored"); }
    catch (OperationCanceledException) { assertions++; Console.WriteLine("PASS cancellation honored"); }
    Console.WriteLine($"{assertions} assertions passed.");
}
finally { Directory.Delete(root, true); }
