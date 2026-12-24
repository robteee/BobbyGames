using System;
using System.Linq;
using System.Text;

namespace BobbyGames.Setup
{
    internal enum InstallMode { Unselected, Upgrade, New }
    internal enum LibraryMode { Keep, Fresh, Copy }

    internal sealed class InstallOptions
    {
        internal string Root, Data, PreviousRoot, PreviousData;
        internal InstallMode Mode;
        internal LibraryMode LibraryMode;
        internal bool DesktopShortcut=true, StartShortcuts=true;
        internal string ImportLibrary;
        internal string[] Sources=new string[0];

        internal static string[] MergeFolders(string text,string[] selected)=>text.Split(new[]{'\r','\n'},StringSplitOptions.RemoveEmptyEntries).Concat(selected).Select(x=>x.Trim()).Where(x=>x.Length>0).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();

        internal void ValidateSelection()
        {
            if(Mode==InstallMode.Unselected)throw new InvalidOperationException("Choose an installation mode: Upgrade existing or New installation.");
            if(Mode!=InstallMode.Upgrade&&Mode!=InstallMode.New)
                throw new InvalidOperationException("Choose a valid installation mode.");
            if(Mode==InstallMode.New&&LibraryMode==LibraryMode.Keep)
                throw new InvalidOperationException("A new installation needs its own library. Choose Copy an existing library or Start fresh.");
            if(LibraryMode==LibraryMode.Copy)
            {
                if(string.IsNullOrWhiteSpace(ImportLibrary))
                    throw new InvalidOperationException("Choose the source library folder to copy.");
            }
            else if((LibraryMode!=LibraryMode.Keep&&LibraryMode!=LibraryMode.Fresh)||!string.IsNullOrWhiteSpace(ImportLibrary))
                throw new InvalidOperationException("Choose a library option. Only Copy an existing library accepts a source folder.");
        }

        // Review describes the validated options without inferring them from detected files.
        internal string Describe()
        {
            var b=new StringBuilder();
            b.AppendLine(Mode==InstallMode.Upgrade?"UPGRADE EXISTING INSTALLATION":"NEW INSTALLATION — verified engine download");
            b.AppendLine("Program folder: "+Root).AppendLine("Data folder: "+Data).AppendLine();
            switch(LibraryMode)
            {
                case LibraryMode.Keep: b.AppendLine("Library: Keep existing BobbyGames library, settings and playtime.");break;
                case LibraryMode.Fresh: b.AppendLine("Library: Start fresh — empty library, new settings. No existing library is copied.");break;
                case LibraryMode.Copy: b.AppendLine("Library: Copy selected library (original remains unchanged):").AppendLine(ImportLibrary);break;
            }
            if(Mode==InstallMode.Upgrade&&LibraryMode!=LibraryMode.Keep)
                b.AppendLine().AppendLine("The previous BobbyGames data will be retained at:").AppendLine(PreviousData)
                    .AppendLine("The upgraded app will use the new, separate data folder above.");
            if(Mode==InstallMode.New&&PreviousRoot!=null)
                b.AppendLine().AppendLine("Previous installation and data will be left in place:").AppendLine(PreviousRoot)
                    .AppendLine("Windows Installed apps and selected BobbyGames shortcuts will point to the new installation.");
            b.AppendLine().AppendLine("Desktop shortcut: "+(DesktopShortcut?"Yes":"No")).AppendLine("Start menu shortcuts: "+(StartShortcuts?"Yes":"No"));
            foreach(var entry in new[]{new[]{"I|","Installed game folders"},new[]{"D|","Download/archive folders"},new[]{"S|","Game shortcut folders"}})
            {
                var paths=Sources.Where(x=>x.StartsWith(entry[0],StringComparison.Ordinal)).Select(x=>x.Substring(2)).ToArray();
                b.AppendLine().AppendLine(entry[1]+" ("+paths.Length+"):");
                foreach(var path in paths)b.AppendLine("  "+path);
                if(paths.Length==0)b.AppendLine("  None selected");
            }
            b.AppendLine().AppendLine("No game files or source Playnite library will be modified. Downloads and uncertain matches require review.");
            return b.ToString().TrimEnd();
        }
    }
}
