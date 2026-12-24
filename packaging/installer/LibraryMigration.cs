using System;
using System.IO;
using System.Linq;

namespace BobbyGames.Setup
{
    // Filesystem-only migration logic, shared with regression fixtures.
    internal static class LibraryMigration
    {
        internal static bool IsLibrary(string path) => !string.IsNullOrWhiteSpace(path)
            && Directory.Exists(path) && File.Exists(Path.Combine(path, "database.json"));

        // Accept the actual database directory or its Playnite/BobbyGames parent.
        internal static string Resolve(string value, Func<string,string> detectAt)
        {
            if(string.IsNullOrWhiteSpace(value))
                throw new IOException("Select a source library folder to copy.");
            var expanded=Environment.ExpandEnvironmentVariables(value.Trim().Trim('"'));
            if(!Path.IsPathRooted(expanded))
                throw new IOException("Source library: choose an absolute folder path: "+value);
            var path=Path.GetFullPath(expanded);
            if(IsLibrary(path))return path;
            var candidate=detectAt(path);
            if(IsLibrary(candidate))return Path.GetFullPath(candidate);
            throw new IOException("Source library not found at: "+path+
                "\nSelect the Playnite data folder or its library folder containing database.json. The source can and should contain your existing games.");
        }

        internal static void CopyTree(string source,string dest)
        {
            if((File.GetAttributes(source)&FileAttributes.ReparsePoint)!=0)
                throw new IOException("Library contains a linked folder: "+source);
            if(Directory.Exists(dest)||File.Exists(dest))
                throw new IOException("Library copy destination already exists: "+dest);
            Directory.CreateDirectory(dest);
            foreach(var file in Directory.GetFiles(source))
            {
                if((File.GetAttributes(file)&FileAttributes.ReparsePoint)!=0)
                    throw new IOException("Library contains a linked file: "+file);
                File.Copy(file,Path.Combine(dest,Path.GetFileName(file)),false);
            }
            foreach(var dir in Directory.GetDirectories(source))CopyTree(dir,Path.Combine(dest,Path.GetFileName(dir)));
        }

        internal static bool IsOccupied(string path) => File.Exists(path)||
            Directory.Exists(path)&&Directory.EnumerateFileSystemEntries(path).Any();

        internal static string AvailableSibling(string path)
        {
            if(!IsOccupied(path))return path;
            var candidate=path+"-New";
            for(int i=2;IsOccupied(candidate);i++)candidate=path+"-New-"+i;
            return candidate;
        }
    }
}
