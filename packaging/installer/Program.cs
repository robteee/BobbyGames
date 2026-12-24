using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace BobbyGames.Setup
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                if(args.Length==4 && args[0]=="--uninstall-worker")
                {
                    Installer.UninstallWorker(args[1],args[2]=="remove-data",int.Parse(args[3]));return;
                }
                var root=AppDomain.CurrentDomain.BaseDirectory;
                var installed=Installer.IsInstalled(root);
                if(installed && args.Length==1 && args[0]=="--uninstall") {Installer.BeginUninstall(root);return;}
                if(installed && (args.Length==0 || args.Length==1 && (args[0]=="--desktop"||args[0]=="--fullscreen")))
                {Installer.Launch(root,args.Length==1&&args[0]=="--fullscreen");return;}
                if(args.Length!=0)throw new InvalidOperationException("Open BobbyGames Setup without arguments.");
                using(var mutex=new Mutex(true,@"Local\RobHoldings.BobbyGames.Setup",out bool created))
                {
                    if(!created)throw new InvalidOperationException("BobbyGames Setup is already open.");
                    Application.Run(new SetupForm());
                }
            }
            catch(Exception ex){MessageBox.Show(ex.Message,"BobbyGames",MessageBoxButtons.OK,MessageBoxIcon.Error);}
        }
    }

    internal static class Installer
    {
        internal const string Version="0.3.2";
        internal const string ReleaseVersion="0.3.2-rc.1";
        internal const string Marker="BobbyGames.install";
        private const string DataLink="BobbyGames.data";
        private const string DataMarker="BobbyGames.data-owned";
        internal const string SourceFile="BobbyGames.sources";
        private const string RegistryPath=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\RobHoldings.BobbyGames";
        private const string EngineUrl="https://github.com/JosefNemec/Playnite/releases/download/10.67/10.67.7z";
        private const string EngineSha="D92495A3AB665B0D2268329BB5524320F8C4C82E5DDA823EAD6D3D4743361071";
        private const string ThemeSuffix="_0a873d01-06f5-4558-b125-57c0c1a8efa0";
        internal static string DefaultRoot=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Rob Holdings","BobbyGames");
        internal static string ExternalData=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Rob Holdings","BobbyGames Data");
        internal static string InstanceDataBase=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Rob Holdings","BobbyGames Data Instances");
        internal static string NewDataRoot()=>Path.Combine(InstanceDataBase,Guid.NewGuid().ToString("N"));
        private static bool IsInstanceData(string path)
        {
            try { return Same(Path.GetDirectoryName(Full(path)),InstanceDataBase)&&Guid.TryParseExact(Path.GetFileName(Full(path)),"N",out _); } catch { return false; }
        }
        private static bool OwnedExternalData(string path)=>Same(path,ExternalData)||IsInstanceData(path);
        private static string Full(string path)=>Path.GetFullPath(path).TrimEnd(Path.DirectorySeparatorChar,Path.AltDirectorySeparatorChar);
        private static bool Same(string a,string b)=>string.Equals(Full(a),Full(b),StringComparison.OrdinalIgnoreCase);
        private static bool Inside(string path,string parent)=>Same(path,parent)||Full(path).StartsWith(Full(parent)+Path.DirectorySeparatorChar,StringComparison.OrdinalIgnoreCase);
        private static bool IsReparse(string path)=> (File.GetAttributes(path)&FileAttributes.ReparsePoint)!=0;

        private static bool HasLinkedAncestor(string path)
        {
            for(var dir=new DirectoryInfo(path);dir!=null;dir=dir.Parent)if(dir.Exists&&IsReparse(dir.FullName))return true;
            return false;
        }

        internal static bool IsInstalled(string root)
        {
            try
            {
                return Directory.Exists(root)&&File.Exists(Path.Combine(root,Marker))&&File.Exists(Path.Combine(root,"BobbyGames.exe"))&&
                    File.Exists(Path.Combine(root,"Playnite.DesktopApp.exe"))&&File.Exists(Path.Combine(root,"Playnite.FullscreenApp.exe"))&&
                    File.ReadAllText(Path.Combine(root,Marker)).StartsWith("Rob Holdings | BobbyGames ",StringComparison.Ordinal);
            }catch{return false;}
        }
        internal static string RegisteredRoot()
        {
            using(var key=Registry.CurrentUser.OpenSubKey(RegistryPath))
            {
                var root=key?.GetValue("InstallLocation") as string;
                return !string.IsNullOrWhiteSpace(root)&&IsInstalled(root)?Full(root):null;
            }
        }
        internal static string ExistingRoot()=>RegisteredRoot()??(IsInstalled(DefaultRoot)?DefaultRoot:null);
        internal static string DataRoot(string root)
        {
            var marker=Path.Combine(root,DataLink);
            if(!File.Exists(marker)||File.ReadAllText(marker).Trim()==".")return Full(root); // v0.2 portable layout.
            var path=File.ReadAllText(marker).Trim();
            if(!OwnedExternalData(path)||!File.Exists(Path.Combine(path,DataMarker))||HasLinkedAncestor(path))throw new IOException("The BobbyGames data folder marker is invalid. No files were changed.");
            return Full(path);
        }
        internal static string DetectLibrary()=>DetectLibraryAt(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"Playnite"));
        internal static string DetectLibraryAt(string appdata)
        {
            var path=Path.Combine(appdata,"library");
            try
            {
                var config=Path.Combine(appdata,"config.json");
                if(File.Exists(config))
                {
                    var obj=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(config));
                    if(obj.TryGetValue("DatabasePath",out var value)&&value is string configured&&!string.IsNullOrWhiteSpace(configured))
                    {
                        configured=Environment.ExpandEnvironmentVariables(configured);
                        // Playnite portable config uses {PlayniteDir}; relative paths resolve from the selected profile.
                        configured=System.Text.RegularExpressions.Regex.Replace(configured, @"\{PlayniteDir\}", _=>appdata, System.Text.RegularExpressions.RegexOptions.IgnoreCase);
                        path=Path.IsPathRooted(configured)?configured:Path.Combine(appdata,configured);
                    }
                }
            }catch{}
            return LibraryMigration.IsLibrary(path)?Full(path):"";
        }

        internal static string ValidateRoot(string value)
        {
            if(string.IsNullOrWhiteSpace(value)||!Path.IsPathRooted(value))throw new ArgumentException("Choose an absolute installation folder.");
            var root=Full(value);
            if(root.StartsWith(@"\\",StringComparison.Ordinal)||Same(root,Path.GetPathRoot(root)))throw new ArgumentException("Choose a dedicated local subfolder, not a drive root or network share.");
            // Prevent overwriting a system directory, data directory, profile root or another existing nonempty location.
            foreach(var reserved in new[]{Environment.GetFolderPath(Environment.SpecialFolder.Windows), ExternalData, InstanceDataBase})
                if(!string.IsNullOrWhiteSpace(reserved)&&(Inside(root,reserved)||Inside(reserved,root)))throw new IOException("Choose a dedicated program folder outside Windows and BobbyGames data.");
            if(Directory.Exists(root))
            {
                if(IsReparse(root))throw new IOException("Choose a regular installation folder, not a junction or symbolic link.");
                if(!IsInstalled(root)&&Directory.EnumerateFileSystemEntries(root).Any())
                    throw new IOException("Installation folder is not empty:\n"+root+
                        "\n\nThis is the PROGRAM destination, not your source library. Existing files will not be overwritten. Choose an empty or new BobbyGames folder, e.g. "+LibraryMigration.AvailableSibling(root));
            }
            if(!Directory.Exists(root)&&File.Exists(root))throw new IOException("The chosen installation path is a file.");
            // Avoid junction ancestors; this also guards uninstall scope.
            for(var dir=new DirectoryInfo(root).Parent;dir!=null;dir=dir.Parent)
                if(dir.Exists&&IsReparse(dir.FullName))throw new IOException("Installation through a junction or symbolic link is not supported.");
            if(IsInstalled(root))
            {
                var text=File.ReadAllText(Path.Combine(root,Marker)).Trim().Split(' ').Last();
                if(System.Version.TryParse(text,out var old)&&old>new System.Version(Version))throw new IOException("This setup is older than the installed version. Downgrades are blocked.");
            }
            return root;
        }
        internal static InstallOptions ValidateOptions(InstallOptions options)
        {
            options.ValidateSelection();
            options.Root=ValidateRoot(options.Root);
            var current=ExistingRoot();
            // Recheck the installation detected by the wizard; do not silently change modes.
            if((current==null)!=(options.PreviousRoot==null)||current!=null&&!Same(current,options.PreviousRoot))
                throw new IOException("The existing installation changed. Reopen setup before continuing.");
            options.PreviousData=current==null?null:DataRoot(current);
            if(options.Mode==InstallMode.Upgrade)
            {
                if(current==null||!Same(options.Root,current)||!IsInstalled(options.Root))
                    throw new IOException("Installation folder: choose the detected BobbyGames location for an in-place upgrade.");
            }
            else if(IsInstalled(options.Root)||current!=null&&(Inside(options.Root,current)||Inside(current,options.Root)))
                throw new IOException("Installation folder must be separate from the existing BobbyGames program:\n"+options.Root+
                    "\nChoose Upgrade existing to reuse its location, or choose a new folder.");

            if(options.LibraryMode==LibraryMode.Keep)
            {
                options.Data=options.PreviousData;
            }
            else
            {
                if(!IsInstanceData(options.Data)||Directory.Exists(options.Data)||File.Exists(options.Data))
                    throw new IOException("New data destination is not unused: "+options.Data+"\nRestart setup to generate a fresh data folder.");
                if(HasLinkedAncestor(options.Data))throw new IOException("New data destination contains a junction or symbolic link: "+options.Data);
                if(options.LibraryMode==LibraryMode.Copy)
                {
                    options.ImportLibrary=LibraryMigration.Resolve(options.ImportLibrary,DetectLibraryAt);
                    if(HasLinkedAncestor(options.ImportLibrary))
                        throw new IOException("Source library contains a junction or symbolic link: "+options.ImportLibrary);
                    bool insideOldPortable=options.Mode==InstallMode.Upgrade&&options.PreviousData!=null&&
                        Same(options.PreviousData,options.Root)&&Same(options.ImportLibrary,Path.Combine(options.Root,"library"));
                    if(Inside(options.Root,options.ImportLibrary)||(!insideOldPortable&&Inside(options.ImportLibrary,options.Root))||
                        Inside(options.ImportLibrary,options.Data)||Inside(options.Data,options.ImportLibrary))
                        throw new IOException("Source library overlaps the program or new data destination.\nSource: "+options.ImportLibrary+
                            "\nProgram destination: "+options.Root+"\nData destination: "+options.Data);
                }
            }
            foreach(var line in options.Sources)
            {
                var source=line.Substring(2);
                if(Inside(source,options.Root)||Inside(options.Root,source)||Inside(source,options.Data)||Inside(options.Data,source))
                    throw new IOException("Discovery source overlaps the BobbyGames program or data folder: "+source);
            }
            return options;
        }
        internal static string[] ReadSources(string data)
        {
            var path=Path.Combine(data,SourceFile);
            var lines=File.Exists(path)?File.ReadAllLines(path).ToList():new List<string>();
            var old=Path.Combine(data,"ExtensionsData","88ae6988-76e8-4a52-a7e5-ad8d3e7deb21","roots.txt");
            if(File.Exists(old))lines.AddRange(File.ReadAllLines(old).Where(p=>!string.IsNullOrWhiteSpace(p)).Select(p=>"I|"+p));
            return lines.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }
        internal static string[] ValidateSources(IEnumerable<string> lines)
        {
            var result=new List<string>();
            foreach(var line in lines)
            {
                var parts=line.Split(new[]{'|'},2);
                if(parts.Length!=2||!new[]{"I","D","S"}.Contains(parts[0])||string.IsNullOrWhiteSpace(parts[1])||!Path.IsPathRooted(parts[1]))throw new ArgumentException("Use an absolute folder path for each discovery source.");
                var dir=Full(parts[1]);
                if(Same(dir,Path.GetPathRoot(dir)))throw new ArgumentException("Choose a specific folder, not a whole drive: "+dir);
                if(!Directory.Exists(dir))throw new DirectoryNotFoundException("Folder not found: "+dir);
                result.Add(parts[0]+"|"+dir);
            }
            return result.Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        }

        private static void RequireClosed()
        {
            foreach(var name in new[]{"Playnite.DesktopApp","Playnite.FullscreenApp"})
                foreach(var process in Process.GetProcessesByName(name))
                    using(process)throw new InvalidOperationException("Exit Playnite and BobbyGames (including the system tray) before installing, upgrading, importing or uninstalling. Setup will not close them for you.");
        }

        internal static async Task InstallAsync(InstallOptions options,Action<string,int> progress)
        {
            ValidateOptions(options);
            var root=options.Root;var upgrade=options.Mode==InstallMode.Upgrade;
            var data=options.Data;
            options.Sources=ValidateSources(options.Sources);
            foreach(var line in options.Sources)
            {
                var source=line.Substring(2);
                if(Inside(source,root)||Inside(root,source)||Inside(source,data)||Inside(data,source))
                    throw new IOException("Discovery source overlaps the BobbyGames program or data folder: "+source);
            }
            RequireClosed();
            var parent=Path.GetDirectoryName(root);
            Directory.CreateDirectory(parent);
            var stage=Path.Combine(parent,".BobbyGames-setup-"+Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            bool preparedData=false;
            try
            {
                if(upgrade)
                {
                    progress(options.LibraryMode==LibraryMode.Keep?"Preparing upgrade (keep existing library)…":"Preparing upgrade with separate library data…",40);
                    await Task.Run(()=>
                    {
                        RequireClosed();
                        if(options.LibraryMode!=LibraryMode.Keep)PrepareData(data,options,()=>preparedData=true);
                        Upgrade(root,stage,data);
                    });
                    if(options.LibraryMode==LibraryMode.Keep)
                    {
                        progress("Updating discovery settings…",90);
                        File.WriteAllLines(Path.Combine(data,SourceFile),options.Sources);
                        var oldRoots=Path.Combine(data,"ExtensionsData","88ae6988-76e8-4a52-a7e5-ad8d3e7deb21","roots.txt");
                        if(File.Exists(oldRoots))
                        {
                            // Preserve legacy paths before replacing the active configuration.
                            if(!File.Exists(oldRoots+".v02-backup"))File.Copy(oldRoots,oldRoots+".v02-backup",false);
                            File.WriteAllLines(oldRoots,new string[0]);
                        }
                    }
                }
                else
                {
                    var archive=Path.Combine(stage,"engine.7z");var unpacked=Path.Combine(stage,"engine");Directory.CreateDirectory(unpacked);
                    progress("Downloading official Playnite 10.67 engine (139 MB)…",0);
                    ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
                    using(var client=new WebClient())
                    {
                        client.Headers[HttpRequestHeader.UserAgent]="BobbyGamesSetup/"+Version;
                        client.DownloadProgressChanged+=(_,e)=>progress("Downloading engine… "+e.ProgressPercentage+"%",e.ProgressPercentage*65/100);
                        await client.DownloadFileTaskAsync(new Uri(EngineUrl),archive);
                    }
                    progress("Verifying official engine…",68);
                    await Task.Run(()=>
                    {
                        using(var sha=SHA256.Create())using(var stream=File.OpenRead(archive))
                            if(!string.Equals(BitConverter.ToString(sha.ComputeHash(stream)).Replace("-",""),EngineSha,StringComparison.OrdinalIgnoreCase))
                                throw new InvalidDataException("Engine download failed SHA-256 verification. Nothing was installed.");
                    });
                    progress("Extracting verified engine…",75);
                    var engine=await Task.Run(()=>
                    {
                        ExtractEngine(archive,unpacked);
                        var launchers=Directory.GetFiles(unpacked,"Playnite.DesktopApp.exe",SearchOption.AllDirectories);
                        if(launchers.Length!=1)throw new InvalidDataException("Unexpected portable engine layout.");
                        var folder=Path.GetDirectoryName(launchers[0]);
                        foreach(var file in new[]{"Playnite.FullscreenApp.exe","Playnite.SDK.dll","Playnite.dll"})
                            if(!File.Exists(Path.Combine(folder,file)))throw new InvalidDataException("Missing engine file: "+file);
                        if(File.Exists(Path.Combine(folder,"unins000.exe")))throw new InvalidDataException("Engine is not portable.");
                        return folder;
                    });
                    progress("Installing scanner, themes and optional library copy…",85);
                    await Task.Run(()=>
                    {
                        // Separate data from program files so normal uninstall can keep the library.
                        RequireClosed();
                        ValidateOptions(options);
                        PrepareData(data,options,()=>preparedData=true);
                        PreparePayload(engine,data);
                        if(Directory.Exists(root))
                        {
                            if(Directory.EnumerateFileSystemEntries(root).Any())throw new IOException("Destination changed during setup. No existing program files were overwritten.");
                            Directory.Delete(root,false);
                        }
                        Directory.Move(engine,root);
                    });
                }
                progress("Registering Windows uninstall and shortcuts…",96);
                CreateShortcuts(root,options.StartShortcuts,options.DesktopShortcut,options.PreviousRoot);
                Register(root,options);
                progress("BobbyGames is installed.",100);
            }
            catch
            {
                // Never delete a library that has become the active installation, or any prior data.
                if(preparedData&&!File.Exists(Path.Combine(stage,"KEEP_RECOVERY")))
                {
                    try
                    {
                        if(!IsInstalled(root)||!Same(DataRoot(root),data))DeleteTree(data);
                    }
                    catch { /* retain uncertain data for recovery */ }
                }
                throw;
            }
            finally
            {
                try{if(Directory.Exists(stage)&&!File.Exists(Path.Combine(stage,"KEEP_RECOVERY")))DeleteTree(stage);}catch{}
            }
        }

        internal static void PrepareData(string data,InstallOptions options,Action created=null)
        {
            if(Directory.Exists(data)||File.Exists(data))throw new IOException("The new data folder is no longer unused. Setup will not reuse it.");
            Directory.CreateDirectory(data);
            // The caller may clean only a directory created by this attempt.
            created?.Invoke();
            File.WriteAllText(Path.Combine(data,DataMarker),"Rob Holdings / BobbyGames user data");
            var config=Path.Combine(data,"config.json");
            if(!File.Exists(config))
            {
                var settings=new Dictionary<string,object>{{"Version",7},{"Theme","BobbyGames_Desktop"+ThemeSuffix},{"CheckForProgramUpdates",3}};
                if(!string.IsNullOrWhiteSpace(options.ImportLibrary))
                {
                    var dest=Path.Combine(data,"library");
                    if(Directory.Exists(dest))throw new IOException("Existing data would be overwritten.");
                    var temp=Path.Combine(data,".library-import-"+Guid.NewGuid().ToString("N"));
                    try{LibraryMigration.CopyTree(options.ImportLibrary,temp);Directory.Move(temp,dest);}
                    finally{if(Directory.Exists(temp))DeleteTree(temp);}
                    settings["DatabasePath"]=dest;settings["FirstTimeWizardComplete"]=true;
                }
                WriteJson(config,settings);
            }
            else if(!string.IsNullOrWhiteSpace(options.ImportLibrary))throw new IOException("Existing BobbyGames settings found. Setup will not replace the library.");
            var fullscreen=Path.Combine(data,"fullscreenConfig.json");
            if(!File.Exists(fullscreen))WriteJson(fullscreen,new Dictionary<string,object>{{"Theme","BobbyGames_Fullscreen"+ThemeSuffix},{"BackgroundVolume",0}});
            File.WriteAllLines(Path.Combine(data,SourceFile),options.Sources);
        }
        private static void WriteJson(string path,object data)
        {
            using(var file=new FileStream(path,FileMode.CreateNew))using(var writer=new StreamWriter(file,new UTF8Encoding(false)))
                writer.Write(new JavaScriptSerializer().Serialize(data));
        }
        private static void PreparePayload(string program,string data)
        {
            UnpackResource("Scanner.zip",Path.Combine(program,"Extensions","BobbyGamesScanner"));
            UnpackResource("Desktop.zip",Path.Combine(program,"Themes","Desktop","BobbyGames"));
            UnpackResource("Fullscreen.zip",Path.Combine(program,"Themes","Fullscreen","BobbyGames"));
            CopyResource("README.txt",Path.Combine(program,"BobbyGames-README.txt"));
            CopyResource("LICENSE.md",Path.Combine(program,"BobbyGames-LICENSE.md"));
            File.Copy(Assembly.GetExecutingAssembly().Location,Path.Combine(program,"BobbyGames.exe"),false);
            File.WriteAllText(Path.Combine(program,Marker),"Rob Holdings | BobbyGames "+Version);
            File.WriteAllText(Path.Combine(program,DataLink),data);
        }
        private static void MoveEntry(string source,string dest)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            if(Directory.Exists(source))Directory.Move(source,dest);else File.Move(source,dest);
        }
        private static bool Exists(string path)=>Directory.Exists(path)||File.Exists(path);
        internal static void Upgrade(string root,string stage,string data)
        {
            var payload=Path.Combine(stage,"payload");var old=Path.Combine(stage,"previous");Directory.CreateDirectory(payload);
            PreparePayload(payload,Same(data,root)?".":data);
            var items=new[]{@"Extensions\BobbyGamesScanner",@"Themes\Desktop\BobbyGames",@"Themes\Fullscreen\BobbyGames",
                "BobbyGames-README.txt","BobbyGames-LICENSE.md","BobbyGames.exe",Marker,DataLink};
            var backedUp=new List<string>();var replaced=new List<string>();
            try
            {
                foreach(var item in items)
                {
                    var target=Path.Combine(root,item);
                    // Never follow junctions under an existing installation.
                    for(var p=target;Inside(p,root);p=Path.GetDirectoryName(p))
                    {
                        if(Exists(p)&&IsReparse(p))throw new IOException("Cannot upgrade linked path: "+p);
                        if(Same(p,root))break;
                    }
                    if(Exists(target)){MoveEntry(target,Path.Combine(old,item));backedUp.Add(item);}
                    MoveEntry(Path.Combine(payload,item),target);replaced.Add(item);
                }
            }
            catch
            {
                try
                {
                    foreach(var item in replaced.AsEnumerable().Reverse())MoveEntry(Path.Combine(root,item),Path.Combine(payload,item));
                    foreach(var item in backedUp.AsEnumerable().Reverse())MoveEntry(Path.Combine(old,item),Path.Combine(root,item));
                }
                catch
                {
                    // Preserve rollback files outside the disposable stage on a failed rollback.
                    var recovery=root+"-UpgradeRecovery-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");
                    try
                    {
                        if(Directory.Exists(old))Directory.Move(old,recovery);
                        throw new IOException("Upgrade rollback could not finish. Recovery files saved to "+recovery);
                    }
                    catch(IOException)
                    {
                        if(Directory.Exists(old))
                        {
                            File.WriteAllText(Path.Combine(stage,"KEEP_RECOVERY"),"Upgrade recovery files; do not delete.");
                            throw new IOException("Upgrade rollback could not finish. Recovery files retained at "+stage);
                        }
                        throw;
                    }
                }
                throw;
            }
        }
        private static void CopyResource(string name, string dest)
        {
            using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var output = new FileStream(dest, FileMode.CreateNew))
            {
                if (resource == null) throw new InvalidDataException("Installer payload missing: " + name);
                resource.CopyTo(output);
            }
        }

        private static void UnpackResource(string name, string target)
        {
            if (Directory.Exists(target)) throw new IOException("Unexpected existing payload path: " + target);
            Directory.CreateDirectory(target);
            var root = Path.GetFullPath(target) + Path.DirectorySeparatorChar;
            using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (var zip = new ZipArchive(resource, ZipArchiveMode.Read))
                foreach (var entry in zip.Entries)
                {
                    var dest = Path.GetFullPath(Path.Combine(root, entry.FullName));
                    if (!dest.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("Unsafe embedded package path.");
                    if (string.IsNullOrEmpty(entry.Name)) { Directory.CreateDirectory(dest); continue; }
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    entry.ExtractToFile(dest, false);
                }
        }

        private static string Quote(string path) => "\"" + path + "\"";
        private static void ExtractEngine(string archive, string output)
        {
            // Prefer Windows' built-in libarchive tar. If unavailable or unsupported, use installed 7-Zip.
            var candidates = new List<KeyValuePair<string, string>>
            {
                new KeyValuePair<string, string>(Path.Combine(Environment.SystemDirectory, "tar.exe"), "-xf " + Quote(archive) + " -C " + Quote(output))
            };
            foreach (var dir in new[] { Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86) }.Distinct())
                if (!string.IsNullOrEmpty(dir)) candidates.Add(new KeyValuePair<string, string>(Path.Combine(dir, "7-Zip", "7z.exe"), "x " + Quote(archive) + " -o" + Quote(output) + " -y"));
            foreach (var candidate in candidates)
            {
                if (!File.Exists(candidate.Key)) continue;
                try
                {
                    using (var process = Process.Start(new ProcessStartInfo(candidate.Key, candidate.Value) { UseShellExecute = false, CreateNoWindow = true }))
                    {
                        process.WaitForExit();
                        if (process.ExitCode == 0) return;
                    }
                }
                catch (System.ComponentModel.Win32Exception) { }
                Directory.Delete(output, true);
                Directory.CreateDirectory(output);
            }
            throw new IOException("Windows could not extract the official engine. Install 7-Zip from 7-zip.org and retry BobbyGames Setup.");
        }


        private static void Register(string root,InstallOptions options)
        {
            using(var key=Registry.CurrentUser.CreateSubKey(RegistryPath))
            {
                key.SetValue("DisplayName","BobbyGames");key.SetValue("DisplayVersion",ReleaseVersion);key.SetValue("Publisher","Rob Holdings");
                key.SetValue("InstallLocation",root);key.SetValue("DisplayIcon",Path.Combine(root,"BobbyGames.exe"));
                key.SetValue("UninstallString",Quote(Path.Combine(root,"BobbyGames.exe"))+" --uninstall");
                key.SetValue("NoModify",1,RegistryValueKind.DWord);key.SetValue("NoRepair",1,RegistryValueKind.DWord);
                key.SetValue("InstallDate",DateTime.Now.ToString("yyyyMMdd"));
                key.SetValue("DesktopShortcut",options.DesktopShortcut?1:0,RegistryValueKind.DWord);key.SetValue("StartShortcuts",options.StartShortcuts?1:0,RegistryValueKind.DWord);
            }
        }
        internal static bool ShortcutDefault(string name,bool fallback)
        {
            using(var key=Registry.CurrentUser.OpenSubKey(RegistryPath))
            {var val=key?.GetValue(name);return val is int number?number!=0:fallback;}
        }
        private static string StartFolder=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs),"Rob Holdings");
        private static string DesktopLink=>Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),"BobbyGames.lnk");
        private static void CreateShortcuts(string root,bool start,bool desktop,string previousRoot)
        {
            var launcher=Path.Combine(root,"BobbyGames.exe");
            if(start)
            {
                Directory.CreateDirectory(StartFolder);
                Shortcut(Path.Combine(StartFolder,"BobbyGames.lnk"),launcher,"--desktop",launcher,previousRoot);
                Shortcut(Path.Combine(StartFolder,"BobbyGames Fullscreen.lnk"),launcher,"--fullscreen",launcher,previousRoot);
                Shortcut(Path.Combine(StartFolder,"BobbyGames Setup Guide.lnk"),Path.Combine(root,"BobbyGames-README.txt"),"",launcher,previousRoot);
            }
            else { RemoveShortcuts(root,true,false);if(previousRoot!=null)RemoveShortcuts(previousRoot,true,false); }
            if(desktop)Shortcut(DesktopLink,launcher,"--desktop",launcher,previousRoot);else { RemoveShortcuts(root,false,true);if(previousRoot!=null)RemoveShortcuts(previousRoot,false,true); }
        }
        private static void Shortcut(string path,string target,string args,string launcher,string previousRoot)
        {
            var type=Type.GetTypeFromProgID("WScript.Shell");if(type==null)throw new InvalidOperationException("Windows shortcut service unavailable.");
            dynamic shell=Activator.CreateInstance(type);
            dynamic link=shell.CreateShortcut(path);
            if(File.Exists(path)&&!string.Equals((string)link.TargetPath,target,StringComparison.OrdinalIgnoreCase))
            {
                var former=previousRoot!=null&&IsInstalled(previousRoot)&&string.Equals((string)link.TargetPath,Path.Combine(previousRoot,Path.GetFileName(target)),StringComparison.OrdinalIgnoreCase);
                if(!former)throw new IOException("An unrelated shortcut already uses "+path+". It was not overwritten.");
            }
            link.TargetPath=target;link.Arguments=args;link.WorkingDirectory=Path.GetDirectoryName(target);link.IconLocation=launcher+",0";link.Description="Rob Holdings / BobbyGames";link.Save();
        }
        private static void RemoveShortcuts(string root,bool start,bool desktop)
        {
            var paths=new List<string>();
            if(start)paths.AddRange(new[]{"BobbyGames.lnk","BobbyGames Fullscreen.lnk","BobbyGames Setup Guide.lnk"}.Select(p=>Path.Combine(StartFolder,p)));
            if(desktop)paths.Add(DesktopLink);
            foreach(var path in paths.Where(File.Exists))
            {
                try
                {
                    dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                    dynamic link=shell.CreateShortcut(path);
                    var target=(string)link.TargetPath;
                    if(Same(target,Path.Combine(root,"BobbyGames.exe"))||Same(target,Path.Combine(root,"BobbyGames-README.txt")))File.Delete(path);
                }catch{}
            }
        }

        internal static void Launch(string root,bool fullscreen)
        {
            root=Full(root);
            if(!IsInstalled(root))throw new IOException("Run BobbyGames Setup first.");
            foreach(var name in new[]{"Playnite.DesktopApp","Playnite.FullscreenApp"})
                foreach(var process in Process.GetProcessesByName(name))
                    using(process)
                    {
                        string p;
                        try{p=Path.GetDirectoryName(process.MainModule.FileName);}catch{throw new InvalidOperationException("Close other running Playnite instances first.");}
                        if(!Same(p,root))throw new InvalidOperationException("Regular Playnite or another preview is running. Exit it from its menu or system tray first.");
                    }
            var data=DataRoot(root);
            if(fullscreen)
            {
                var config=Path.Combine(data,"config.json");
                var completed=File.Exists(config)&&new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(config)).TryGetValue("FirstTimeWizardComplete",out var done)&&done is bool value&&value;
                if(!completed){MessageBox.Show("Finish first-run setup in desktop mode first. Opening desktop mode.","BobbyGames");fullscreen=false;}
            }
            var engine=Path.Combine(root,fullscreen?"Playnite.FullscreenApp.exe":"Playnite.DesktopApp.exe");
            var args=fullscreen?"--startfullscreen":"--startdesktop";
            if(!Same(data,root))args+=" --userdatadir "+Quote(data);
            Process.Start(new ProcessStartInfo(engine,args){WorkingDirectory=root,UseShellExecute=true});
        }

        internal static void BeginUninstall(string root)
        {
            RequireClosed();root=ValidateRoot(root);
            if(RegisteredRoot()==null||!Same(RegisteredRoot(),root))throw new IOException("Only the currently registered BobbyGames installation can be uninstalled using this wizard. The previous installation is retained separately.");
            var data=DataRoot(root);
            var choice=MessageBox.Show("Uninstall BobbyGames from:\n"+root+"\n\nYour library location:\n"+data+
                "\n\nYes: uninstall program folder and KEEP library/playtime (recommended).\nNo: uninstall and REMOVE BobbyGames data.\nCancel: do nothing.",
                "Rob Holdings | Uninstall BobbyGames",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button1);
            if(choice==DialogResult.Cancel)return;
            var remove=choice==DialogResult.No;
            if(remove&&MessageBox.Show("Permanently delete the BobbyGames program and its local library, settings and artwork? External game folders and external databases are not removed.",
                "Confirm permanent removal",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
            var temp=Path.Combine(Path.GetTempPath(),"BobbyGames-Uninstall-"+Guid.NewGuid().ToString("N"));Directory.CreateDirectory(temp);
            var worker=Path.Combine(temp,"BobbyGames.Uninstall.exe");File.Copy(Assembly.GetExecutingAssembly().Location,worker);
            Process.Start(new ProcessStartInfo(worker,"--uninstall-worker "+Quote(root)+" "+(remove?"remove-data":"keep-data")+" "+Process.GetCurrentProcess().Id){UseShellExecute=false,WorkingDirectory=temp});
        }

        internal static void UninstallWorker(string root,bool removeData,int pid)
        {
            try{using(var process=Process.GetProcessById(pid)){if(!process.WaitForExit(15000))throw new IOException("Close BobbyGames Setup and retry uninstall.");}}catch(ArgumentException){}
            using(var mutex=new Mutex(true,@"Local\RobHoldings.BobbyGames.Setup",out bool created))
            {
                if(!created)throw new IOException("Close the running BobbyGames installer first.");
                root=ValidateRoot(root);
                if(!IsInstalled(root)||RegisteredRoot()==null||!Same(RegisteredRoot(),root))throw new IOException("The registered BobbyGames install could not be verified. No files removed.");
                RequireClosed();
                var data=DataRoot(root);string retained=null;
                if(!removeData&&(Same(data,root)||LibraryMigration.IsLibrary(Path.Combine(root,"library"))))
                {
                    // A legacy portable library may still be here after switching to separate data.
                    // Preserve it too when the user chooses to keep data.
                    retained=root+"-Retained-"+DateTime.Now.ToString("yyyyMMdd-HHmmss");
                    Directory.Move(root,retained);
                    if(!Same(data,root))retained=data+"\nPrevious portable data: "+retained;
                }
                else
                {
                    DeleteTree(root);
                    if(removeData&&!Same(data,root)&&OwnedExternalData(data)&&File.Exists(Path.Combine(data,DataMarker)))DeleteTree(data);
                    if(!removeData)retained=data;
                }
                RemoveShortcuts(root,true,true);
                Registry.CurrentUser.DeleteSubKeyTree(RegistryPath,false);
                MessageBox.Show("BobbyGames was uninstalled."+(retained!=null?"\n\nLibrary data retained at:\n"+retained:""),"BobbyGames",MessageBoxButtons.OK,MessageBoxIcon.Information);
            }
        }

        // Never recurse through links/reparse points. Delete only links themselves.
        private static void DeleteTree(string root)
        {
            if(IsReparse(root)){Directory.Delete(root,false);return;}
            foreach(var file in Directory.GetFiles(root))
            {
                if(!IsReparse(file))File.SetAttributes(file,FileAttributes.Normal);
                File.Delete(file);
            }
            foreach(var dir in Directory.GetDirectories(root))DeleteTree(dir);
            Directory.Delete(root,false);
        }
    }

    internal sealed class SetupForm:Form
    {
        private readonly TextBox destination,import,review;
        private readonly CheckBox start,desktop;
        private readonly RadioButton upgrade,newInstall,keep,fresh,copy;
        private readonly Button browse,browseImport,useDetected,useExisting,next,back,open,fullscreen;
        private readonly Label status,modeHint,libraryHint;
        private readonly Dictionary<string,TextBox> sources=new Dictionary<string,TextBox>();
        private readonly ProgressBar progress;
        private readonly TabControl pages;
        private readonly string existing,detected,existingLibrary,newData;
        private string newRoot,installedRoot;
        private bool working,complete,updating;
        private static readonly Color Mint=Color.FromArgb(117,240,189),Dark=Color.FromArgb(23,34,41);
        internal SetupForm()
        {
            Text="Rob Holdings | BobbyGames Setup v"+Installer.ReleaseVersion;
            Icon=Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            StartPosition=FormStartPosition.CenterScreen;AutoScaleMode=AutoScaleMode.Dpi;ClientSize=new Size(760,730);
            FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;BackColor=Dark;ForeColor=Color.WhiteSmoke;Font=new Font("Segoe UI",10);
            LabelAt(this,"ROB HOLDINGS  /  BOBBYOS",24,17,690,23,10,Mint);
            LabelAt(this,"BobbyGames v"+Installer.ReleaseVersion,22,46,710,47,26,Color.White);
            pages=new TabControl{Location=new Point(24,105),Size=new Size(712,518)};Controls.Add(pages);
            TabPage location=Page("1. Location"),discovery=Page("2. Discovery sources"),confirm=Page("3. Review");
            existing=Installer.ExistingRoot();detected=Installer.DetectLibrary();newData=Installer.NewDataRoot();
            existingLibrary=Installer.DetectLibraryAt(existing==null?Installer.ExternalData:Installer.DataRoot(existing));
            newRoot=LibraryMigration.AvailableSibling(existing??Installer.DefaultRoot);
            LabelAt(location,existing==null?"No BobbyGames installation detected.":"Existing BobbyGames installation detected. Choose how to proceed.",16,10,668,26,11,Color.Black);
            // Separate panels keep the two radio groups independent.
            var modes=new Panel{Location=new Point(14,39),Size=new Size(672,60)};location.Controls.Add(modes);
            upgrade=RadioAt(modes,"Upgrade existing BobbyGames (same program folder)",2,0,660);upgrade.Enabled=existing!=null;
            newInstall=RadioAt(modes,"New installation (separate program folder)",2,29,660);
            modeHint=LabelAt(location,"",16,101,668,43,9,Color.DimGray);
            LabelAt(location,"Program installation folder (new or empty for a new install)",16,145,668,23,10,Color.Black);
            destination=TextAt(location,newRoot,16,172,558);
            browse=ButtonAt(location,"Browse…",582,171,102,30,false);browse.Click+=(_,__)=>BrowseSingle(destination,false);
            desktop=CheckAt(location,"Create desktop shortcut",16,210,325,Installer.ShortcutDefault("DesktopShortcut",true));
            start=CheckAt(location,"Create Start menu shortcuts",348,210,335,Installer.ShortcutDefault("StartShortcuts",true));
            LabelAt(location,"Library choice (separate from program installation)",16,251,668,25,11,Color.Black);
            var libs=new Panel{Location=new Point(14,279),Size=new Size(672,32)};location.Controls.Add(libs);
            keep=RadioAt(libs,"Keep current BG library",2,1,224);
            copy=RadioAt(libs,"Copy existing library",230,1,224);
            fresh=RadioAt(libs,"Start fresh (empty)",458,1,214);
            keep.Enabled=existing!=null;
            if(existing!=null)keep.Checked=true;
            else if(!string.IsNullOrWhiteSpace(detected))copy.Checked=true;
            else fresh.Checked=true;
            LabelAt(location,"Source library folder (only for Copy)",16,310,668,20,9,Color.Black);
            import=TextAt(location,detected,16,332,558);
            browseImport=ButtonAt(location,"Browse…",582,331,102,30,false);browseImport.Click+=(_,__)=>{if(BrowseSingle(import,true))copy.Checked=true;};
            useDetected=ButtonAt(location,"Use detected Playnite library",16,372,275,32,false);useDetected.Click+=(_,__)=>{import.Text=detected;copy.Checked=true;};
            useExisting=ButtonAt(location,existing==null?"Use retained BobbyGames library":"Use existing BobbyGames library",301,372,383,32,false);useExisting.Click+=(_,__)=>{import.Text=existingLibrary;copy.Checked=true;};
            libraryHint=LabelAt(location,"",16,410,668,70,9,Color.DimGray);
            destination.AccessibleName="Program installation folder";
            import.AccessibleName="Source library folder";
            upgrade.CheckedChanged+=(_,__)=>ModeChanged();newInstall.CheckedChanged+=(_,__)=>ModeChanged();
            keep.CheckedChanged+=(_,__)=>UpdateLibrary();fresh.CheckedChanged+=(_,__)=>UpdateLibrary();copy.CheckedChanged+=(_,__)=>UpdateLibrary();
            import.TextChanged+=(_,__)=>{if(!updating&&!string.IsNullOrWhiteSpace(import.Text))copy.Checked=true;};
            destination.TextChanged+=(_,__)=>{if(!updating&&!upgrade.Checked){newRoot=destination.Text;if(!newInstall.Checked)newInstall.Checked=true;}};
            var pref=existing==null?new string[0]:Installer.ReadSources(Installer.DataRoot(existing));
            int y=10;
            foreach(var item in new[]{new[]{"I","Installed game folders",@"Game install locations (e.g. C:\Games or D:\Games). Looks for evidence of playable games, not every EXE."},new[]{"D","Game download / archive folders",@"Installer archives and torrent references only. Not playable until linked to an installed game."},new[]{"S","Desktop game shortcut folders",@"Select folders such as Completed, In Progress and Upcoming together. Folder names become matching game categories."}})
            {
                var kind=item[0];LabelAt(discovery,item[1],16,y,670,23,11,Color.Black);
                var values=pref.Where(x=>x.StartsWith(kind+"|",StringComparison.Ordinal)).Select(x=>x.Substring(2));
                var box=new TextBox{Location=new Point(16,y+27),Size=new Size(545,69),Multiline=true,ScrollBars=ScrollBars.Vertical,Text=string.Join(Environment.NewLine,values)};discovery.Controls.Add(box);sources[kind]=box;
                var add=ButtonAt(discovery,"Add folders…",569,y+27,115,33,false);add.Click+=(_,__)=>BrowseMultiple(box,kind);
                LabelAt(discovery,item[2],16,y+99,668,39,9,Color.DimGray);y+=143;
            }
            LabelAt(discovery,"One path per line; paste paths or Ctrl/Shift-select multiple folders. All sources are optional. Store/ROM integrations are configured later in BobbyGames.",16,442,668,42,9,Color.DimGray);
            review=new TextBox{Location=new Point(16,14),Size=new Size(668,445),Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Both,WordWrap=true,BackColor=Color.White,ForeColor=Color.Black,Font=new Font("Segoe UI",10)};confirm.Controls.Add(review);
            LabelAt(confirm,"Check every selection above. Go Back to change anything before installing.",16,462,668,24,9,Color.DimGray);
            status=LabelAt(this,"Choose installation options, then review before installing.",24,632,712,30,10,Color.Gainsboro);
            progress=new ProgressBar{Location=new Point(24,665),Size=new Size(712,13)};Controls.Add(progress);
            back=ButtonAt(this,"Back",24,691,130,32,false);back.Click+=(_,__)=>{if(pages.SelectedIndex>0)pages.SelectedIndex--;};
            next=ButtonAt(this,"Next",542,691,194,32,true);next.Click+=async(_,__)=>await Next();
            open=ButtonAt(this,"Open BobbyGames",24,691,253,32,true);open.Visible=false;open.Click+=(_,__)=>Open(false);
            fullscreen=ButtonAt(this,"Open fullscreen",286,691,250,32,false);fullscreen.Visible=false;fullscreen.Click+=(_,__)=>Open(true);
            pages.SelectedIndexChanged+=(_,__)=>UpdatePage();
            FormClosing+=(_,e)=>{if(working)e.Cancel=true;};
            if(existing==null)newInstall.Checked=true; // no ambiguity when no installation exists; otherwise require choice
            ModeChanged();UpdatePage();
        }
        private TabPage Page(string title){var p=new TabPage(title){BackColor=Color.White};pages.TabPages.Add(p);return p;}
        private Label LabelAt(Control parent,string text,int x,int y,int w,int h,float size,Color color)
        {var l=new Label{Location=new Point(x,y),Size=new Size(w,h),Text=text,ForeColor=color,Font=new Font("Segoe UI",size)};parent.Controls.Add(l);return l;}
        private TextBox TextAt(Control parent,string text,int x,int y,int w)
        {var t=new TextBox{Location=new Point(x,y),Size=new Size(w,28),Text=text};parent.Controls.Add(t);return t;}
        private CheckBox CheckAt(Control parent,string text,int x,int y,int w,bool ck)
        {var c=new CheckBox{Location=new Point(x,y),Size=new Size(w,28),Text=text,Checked=ck,ForeColor=Color.Black};parent.Controls.Add(c);return c;}
        private RadioButton RadioAt(Control parent,string title,int x,int y,int w)
        {var r=new RadioButton{Location=new Point(x,y),Size=new Size(w,28),Text=title,ForeColor=Color.Black};parent.Controls.Add(r);return r;}
        private Button ButtonAt(Control parent,string text,int x,int y,int w,int h,bool primary)
        {var b=new Button{Text=text,Location=new Point(x,y),Size=new Size(w,h),BackColor=primary?Mint:Color.FromArgb(231,235,237),ForeColor=Dark,FlatStyle=FlatStyle.Flat};b.FlatAppearance.BorderSize=0;parent.Controls.Add(b);return b;}
        private void ModeChanged()
        {
            if(updating)return;
            updating=true;
            try
            {
                var upgrading=upgrade.Checked;
                destination.ReadOnly=upgrading;browse.Enabled=!upgrading;
                var selectedRoot=upgrading?existing:newRoot;
                if(destination.Text!=selectedRoot)destination.Text=selectedRoot;
                modeHint.Text=upgrading?"Upgrade replaces BobbyGames program files in place. Keep, copy or start a library below.":
                    existing!=null?"New installation uses a separate program and data folder. The old installation is left untouched.":"Choose a new or empty program folder. Your library source is separate and can contain all your existing games.";
                keep.Enabled=existing!=null&&!newInstall.Checked;
                if(!upgrading&&keep.Checked&&newInstall.Checked)
                {
                    if(!string.IsNullOrWhiteSpace(detected)){import.Text=detected;copy.Checked=true;}
                    else if(!string.IsNullOrWhiteSpace(existingLibrary)){import.Text=existingLibrary;copy.Checked=true;}
                    else fresh.Checked=true;
                }
                UpdateLibrary();
            }
            finally{updating=false;}
        }
        private void UpdateLibrary()
        {
            fresh.Enabled=copy.Enabled=true;
            import.Enabled=copy.Checked;
            browseImport.Enabled=true;
            useDetected.Enabled=!string.IsNullOrWhiteSpace(detected);
            useExisting.Enabled=LibraryMigration.IsLibrary(existingLibrary);
            libraryHint.Text=keep.Checked?"Keep the existing BobbyGames library and settings in place.":
                copy.Checked?"Source library: select your populated Playnite data folder or library folder. Games, playtime, categories and library artwork are copied into separate data; the source is unchanged.":
                "Start fresh creates an empty library with new settings. Existing library data is left intact.";
        }
        private bool BrowseSingle(TextBox box,bool library)
        {
            using(var dlg=new FolderBrowserDialog{Description=library?"Choose your populated Playnite data or library folder":"Choose a new or empty PROGRAM installation folder",ShowNewFolderButton=!library,SelectedPath=Directory.Exists(box.Text)?box.Text:Environment.GetFolderPath(Environment.SpecialFolder.UserProfile)})
            {if(dlg.ShowDialog(this)!=DialogResult.OK)return false;box.Text=dlg.SelectedPath;return true;}
        }
        private void BrowseMultiple(TextBox box,string kind)
        {
            var values=box.Text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim()).Where(x=>x.Length>0).ToList();
            var last=values.LastOrDefault();string initial=kind=="S"?Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory):kind=="D"?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads"):Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if(last!=null&&Directory.Exists(last))initial=Path.GetDirectoryName(last)??last;
            using(var dlg=new MultiFolderPicker(initial))if(dlg.ShowDialog(this)==DialogResult.OK)
                box.Text=string.Join(Environment.NewLine,InstallOptions.MergeFolders(box.Text,dlg.SelectedFolders));
        }
        private InstallOptions Options(bool readSources=true)
        {
            var mode=upgrade.Checked?InstallMode.Upgrade:newInstall.Checked?InstallMode.New:InstallMode.Unselected;
            var library=keep.Checked?LibraryMode.Keep:copy.Checked?LibraryMode.Copy:LibraryMode.Fresh;
            var lines=sources.SelectMany(pair=>InstallOptions.MergeFolders(pair.Value.Text,new string[0]).Select(p=>pair.Key+"|"+p));
            var options=new InstallOptions{Mode=mode,LibraryMode=library,Root=destination.Text.Trim(),Data=newData,PreviousRoot=existing,StartShortcuts=start.Checked,DesktopShortcut=desktop.Checked,ImportLibrary=library==LibraryMode.Copy?import.Text.Trim():"",Sources=readSources?Installer.ValidateSources(lines):new string[0]};
            return Installer.ValidateOptions(options);
        }
        private void UpdatePage()
        {
            if(complete)return;
            back.Enabled=pages.SelectedIndex>0&&!working;next.Text=pages.SelectedIndex==2?"Install BobbyGames":"Next";next.Enabled=!working;
            if(pages.SelectedIndex==2)
            {
                try{review.Text=Options().Describe();review.SelectionStart=0;review.ScrollToCaret();}
                catch(Exception ex){review.Text="Please correct your options before installing:\r\n\r\n"+ex.Message;next.Enabled=false;}
            }
        }
        private async Task Next()
        {
            try
            {
                if(pages.SelectedIndex<2){if(pages.SelectedIndex==0)Options(false);else Options();pages.SelectedIndex++;return;}
                var options=Options();
                // The review is the authoritative scrollable details; the confirmation repeats mode and data selection.
                if(MessageBox.Show(this,"Proceed with "+(options.Mode==InstallMode.Upgrade?"in-place upgrade":"new installation")+"?\n\nProgram: "+options.Root+"\nData: "+options.Data+"\nLibrary: "+options.LibraryMode+(options.LibraryMode==LibraryMode.Copy?"\nSource: "+options.ImportLibrary:"")+"\n\nThis applies the options shown on Review.","Confirm installation",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
                working=true;pages.Enabled=next.Enabled=back.Enabled=false;
                await Installer.InstallAsync(options,(message,percent)=>{status.Text=message;progress.Value=Math.Max(0,Math.Min(100,percent));});
                installedRoot=options.Root;complete=true;next.Visible=back.Visible=false;open.Visible=fullscreen.Visible=true;
                status.Text="Installed. Open BobbyGames to review detected games and finish store setup.";
            }
            catch(Exception ex){MessageBox.Show(this,ex.Message,"BobbyGames Setup",MessageBoxButtons.OK,MessageBoxIcon.Error);status.Text="Setup stopped; review the message and retry.";pages.Enabled=true;}
            finally{working=false;if(!complete)UpdatePage();}
        }
        private void Open(bool full){try{Installer.Launch(installedRoot,full);Close();}catch(Exception ex){MessageBox.Show(this,ex.Message,"BobbyGames");}}
    }
}
