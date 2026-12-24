using System;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

namespace BobbyGames.Setup
{
    // WinForms folder browser is single-select on .NET 4.6.2. This picker
    // supports multi-select siblings and navigating to other parent folders.
    internal sealed class MultiFolderPicker : Form
    {
        private readonly TextBox path;
        private readonly ListBox folders;
        private readonly Label info;
        private string current;
        private sealed class FolderEntry
        {
            internal string FullPath {get;}
            internal FolderEntry(string path){FullPath=path;}
            public override string ToString()=>Path.GetFileName(FullPath);
        }
        internal string[] SelectedFolders {get;private set;}=new string[0];
        internal MultiFolderPicker(string initial)
        {
            Text="Choose discovery folders"; StartPosition=FormStartPosition.CenterParent;
            AutoScaleMode=AutoScaleMode.Dpi; Font=new Font("Segoe UI",10); ClientSize=new Size(680,475);
            FormBorderStyle=FormBorderStyle.FixedDialog; MaximizeBox=false; MinimizeBox=false;
            var hint=new Label{Text="Navigate to a parent folder, then Ctrl-click multiple folders or Shift-click a range.",Location=new Point(14,12),Size=new Size(652,40)};Controls.Add(hint);
            path=new TextBox{Location=new Point(14,57),Size=new Size(480,28)};Controls.Add(path);
            Button("Go",500,54,76,31,()=>Navigate(path.Text));
            Button("Browse…",582,54,84,31,()=>{using(var d=new FolderBrowserDialog{Description="Choose a parent folder",SelectedPath=current,ShowNewFolderButton=false})if(d.ShowDialog(this)==DialogResult.OK)Navigate(d.SelectedPath);});
            Button("Up one level",14,94,128,32,()=>{var p=current==null?null:Directory.GetParent(current);if(p!=null)Navigate(p.FullName);});
            Button("Open selected folder",150,94,178,32,()=>{if(folders.SelectedItems.Count==1)Navigate(((FolderEntry)folders.SelectedItem).FullPath);});
            folders=new ListBox{Location=new Point(14,136),Size=new Size(652,252),SelectionMode=SelectionMode.MultiExtended,HorizontalScrollbar=true};Controls.Add(folders);
            folders.DoubleClick+=(_,__)=>{if(folders.SelectedItems.Count==1)Navigate(((FolderEntry)folders.SelectedItem).FullPath);};
            info=new Label{Location=new Point(14,391),Size=new Size(652,24),Text="Select one or more subfolders."};Controls.Add(info);
            folders.SelectedIndexChanged+=(_,__)=>info.Text=folders.SelectedItems.Count+" selected — Ctrl-click to select more.";
            Button("Add current folder",14,427,155,34,()=>Finish(new[]{current}));
            Button("Add selected folders",308,427,200,34,()=>Finish(folders.SelectedItems.Cast<FolderEntry>().Select(f=>f.FullPath).ToArray()));
            var cancel=Button("Cancel",516,427,150,34,()=>{DialogResult=DialogResult.Cancel;Close();});CancelButton=cancel;
            path.KeyDown+=(_,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Navigate(path.Text);}};
            Navigate(Directory.Exists(initial)?initial:Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        }
        private Button Button(string title,int x,int y,int w,int h,Action action)
        {var b=new Button{Text=title,Location=new Point(x,y),Size=new Size(w,h)};b.Click+=(_,__)=>action();Controls.Add(b);return b;}
        private void Navigate(string directory)
        {
            try
            {
                var full=Path.GetFullPath(directory.Trim());
                var dirs=Directory.GetDirectories(full).OrderBy(x=>x,StringComparer.OrdinalIgnoreCase).ToArray();
                current=full;path.Text=full;folders.Items.Clear();folders.Items.AddRange(dirs.Select(d=>new FolderEntry(d)).ToArray());info.Text="Select one or more subfolders, or add the current folder.";
            }
            catch(Exception ex){MessageBox.Show(this,"Cannot open folder: "+ex.Message,"Choose discovery folders",MessageBoxButtons.OK,MessageBoxIcon.Information);}
        }
        private void Finish(string[] paths)
        {
            if(paths.Length==0||paths.Any(x=>!Directory.Exists(x))){MessageBox.Show(this,"Choose at least one existing folder.");return;}
            SelectedFolders=paths;DialogResult=DialogResult.OK;Close();
        }
    }
}
