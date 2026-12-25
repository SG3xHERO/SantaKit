using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace SantaKitApp
{
    /// <summary>A mod in the game's Mods folder.</summary>
    public class InstalledMod
    {
        public string Id, Name, Version, Author, Description, Category;
        public bool On, Code;
    }

    /// <summary>The game's folder and what is in it. Nothing here shows a window, so it can be tested on any folder.</summary>
    public class Game
    {
        public const string Exe = "Long Live Santa.exe", AppId = "763410";
        public readonly string Folder;
        public Game(string folder) { Folder = folder; }

        public string ModsDir { get { return Path.Combine(Folder, "Mods"); } }
        string KitDll { get { return Path.Combine(Folder, @"BepInEx\plugins\SantaKit.dll"); } }
        string Loader { get { return Path.Combine(Folder, "winhttp.dll"); } }
        string OffFile { get { return Path.Combine(Folder, @"BepInEx\SantaKit\off.txt"); } }
        string ListFile { get { return Path.Combine(Folder, @"BepInEx\SantaKit\installed.txt"); } }
        string VersionFile { get { return Path.Combine(Folder, @"BepInEx\SantaKit\version.txt"); } }

        public static bool Is(string folder) { return !string.IsNullOrEmpty(folder) && File.Exists(Path.Combine(folder, Exe)); }

        /// <summary>Steam lists its library folders in one file.</summary>
        public static string Find()
        {
            var steam = new List<string>();
            foreach (var key in new[] { @"HKEY_LOCAL_MACHINE\SOFTWARE\WOW6432Node\Valve\Steam|InstallPath", @"HKEY_CURRENT_USER\Software\Valve\Steam|SteamPath" })
            {
                var p = Registry.GetValue(key.Split('|')[0], key.Split('|')[1], null) as string;
                if (p != null) steam.Add(p.Replace('/', '\\'));
            }
            foreach (var s in steam.ToArray())
            {
                var file = Path.Combine(s, @"steamapps\libraryfolders.vdf");
                if (File.Exists(file)) steam.AddRange(Libraries(File.ReadAllText(file)));
            }
            return steam.Select(s => Path.Combine(s, @"steamapps\common\Long Live Santa")).FirstOrDefault(Is);
        }

        public static IEnumerable<string> Libraries(string vdf)
        {
            return Regex.Matches(vdf, "\"path\"\\s+\"([^\"]+)\"").Cast<Match>().Select(m => m.Groups[1].Value.Replace(@"\\", @"\"));
        }

        public bool Installed { get { return File.Exists(KitDll); } }

        public string Version
        {
            get
            {
                if (!Installed) return null;
                if (File.Exists(VersionFile)) return File.ReadAllText(VersionFile).Trim();
                return "0.0.0"; // put there by hand
            }
        }

        public bool Running
        {
            get { return Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Exe)).Any(p => { try { return p.MainModule.FileName.StartsWith(Folder, StringComparison.OrdinalIgnoreCase); } catch { return true; } }); }
        }

        void NeedClosed() { if (Running) throw new InvalidOperationException("Close the game first."); }

        /// <summary>Unity loads winhttp.dll, and that loads SantaKit. Without it the game is the original.</summary>
        public bool On
        {
            get { return File.Exists(Loader); }
            set
            {
                if (value == On) return;
                NeedClosed();
                if (value) File.Move(Loader + ".off", Loader);
                else
                {
                    File.Delete(Loader + ".off");
                    File.Move(Loader, Loader + ".off");
                }
            }
        }

        // ---- installing ----
        /// <summary>Puts a release into the game. Files are first written next to the old ones, so a full disk leaves the old version working.</summary>
        public void Install(byte[] zip, string version)
        {
            NeedClosed();
            bool wasOff = Installed && !On;
            var files = Unzip(zip, 200 << 20);
            if (!files.ContainsKey("BepInEx/plugins/SantaKit.dll") || !files.ContainsKey("winhttp.dll")) throw new InvalidDataException("That is not a SantaKit release.");
            var old = File.Exists(ListFile) ? File.ReadAllLines(ListFile) : new string[0];
            var fresh = new List<string>();
            try
            {
                foreach (var f in files)
                {
                    var to = Inside(Folder, f.Key);
                    Directory.CreateDirectory(Path.GetDirectoryName(to));
                    File.WriteAllBytes(to + ".new", f.Value);
                    fresh.Add(to);
                }
                foreach (var to in fresh)
                {
                    File.Delete(to);
                    File.Move(to + ".new", to);
                }
            }
            finally { foreach (var to in fresh) if (File.Exists(to + ".new")) File.Delete(to + ".new"); }
            foreach (var gone in old.Where(o => o.Length > 0 && !files.ContainsKey(o))) DeleteFile(gone);
            Directory.CreateDirectory(Path.GetDirectoryName(ListFile));
            File.WriteAllLines(ListFile, files.Keys.OrderBy(k => k, StringComparer.Ordinal).ToArray());
            File.WriteAllText(VersionFile, version);
            if (wasOff) On = false;
        }

        /// <summary>Takes out what Install put in, and nothing else.</summary>
        public void Remove()
        {
            NeedClosed();
            if (!On && File.Exists(Loader + ".off")) File.Delete(Loader + ".off");
            var list = File.Exists(ListFile) ? File.ReadAllLines(ListFile) : new[] { "winhttp.dll", "doorstop_config.ini", "BepInEx/plugins/SantaKit.dll" };
            foreach (var f in list) if (f.Length > 0) DeleteFile(f);
            foreach (var f in new[] { ListFile, VersionFile }) File.Delete(f);
        }

        void DeleteFile(string name)
        {
            var full = Inside(Folder, name);
            if (File.Exists(full)) File.Delete(full);
            for (var d = Path.GetDirectoryName(full); d.Length > Folder.Length && Directory.Exists(d) && !Directory.EnumerateFileSystemEntries(d).Any(); d = Path.GetDirectoryName(d)) Directory.Delete(d);
        }

        public static string Inside(string folder, string name)
        {
            string root = Path.GetFullPath(folder).TrimEnd('\\') + "\\", full = Path.GetFullPath(Path.Combine(root, name.Replace('/', '\\')));
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException("\"" + name + "\" points outside its folder.");
            return full;
        }

        public static Dictionary<string, byte[]> Unzip(byte[] zip, long most)
        {
            var o = new Dictionary<string, byte[]>(StringComparer.OrdinalIgnoreCase);
            long total = 0;
            using (var z = new ZipArchive(new MemoryStream(zip)))
                foreach (var e in z.Entries)
                {
                    if (e.FullName.EndsWith("/") || e.FullName.EndsWith("\\")) continue;
                    if ((total += e.Length) > most) throw new InvalidDataException("The zip is too large.");
                    var name = e.FullName.Replace('\\', '/');
                    Inside(@"C:\x", name);
                    using (var s = e.Open())
                    using (var m = new MemoryStream())
                    {
                        s.CopyTo(m);
                        o[name] = m.ToArray();
                    }
                }
            return o;
        }

        // ---- mods ----
        static Dictionary<string, object> Info(string json)
        {
            // Mod files may have comments and spare commas.
            json = Regex.Replace(json, "\"(?:\\\\.|[^\"\\\\])*\"|//[^\\n]*|/\\*[\\s\\S]*?\\*/", m => m.Value[0] == '"' ? m.Value : "");
            json = Regex.Replace(json, "\"(?:\\\\.|[^\"\\\\])*\"|,(?=\\s*[\\]}])", m => m.Value == "," ? "" : m.Value);
            return new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json);
        }

        static string Text(Dictionary<string, object> j, string key) { object v; return j.TryGetValue(key, out v) && v != null ? v.ToString() : ""; }

        public List<InstalledMod> Mods()
        {
            var l = new List<InstalledMod>();
            if (!Directory.Exists(ModsDir)) return l;
            var off = new HashSet<string>(File.Exists(OffFile) ? File.ReadAllLines(OffFile) : new string[0]);
            foreach (var d in Directory.GetDirectories(ModsDir))
            {
                var f = Path.Combine(d, "mod.json");
                if (!File.Exists(f)) continue;
                try
                {
                    var j = Info(File.ReadAllText(f));
                    var id = Text(j, "id");
                    l.Add(new InstalledMod { Id = id, Name = Text(j, "name"), Version = Text(j, "version"), Author = Text(j, "author"), Description = Text(j, "description"), Category = Text(j, "category"),
                        Code = Text(j, "entry") != "", On = !off.Contains(id) });
                }
                catch (Exception) { l.Add(new InstalledMod { Id = Path.GetFileName(d), Name = Path.GetFileName(d), Description = "Its mod.json cannot be read.", Category = "Broken" }); }
            }
            return l.OrderBy(m => m.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public bool ComesWithKit(string id) { return File.Exists(ListFile) && File.ReadAllLines(ListFile).Contains("Mods/" + id + "/mod.json"); }

        public void Switch(string id, bool on)
        {
            NeedClosed(); // the game writes this file when it closes
            var off = File.Exists(OffFile) ? File.ReadAllLines(OffFile).Where(l => l.Length > 0 && l != id).ToList() : new List<string>();
            if (!on) off.Add(id);
            Directory.CreateDirectory(Path.GetDirectoryName(OffFile));
            File.WriteAllLines(OffFile, off.ToArray());
        }

        /// <summary>Adds one mod from a zip and returns its id. With an id, only that mod is accepted.</summary>
        public string Add(byte[] zip, string only)
        {
            var files = Unzip(zip, 100 << 20);
            var first = files.Keys.Where(k => k == "mod.json" || k.EndsWith("/mod.json")).OrderBy(k => k.Length).FirstOrDefault();
            if (first == null) throw new InvalidDataException("There is no mod in that zip.");
            var root = first.Substring(0, first.Length - "mod.json".Length);
            var id = Text(Info(Encoding.UTF8.GetString(files[first])), "id");
            if (!Regex.IsMatch(id, "^[a-z0-9]+(-[a-z0-9]+)*$") || id.Length > 60) throw new InvalidDataException("The mod has no proper id.");
            if (only != null && only != id) throw new InvalidDataException("The zip holds " + id + ", not " + only + ".");
            string to = Path.Combine(ModsDir, id), fresh = Path.Combine(Folder, @"BepInEx\SantaKit\incoming");
            if (Directory.Exists(fresh)) Directory.Delete(fresh, true);
            foreach (var f in files.Where(f => f.Key.StartsWith(root, StringComparison.Ordinal)))
            {
                var path = Inside(fresh, f.Key.Substring(root.Length));
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                File.WriteAllBytes(path, f.Value);
            }
            Directory.CreateDirectory(ModsDir);
            // File by file, so that the running game sees changes and nothing else in the folder is lost while it runs.
            var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var f in Directory.GetFiles(fresh, "*", SearchOption.AllDirectories))
            {
                var name = f.Substring(fresh.Length + 1);
                keep.Add(name);
                var target = Path.Combine(to, name);
                Directory.CreateDirectory(Path.GetDirectoryName(target));
                if (File.Exists(target) && File.ReadAllBytes(target).SequenceEqual(File.ReadAllBytes(f))) continue;
                File.Copy(f, target, true);
            }
            foreach (var f in Directory.GetFiles(to, "*", SearchOption.AllDirectories)) if (!keep.Contains(f.Substring(to.Length + 1))) File.Delete(f);
            Directory.Delete(fresh, true);
            return id;
        }

        string DirOf(string id)
        {
            if (!Regex.IsMatch(id ?? "", "^[a-z0-9]+(-[a-z0-9]+)*$")) throw new InvalidDataException("That is not a mod id.");
            return Path.Combine(ModsDir, id);
        }

        public void Delete(string id)
        {
            NeedClosed();
            Directory.Delete(DirOf(id), true);
        }

        public byte[] Zip(string id)
        {
            var dir = DirOf(id);
            var m = new MemoryStream();
            using (var z = new ZipArchive(m, ZipArchiveMode.Create, true))
                foreach (var f in Directory.GetFiles(dir, "*", SearchOption.AllDirectories))
                    using (var s = z.CreateEntry(id + "/" + f.Substring(dir.Length + 1).Replace('\\', '/')).Open())
                    {
                        var b = File.ReadAllBytes(f);
                        s.Write(b, 0, b.Length);
                    }
            return m.ToArray();
        }

        public static string Sha256(byte[] b)
        {
            using (var h = SHA256.Create()) return BitConverter.ToString(h.ComputeHash(b)).Replace("-", "").ToLowerInvariant();
        }

        public static bool Newer(string a, string b)
        {
            Version x, y;
            return System.Version.TryParse(a, out x) && System.Version.TryParse(b ?? "0.0.0", out y) && x > y;
        }
    }
}
