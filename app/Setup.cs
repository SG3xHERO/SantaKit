using System;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Windows;
using Microsoft.Win32;

namespace SantaKitApp
{
    /// <summary>Puts this program on the PC: one file, for this user only, so Windows does not need an administrator.</summary>
    public static class Setup
    {
        const string Uninst = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\SantaKit", Link = @"Software\Classes\santakit", Own = @"Software\SantaKit";
        static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\SantaKit"), Exe = Path.Combine(Dir, "SantaKit.exe");
        static readonly string Shortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "SantaKit.lnk");
        static string Me { get { return Assembly.GetExecutingAssembly().Location; } }

        public static string Version { get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); } }

        /// <summary>The game's folder, when it was chosen or used before.</summary>
        public static string Folder
        {
            get { using (var k = Registry.CurrentUser.OpenSubKey(Own)) return k == null ? null : k.GetValue("Game") as string; }
            set { using (var k = Registry.CurrentUser.CreateSubKey(Own)) k.SetValue("Game", value); }
        }

        /// <summary>Whether this is the installed program, and not the one in the Downloads folder.</summary>
        public static bool Here { get { return string.Equals(Me, Exe, StringComparison.OrdinalIgnoreCase); } }

        public static bool Auto
        {
            get { using (var k = Registry.CurrentUser.OpenSubKey(Own)) return k == null || !Equals(k.GetValue("Updates"), 0); }
            set { using (var k = Registry.CurrentUser.CreateSubKey(Own)) k.SetValue("Updates", value ? 1 : 0, RegistryValueKind.DWord); }
        }

        public static void StartNew() { Process.Start(new ProcessStartInfo(Exe, "--updated") { UseShellExecute = false }); }

        // ---- a Studio that is newer than the one inside this program ----
        static readonly string StudioDir = Path.Combine(Dir, "studio");
        static string StudioMark { get { return Path.Combine(StudioDir, "version.txt"); } }
        public static string StudioVersion { get { return File.Exists(StudioMark) ? File.ReadAllText(StudioMark).Trim() : Version; } }

        public static void InstallStudio(byte[] zip, string version)
        {
            var files = Game.Unzip(zip, 50 << 20);
            if (!files.ContainsKey("index.html")) throw new InvalidDataException("That is not the Studio.");
            string fresh = StudioDir + ".new";
            if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
            foreach (var f in files)
            {
                var to = Game.Inside(fresh, f.Key);
                Directory.CreateDirectory(Path.GetDirectoryName(to));
                File.WriteAllBytes(to, f.Value);
            }
            File.WriteAllText(Path.Combine(fresh, "version.txt"), version);
            if (Directory.Exists(StudioDir)) Directory.Delete(StudioDir, true);
            Directory.Move(fresh, StudioDir);
        }

        public static string StudioFile(string name)
        {
            if (!Game.Newer(StudioVersion, Version)) return null;
            var file = Game.Inside(StudioDir, Uri.UnescapeDataString(name));
            return File.Exists(file) ? file : null;
        }

        /// <summary>Installs this program, or a newer one that was downloaded.</summary>
        public static void Install(byte[] newer)
        {
            Directory.CreateDirectory(Dir);
            var from = Me;
            if (newer != null)
            {
                from = Exe + ".new";
                File.WriteAllBytes(from, newer);
                try { Signature.SamePublisher(Me, from); } catch (Exception) { File.Delete(from); throw; }
            }
            var version = FileVersionInfo.GetVersionInfo(from).ProductVersion; // before the move: Windows remembers the old file under this name
            if (newer != null || !Here)
            {
                // A running program cannot be overwritten, but it can be renamed.
                if (File.Exists(Exe))
                {
                    File.Delete(Exe + ".old");
                    File.Move(Exe, Exe + ".old");
                }
                if (newer != null) File.Move(from, Exe); else File.Copy(Me, Exe);
            }
            using (var k = Registry.CurrentUser.CreateSubKey(Uninst))
            {
                k.SetValue("DisplayName", "SantaKit");
                k.SetValue("DisplayVersion", version);
                k.SetValue("DisplayIcon", Exe);
                k.SetValue("Publisher", "SantaKit");
                k.SetValue("URLInfoAbout", "https://santakit.projectnetworks.co.uk");
                k.SetValue("UninstallString", "\"" + Exe + "\" --uninstall");
                k.SetValue("QuietUninstallString", "\"" + Exe + "\" --uninstall --quiet");
                k.SetValue("EstimatedSize", (int)(new FileInfo(Exe).Length / 1024), RegistryValueKind.DWord);
                k.SetValue("NoModify", 1, RegistryValueKind.DWord);
                k.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
            using (var k = Registry.CurrentUser.CreateSubKey(Link))
            {
                k.SetValue("", "URL:SantaKit");
                k.SetValue("URL Protocol", "");
                using (var c = k.CreateSubKey(@"shell\open\command")) c.SetValue("", "\"" + Exe + "\" \"%1\"");
            }
            dynamic shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
            dynamic link = shell.CreateShortcut(Shortcut);
            link.TargetPath = Exe;
            link.WorkingDirectory = Dir;
            link.Description = "Mods for Long Live Santa!";
            link.Save();
        }

        public static void CleanUp()
        {
            try { File.Delete(Exe + ".old"); } catch (Exception) { }
        }

        public static int Uninstall(bool quiet)
        {
            if (!quiet && MessageBox.Show("Uninstall the SantaKit app?\n\nSantaKit stays in the game. To take it out of the game too, open the app and choose Settings, Remove.", "SantaKit", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return 1;
            foreach (var k in new[] { Uninst, Link, Own }) Registry.CurrentUser.DeleteSubKeyTree(k, false);
            File.Delete(Shortcut);
            // This program is still running, so a small command waits and deletes it.
            if (File.Exists(Exe))
                Process.Start(new ProcessStartInfo("cmd.exe", "/c ping -n 3 127.0.0.1 >nul & del \"" + Exe + "\" \"" + Exe + ".old\" & rmdir /s /q \"" + StudioDir + "\" & rmdir \"" + Dir + "\"") { CreateNoWindow = true, UseShellExecute = false });
            return 0;
        }
    }
}
