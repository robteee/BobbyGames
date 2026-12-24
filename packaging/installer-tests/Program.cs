using BobbyGames.Setup;
using Microsoft.Win32;
using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

internal static class WindowsInstallerTests
{
    private const string RegistryPath=@"Software\Microsoft\Windows\CurrentVersion\Uninstall\RobHoldings.BobbyGames";
    private static int assertions;
    private static void Assert(bool condition,string message)
    {
        if(!condition)throw new Exception(message);
        assertions++;Console.WriteLine("PASS "+message);
    }
    private static T Field<T>(SetupForm form,string name) => (T)typeof(SetupForm).GetField(name,BindingFlags.Instance|BindingFlags.NonPublic).GetValue(form);
    private static InstallOptions Options(SetupForm form) => (InstallOptions)typeof(SetupForm).GetMethod("Options",BindingFlags.Instance|BindingFlags.NonPublic).Invoke(form,new object[]{true});
    private static void Shot(SetupForm form,string file)
    {
        Directory.CreateDirectory("test-screenshots");
        using(var bitmap=new Bitmap(form.Width,form.Height))
        {form.DrawToBitmap(bitmap,new Rectangle(0,0,bitmap.Width,bitmap.Height));bitmap.Save(Path.Combine("test-screenshots",file));}
    }
    [STAThread]
    private static void Main()
    {
        // Only run in an isolated disposable Windows runner, never on a real installed workstation.
        if(Environment.GetEnvironmentVariable("BOBBYGAMES_DISPOSABLE_TEST_USER")!="1")
            throw new InvalidOperationException("Tests require an isolated disposable Windows user.");
        using(var existingKey=Registry.CurrentUser.OpenSubKey(RegistryPath))
            if(existingKey!=null||Installer.ExistingRoot()!=null)throw new IOException("Refusing to run over a real BobbyGames installation.");
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        var temp=Path.Combine(Path.GetTempPath(),"BG-installer-fixture-"+Guid.NewGuid().ToString("N"));
        var root=Path.Combine(temp,"old BobbyGames");
        var profile=Path.Combine(temp,"Playnite");
        var library=Path.Combine(profile,"library");
        Directory.CreateDirectory(library);
        var sourceRecord=Path.Combine(library,"games","game.json");Directory.CreateDirectory(Path.GetDirectoryName(sourceRecord));
        File.WriteAllText(Path.Combine(library,"database.json"),"{\"Version\":7}");
        File.WriteAllText(sourceRecord,"{\"Name\":\"Test game\",\"Playtime\":12345}");
        var fixtureData="";
        try
        {
            // Exercise actual form controls, validation and review using the populated parent.
            using(var form=new SetupForm())
            {
                form.Show();Application.DoEvents();
                Assert(Field<RadioButton>(form,"newInstall").Checked,"no existing install selects New");
                Field<TextBox>(form,"destination").Text=Path.Combine(temp,"new BobbyGames");
                Field<RadioButton>(form,"copy").Checked=true;
                Field<TextBox>(form,"import").Text=profile;
                var plan=Options(form);
                Assert(plan.ImportLibrary==library,"new installation accepts populated Playnite parent");
                Assert(plan.LibraryMode==LibraryMode.Copy,"new copy choice remains selected");
                Shot(form,"01-new-copy.png");
                Field<TabControl>(form,"pages").SelectedIndex=2;Application.DoEvents();
                Assert(Field<TextBox>(form,"review").Text.Contains(library),"review names resolved source");
                Assert(Field<Button>(form,"next").Enabled,"valid copy plan enables Install");
                Shot(form,"02-review.png");
                Field<TabControl>(form,"pages").SelectedIndex=0;
                Field<TextBox>(form,"destination").Text=profile;
                try{Options(form);throw new Exception("occupied program destination accepted");}
                catch(TargetInvocationException ex)
                {Assert(ex.InnerException.Message.Contains("Installation folder")&&ex.InnerException.Message.Contains(profile),"occupied program error identifies field and exact path");}
                Field<TextBox>(form,"destination").Text=Path.Combine(temp,"new BobbyGames");
                Assert(Options(form).ImportLibrary==library,"correcting program folder retains selected source");
                form.Close();
            }

            // Legacy v0.2 fixture: nonfunctional stub engine files, just enough for upgrade detection.
            Directory.CreateDirectory(root);
            foreach(var file in new[]{"BobbyGames.exe","Playnite.DesktopApp.exe","Playnite.FullscreenApp.exe"})
                File.WriteAllText(Path.Combine(root,file),"fixture");
            File.WriteAllText(Path.Combine(root,Installer.Marker),"Rob Holdings | BobbyGames 0.2.0");
            Directory.CreateDirectory(Path.Combine(root,"library"));
            File.WriteAllText(Path.Combine(root,"library","database.json"),"{\"Version\":7}");
            File.WriteAllText(Path.Combine(root,"library","old-game.json"),"prior history");
            using(var key=Registry.CurrentUser.CreateSubKey(RegistryPath))key.SetValue("InstallLocation",root);
            using(var form=new SetupForm())
            {
                form.Show();Application.DoEvents();
                Field<RadioButton>(form,"upgrade").Checked=true;
                Assert(Field<RadioButton>(form,"copy").Enabled,"upgrade leaves Copy enabled");
                Assert(Field<RadioButton>(form,"fresh").Enabled,"upgrade leaves Start fresh enabled");
                Field<RadioButton>(form,"keep").Checked=true;
                var keep=Options(form);
                Assert(keep.Data==root&&keep.LibraryMode==LibraryMode.Keep,"upgrade keep preserves portable data");
                Field<RadioButton>(form,"copy").Checked=true;
                Field<TextBox>(form,"import").Text=library;
                var copy=Options(form);
                fixtureData=copy.Data;
                Assert(copy.Root==root&&copy.Data!=root&&copy.ImportLibrary==library,"upgrade copy uses same program folder and isolated data");
                Field<TabControl>(form,"pages").SelectedIndex=2;Application.DoEvents();
                Assert(Field<TextBox>(form,"review").Text.Contains("previous BobbyGames data will be retained"),"upgrade review discloses old data retention");
                Assert(Field<Button>(form,"next").Enabled,"upgrade copy enables Install");
                Shot(form,"03-upgrade-copy-review.png");
                Field<TabControl>(form,"pages").SelectedIndex=0;
                Field<RadioButton>(form,"fresh").Checked=true;
                Assert(Options(form).LibraryMode==LibraryMode.Fresh,"fresh mode can be selected during upgrade");
                Field<RadioButton>(form,"copy").Checked=true;
                copy=Options(form);
                form.Close();
                // Run actual data preparation and payload upgrade functions; no real games or engine download.
                Installer.PrepareData(copy.Data,copy);
                var stage=Path.Combine(temp,"upgrade-stage");Directory.CreateDirectory(stage);
                Installer.Upgrade(root,stage,copy.Data);
                Assert(Installer.DataRoot(root)==copy.Data,"upgraded launcher links isolated data");
                Assert(File.ReadAllText(Path.Combine(copy.Data,"library","games","game.json"))==File.ReadAllText(sourceRecord),"import preserves playtime and game record bytes");
                Assert(File.ReadAllText(Path.Combine(root,"library","old-game.json"))=="prior history","previous BobbyGames library untouched");
                Assert(File.ReadAllText(sourceRecord).Contains("12345"),"original Playnite fixture unchanged");
                Assert(File.ReadAllText(Path.Combine(copy.Data,"config.json")).Contains("FirstTimeWizardComplete"),"copy settings point at imported library and skip empty-library onboarding");
            }
            Console.WriteLine(assertions+" Windows installer assertions passed.");
        }
        finally
        {
            Registry.CurrentUser.DeleteSubKeyTree(RegistryPath,false);
            if(!string.IsNullOrEmpty(fixtureData)&&Directory.Exists(fixtureData))Directory.Delete(fixtureData,true);
            if(Directory.Exists(temp))Directory.Delete(temp,true);
        }
    }
}
