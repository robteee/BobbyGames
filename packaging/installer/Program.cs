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
                var installedLauncher = File.Exists(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, Installer.Marker));
                if (installedLauncher && args.Length == 0)
                {
                    Installer.Launch(AppDomain.CurrentDomain.BaseDirectory, false);
                    return;
                }
                if (args.Length > 0)
                {
                    if (!installedLauncher || args.Length != 1 || (args[0] != "--desktop" && args[0] != "--fullscreen"))
                        throw new InvalidOperationException("Run BobbyGames Setup without arguments to install.");
                    Installer.Launch(AppDomain.CurrentDomain.BaseDirectory, args[0] == "--fullscreen");
                    return;
                }
                using (var mutex = new Mutex(true, @"Local\RobHoldings.BobbyGames.Setup", out bool created))
                {
                    if (!created) throw new InvalidOperationException("BobbyGames Setup is already open.");
                    Application.Run(new SetupForm());
                }
            }
            catch (Exception ex) { MessageBox.Show(ex.Message, "BobbyGames", MessageBoxButtons.OK, MessageBoxIcon.Error); }
        }
    }

    internal static class Installer
    {
        internal const string Version = "0.2.0";
        internal const string Marker = "BobbyGames.install";
        private const string EngineUrl = "https://github.com/JosefNemec/Playnite/releases/download/10.67/10.67.7z";
        private const string EngineSha = "D92495A3AB665B0D2268329BB5524320F8C4C82E5DDA823EAD6D3D4743361071";
        private const string ThemeSuffix = "_0a873d01-06f5-4558-b125-57c0c1a8efa0";
        internal static string Destination => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Rob Holdings", "BobbyGames");
        internal static bool IsInstalled => File.Exists(Path.Combine(Destination, Marker))
            && File.Exists(Path.Combine(Destination, "BobbyGames.exe"))
            && File.Exists(Path.Combine(Destination, "Playnite.DesktopApp.exe"))
            && File.Exists(Path.Combine(Destination, "Playnite.FullscreenApp.exe"));

        internal static async Task InstallAsync(bool desktopShortcut, Action<string, int> progress)
        {
            if (IsInstalled)
            {
                CreateShortcuts(desktopShortcut);
                progress("BobbyGames is ready.", 100);
                return;
            }
            if (Directory.Exists(Destination))
                throw new IOException("The BobbyGames destination already exists but is not a complete installation. Setup will not overwrite it or risk losing your library.");
            var parent = Path.GetDirectoryName(Destination);
            Directory.CreateDirectory(parent);
            var stage = Path.Combine(parent, ".BobbyGames-setup-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(stage);
            try
            {
                var archive = Path.Combine(stage, "engine.7z");
                var unpacked = Path.Combine(stage, "engine");
                Directory.CreateDirectory(unpacked);
                progress("Downloading the official Playnite 10.67 engine (139 MB)…", 0);
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                using (var client = new WebClient())
                {
                    client.Headers[HttpRequestHeader.UserAgent] = "BobbyGamesSetup/0.2.0";
                    client.DownloadProgressChanged += (_, e) => progress("Downloading engine… " + e.ProgressPercentage + "%", e.ProgressPercentage * 70 / 100);
                    await client.DownloadFileTaskAsync(new Uri(EngineUrl), archive);
                }
                progress("Verifying the engine download…", 72);
                await Task.Run(() =>
                {
                    using (var sha = SHA256.Create())
                    using (var stream = File.OpenRead(archive))
                    {
                        var actual = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
                        if (!string.Equals(actual, EngineSha, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("Engine SHA-256 verification failed. Nothing was installed.");
                    }
                });
                progress("Extracting verified game-library engine…", 80);
                var engine = await Task.Run(() =>
                {
                    ExtractEngine(archive, unpacked);
                    var launchers = Directory.GetFiles(unpacked, "Playnite.DesktopApp.exe", SearchOption.AllDirectories);
                    if (launchers.Length != 1) throw new InvalidDataException("Unexpected portable engine layout.");
                    var root = Path.GetDirectoryName(launchers[0]);
                    foreach (var required in new[] { "Playnite.FullscreenApp.exe", "Playnite.SDK.dll", "Playnite.dll" })
                        if (!File.Exists(Path.Combine(root, required))) throw new InvalidDataException("Missing engine file: " + required);
                    if (File.Exists(Path.Combine(root, "unins000.exe"))) throw new InvalidDataException("The engine is not portable.");
                    return root;
                });
                progress("Installing BobbyGames scanner and themes…", 90);
                await Task.Run(() =>
                {
                    UnpackResource("Scanner.zip", Path.Combine(engine, "Extensions", "BobbyGamesScanner"));
                    UnpackResource("Desktop.zip", Path.Combine(engine, "Themes", "Desktop", "BobbyGames"));
                    UnpackResource("Fullscreen.zip", Path.Combine(engine, "Themes", "Fullscreen", "BobbyGames"));
                    // Fresh portable config only: do not access or change the user's regular Playnite.
                    // Keep the normal desktop onboarding wizard for optional store integrations.
                    WriteJson(Path.Combine(engine, "config.json"), new Dictionary<string, object>
                    {
                        ["Version"] = 7,
                        ["Theme"] = "BobbyGames_Desktop" + ThemeSuffix,
                        ["CheckForProgramUpdates"] = 3
                    });
                    WriteJson(Path.Combine(engine, "fullscreenConfig.json"), new Dictionary<string, object>
                    {
                        ["Theme"] = "BobbyGames_Fullscreen" + ThemeSuffix,
                        ["BackgroundVolume"] = 0
                    });
                    CopyResource("README.txt", Path.Combine(engine, "BobbyGames-README.txt"));
                    CopyResource("LICENSE.md", Path.Combine(engine, "BobbyGames-LICENSE.md"));
                    File.Copy(Assembly.GetExecutingAssembly().Location, Path.Combine(engine, "BobbyGames.exe"), false);
                    File.WriteAllText(Path.Combine(engine, Marker), "Rob Holdings | BobbyGames " + Version);
                    if (Directory.Exists(Destination)) throw new IOException("The destination appeared during installation. No files were overwritten.");
                    Directory.Move(engine, Destination);
                });
                progress("Creating Start menu shortcuts…", 97);
                CreateShortcuts(desktopShortcut);
                progress("BobbyGames is ready.", 100);
            }
            finally
            {
                try { if (Directory.Exists(stage)) Directory.Delete(stage, true); } catch { /* Never delete anything outside our own temporary directory. */ }
            }
        }

        private static void WriteJson(string path, object data)
        {
            // A verified fresh official portable archive has no user settings. Fail safely otherwise.
            using (var file = new FileStream(path, FileMode.CreateNew))
            using (var writer = new StreamWriter(file, new UTF8Encoding(false)))
                writer.Write(new JavaScriptSerializer().Serialize(data));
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

        internal static void CreateShortcuts(bool desktopShortcut)
        {
            var start = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Rob Holdings");
            Directory.CreateDirectory(start);
            var launcher = Path.Combine(Destination, "BobbyGames.exe");
            Shortcut(Path.Combine(start, "BobbyGames.lnk"), launcher, "--desktop");
            Shortcut(Path.Combine(start, "BobbyGames Fullscreen.lnk"), launcher, "--fullscreen");
            Shortcut(Path.Combine(start, "BobbyGames Setup Guide.lnk"), Path.Combine(Destination, "BobbyGames-README.txt"), "");
            if (desktopShortcut)
                Shortcut(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "BobbyGames.lnk"), launcher, "--desktop");
        }

        private static void Shortcut(string path, string target, string args)
        {
            var type = Type.GetTypeFromProgID("WScript.Shell");
            if (type == null) throw new InvalidOperationException("Windows shortcut service is unavailable.");
            dynamic shell = Activator.CreateInstance(type);
            dynamic link = shell.CreateShortcut(path);
            link.TargetPath = target;
            link.Arguments = args;
            link.WorkingDirectory = Path.GetDirectoryName(target);
            link.IconLocation = Path.Combine(Destination, "BobbyGames.exe") + ",0";
            link.Description = args == "--fullscreen" ? "BobbyGames controller and TV mode" : args == "" ? "BobbyGames setup and first-run guide" : "BobbyGames game library";
            link.Save();
        }

        internal static void Launch(string root, bool fullscreen)
        {
            root = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar);
            if (!File.Exists(Path.Combine(root, Marker))) throw new InvalidOperationException("Run BobbyGames Setup first.");
            foreach (var name in new[] { "Playnite.DesktopApp", "Playnite.FullscreenApp" })
                foreach (var process in Process.GetProcessesByName(name))
                    using (process)
                    {
                        string path;
                        try { path = Path.GetDirectoryName(process.MainModule.FileName); }
                        catch { throw new InvalidOperationException("Close any other running Playnite instance before opening BobbyGames."); }
                        if (!string.Equals(path, root, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidOperationException("Regular Playnite (or an older BobbyGames preview) is currently running. Exit it from its menu or tray, then open BobbyGames. No program was closed automatically.");
                    }
            if (fullscreen)
            {
                var config = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(File.ReadAllText(Path.Combine(root, "config.json")));
                if (!config.TryGetValue("FirstTimeWizardComplete", out var done) || !(done is bool completed) || !completed)
                {
                    MessageBox.Show("Finish the optional first-run store setup in desktop mode first. BobbyGames will open in desktop mode now.", "BobbyGames", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    fullscreen = false;
                }
            }
            var engine = Path.Combine(root, fullscreen ? "Playnite.FullscreenApp.exe" : "Playnite.DesktopApp.exe");
            if (!File.Exists(engine)) throw new FileNotFoundException("The installed engine is missing. Your library has not been changed.");
            Process.Start(new ProcessStartInfo(engine, fullscreen ? "--startfullscreen" : "--startdesktop") { WorkingDirectory = root, UseShellExecute = true });
        }
    }

    internal sealed class SetupForm : Form
    {
        private readonly Label status;
        private readonly ProgressBar progress;
        private readonly Button install;
        private readonly Button open;
        private readonly Button fullscreen;
        private readonly CheckBox shortcut;
        private bool working;
        private static readonly Color Mint = Color.FromArgb(117, 240, 189);
        private static readonly Color Dark = Color.FromArgb(23, 34, 41);

        internal SetupForm()
        {
            Text = "Rob Holdings | BobbyGames Setup v0.2";
            Icon = Icon.ExtractAssociatedIcon(Assembly.GetExecutingAssembly().Location);
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(570, 385);
            MinimumSize = new Size(570, 425);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            BackColor = Dark;
            ForeColor = Color.WhiteSmoke;
            Font = new Font("Segoe UI", 10f);
            var brand = MakeLabel("ROB HOLDINGS   /   BOBBYOS", 24, 21, 520, 22, 10f, Mint);
            var title = MakeLabel("BobbyGames", 24, 49, 520, 48, 28f, Color.White);
            var version = MakeLabel("v0.2  •  Windows installer", 26, 105, 520, 26, 11f, Mint);
            MakeLabel("Installs your game library, smart scanner and controller-friendly themes. Your existing Playnite installation stays untouched.", 26, 146, 517, 62, 11f, Color.WhiteSmoke);
            shortcut = new CheckBox { Text = "Create a desktop shortcut", Location = new Point(26, 217), Size = new Size(510, 28), Checked = true, ForeColor = Color.WhiteSmoke };
            Controls.Add(shortcut);
            status = MakeLabel("Ready to install. Internet is required for the engine download.", 26, 250, 517, 45, 10f, Color.Gainsboro);
            progress = new ProgressBar { Location = new Point(26, 296), Size = new Size(517, 12) };
            Controls.Add(progress);
            install = MakeButton("Install BobbyGames", 26, 326, 245, Mint, Dark);
            install.Click += async (_, __) => await RunInstall();
            open = MakeButton("Open BobbyGames", 26, 326, 245, Mint, Dark);
            open.Click += (_, __) => Open(false);
            fullscreen = MakeButton("Open fullscreen", 286, 326, 257, Color.FromArgb(49, 66, 74), Color.White);
            fullscreen.Click += (_, __) => Open(true);
            open.Visible = fullscreen.Visible = false;
            FormClosing += (_, e) => { if (working) e.Cancel = true; };
            if (Installer.IsInstalled)
            {
                status.Text = "Already installed. Click below to recreate shortcuts and open BobbyGames.";
                install.Text = "Recreate shortcuts";
                // Re-running Setup is nondestructive; use Start menu to launch normally.
            }
        }

        private Label MakeLabel(string text, int x, int y, int width, int height, float size, Color color)
        {
            var label = new Label { Text = text, Location = new Point(x, y), Size = new Size(width, height), ForeColor = color, Font = new Font("Segoe UI", size) };
            Controls.Add(label);
            return label;
        }

        private Button MakeButton(string text, int x, int y, int width, Color bg, Color fg)
        {
            var b = new Button { Text = text, Location = new Point(x, y), Size = new Size(width, 40), BackColor = bg, ForeColor = fg, FlatStyle = FlatStyle.Flat, Font = new Font("Segoe UI Semibold", 10.5f) };
            b.FlatAppearance.BorderSize = 0;
            Controls.Add(b);
            return b;
        }

        private async Task RunInstall()
        {
            working = true;
            install.Enabled = shortcut.Enabled = false;
            try
            {
                await Installer.InstallAsync(shortcut.Checked, (message, percent) =>
                {
                    status.Text = message;
                    progress.Value = Math.Max(0, Math.Min(100, percent));
                });
                install.Visible = false;
                open.Visible = fullscreen.Visible = true;
                status.Text = "Installed. Open BobbyGames first to configure your library.";
            }
            catch (Exception ex)
            {
                status.Text = "Setup did not finish. See the message and retry.";
                MessageBox.Show(this, ex.Message, "BobbyGames Setup", MessageBoxButtons.OK, MessageBoxIcon.Error);
                install.Enabled = shortcut.Enabled = true;
            }
            finally { working = false; }
        }

        private void Open(bool fullscreenMode)
        {
            try
            {
                Installer.Launch(Installer.Destination, fullscreenMode);
                Close();
            }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "BobbyGames", MessageBoxButtons.OK, MessageBoxIcon.Information); }
        }
    }
}
