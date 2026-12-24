using BobbyGames;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

namespace BobbyGames.ScannerAddon
{
    internal static class ShortcutReader
    {
        public static SmartScanResult Scan(string root, CancellationToken token)
        {
            var result = new SmartScanResult();
            root = Path.GetFullPath(root);
            if (!Directory.Exists(root) || string.Equals(root.TrimEnd(Path.DirectorySeparatorChar),Path.GetPathRoot(root).TrimEnd(Path.DirectorySeparatorChar),StringComparison.OrdinalIgnoreCase))
            { result.Complete=false; return result; }
            object shell = null;
            try
            {
                shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                Walk(root,root,shell,result,token,0);
            }
            catch (Exception ex) when (!(ex is OperationCanceledException)) { result.Complete=false; }
            finally { if(shell!=null && Marshal.IsComObject(shell)) Marshal.ReleaseComObject(shell); }
            return result;
        }
        private static void Walk(string directory,string root,object shell,SmartScanResult result,CancellationToken token,int depth)
        {
            token.ThrowIfCancellationRequested();
            if(depth>5){result.Complete=false;return;}
            try
            {
                if((File.GetAttributes(directory)&FileAttributes.ReparsePoint)!=0) {result.Complete=false;return;}
                foreach(var file in Directory.GetFiles(directory,"*.lnk"))
                {
                    token.ThrowIfCancellationRequested();
                    object link=null;
                    try
                    {
                        link=((dynamic)shell).CreateShortcut(file);
                        var path=Environment.ExpandEnvironmentVariables((string)((dynamic)link).TargetPath);
                        if(!Path.IsPathRooted(path) || !Path.GetExtension(path).Equals(".exe",StringComparison.OrdinalIgnoreCase) ||
                            !File.Exists(path) || SmartGameScanner.IsExcluded(path)) { result.Excluded++;continue; }
                        var category=directory==root?null:new DirectoryInfo(directory).Name;
                        result.Candidates.Add(new SmartGameCandidate { Name=Path.GetFileNameWithoutExtension(file), Path=path, IdentityPath=path,
                            InstallFolder=Path.GetDirectoryName(path), Category=category, Arguments=(string)((dynamic)link).Arguments,
                            WorkingDir=(string)((dynamic)link).WorkingDirectory, Kind=DiscoveryKind.Shortcut, Evidence="Explicit Windows shortcut; verify target before importing",Recommended=false,Score=50 });
                    }
                    catch(Exception ex) when(!(ex is OperationCanceledException)){result.Excluded++;}
                    finally{if(link!=null && Marshal.IsComObject(link))Marshal.ReleaseComObject(link);}
                }
                foreach(var child in Directory.GetDirectories(directory)) Walk(child,root,shell,result,token,depth+1);
            }
            catch(IOException){result.Complete=false;}catch(UnauthorizedAccessException){result.Complete=false;}
        }
    }
}
