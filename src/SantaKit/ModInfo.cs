using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace SantaKit
{
    /// <summary>What a mod.json says, plus where the mod is and whether it is switched on.</summary>
    public class ModInfo
    {
        public static readonly string[] Categories = { "Weapons", "Rides", "Maps", "Modes", "Cosmetics", "Gameplay", "Visuals", "Music", "Utility", "Libraries" };
        public string Id, Name, Version, Author, Description, Category, Entry;
        public List<string> Requires = new List<string>();

        /// <summary>True when the mod only changes things for this player. Everything else must match between host and players.</summary>
        public bool ClientOnly;

        /// <summary>Folder the mod's files are in.</summary>
        public string Folder;

        public string Problem;
        public bool Enabled;
        public bool Active { get { return Instance != null; } }
        public SantaMod Instance;
        public bool Downloaded;
        public bool HasCode { get { return Entry != null; } }
        byte[] pack;
        string hash;

        public byte[] Pack
        {
            get
            {
                if (pack == null) pack = ModPack.Build(Folder);
                return pack;
            }
        }

        /// <summary>Fingerprint of every file in the mod. Host and player need the same one.</summary>
        public string Hash { get { return hash ?? (hash = ModPack.Hash(Pack)); } }

        public void Forget()
        {
            pack = null;
            hash = null;
        }

        public static readonly Regex IdRule = new Regex("^[a-z0-9]+(-[a-z0-9]+)*$");

        public static ModInfo Read(string folder)
        {
            var m = new ModInfo { Folder = folder, Id = Path.GetFileName(folder), Name = Path.GetFileName(folder), Version = "?", Author = "",
                Description = "", Category = "Utility" };
            try
            {
                var j = Json.Parse(File.ReadAllText(Path.Combine(folder, "mod.json")), "mod.json");
                string id = j.Text("id", "");
                if (!IdRule.IsMatch(id) || id.Length > 40)
                    throw new FormatException("\"id\" should be lower-case words joined by dashes, like \"candy-cannon\"");
                m.Id = id;
                m.Name = Need(j, "name", 40);
                m.Version = Need(j, "version", 16);
                m.Author = j.Text("author", "");
                m.Description = j.Text("description", "");
                m.Category = j.Text("category", "");
                if (Array.IndexOf(Categories, m.Category) < 0)
                    throw new FormatException("\"category\" should be one of: " + string.Join(", ", Categories));
                m.ClientOnly = j.Flag("clientOnly", false);
                m.Requires = j.Texts("requires");
                m.Entry = j.Text("entry", null);
                int kit = j.Whole("kit", 1);
                if (kit > Kit.ApiVersion)
                    throw new FormatException("needs a newer SantaKit (API " + kit + ", you have " + Kit.ApiVersion + ")");
                if (m.Entry != null && (m.Entry != Path.GetFileName(m.Entry) || !m.Entry.EndsWith(".dll")))
                    throw new FormatException("\"entry\" should be the name of a .dll in the mod's folder");
                if (m.Entry != null && !File.Exists(Path.Combine(folder, m.Entry)))
                    throw new FormatException(m.Entry + " is missing. Has the mod been built?");
                var extra = j.Unread();
                if (extra.Count > 0)
                    Kit.Log.LogWarning(id + "/mod.json: unknown \"" + string.Join("\", \"", extra.ToArray()) + "\"");
            }
            catch (Exception e) { m.Problem = e.Message; }
            return m;
        }

        static string Need(JsonObject j, string key, int max)
        {
            var s = j.Text(key, "");
            if (s.Trim() == "" || s.Length > max)
                throw new FormatException("\"" + key + "\" is missing or longer than " + max + " letters");
            return s;
        }
    }

    /// <summary>Turns a mod folder into one block of bytes and back, so it can be fingerprinted and sent to players.</summary>
    public static class ModPack
    {
        public const int MaxBytes = 20 * 1024 * 1024;
        const int MaxFiles = 400;
        static readonly byte[] Magic = Encoding.ASCII.GetBytes("SKP1");

        // Anything else is left out of the pack and refused when unpacking.
        static readonly string[] Allowed = { ".json", ".dll", ".obj", ".mtl", ".png", ".jpg", ".wav", ".ogg", ".txt", ".md" };

        static bool Ok(string rel)
        {
            if (rel.Length == 0 || rel.Length > 120 || rel.IndexOf('\\') >= 0 || rel.IndexOf(':') >= 0) return false;
            foreach (var part in rel.Split('/'))
                if (part.Length == 0 || part.StartsWith(".") || part.EndsWith(".") || part.EndsWith(" ")
                    || part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || Reserved.IsMatch(part))
                    return false;
            return Array.IndexOf(Allowed, Path.GetExtension(rel).ToLowerInvariant()) >= 0;
        }

        static readonly Regex Reserved = new Regex(@"^(con|prn|aux|nul|com\d|lpt\d)(\.|$)", RegexOptions.IgnoreCase);

        public static byte[] Build(string folder)
        {
            var files = new List<string>();
            Collect(folder, "", files);
            files.Sort(string.CompareOrdinal);
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms, Encoding.UTF8);
            w.Write(Magic);
            w.Write(files.Count);
            foreach (var f in files)
            {
                var b = File.ReadAllBytes(Path.Combine(folder, f.Replace('/', Path.DirectorySeparatorChar)));
                w.Write(f);
                w.Write(b.Length);
                w.Write(b);
                if (ms.Length > MaxBytes) throw new Exception("the mod is over 20 MB");
            }
            w.Flush();
            return ms.ToArray();
        }

        static void Collect(string folder, string rel, List<string> into)
        {
            foreach (var f in Directory.GetFiles(folder))
            {
                string n = rel + Path.GetFileName(f);
                if (Ok(n)) into.Add(n);
            }
            foreach (var d in Directory.GetDirectories(folder))
            {
                string n = Path.GetFileName(d);
                if (n == "src" || n.StartsWith(".")) continue;
                Collect(d, rel + n + "/", into);
            }
        }

        static List<KeyValuePair<string, byte[]>> Files(byte[] pack)
        {
            var r = new BinaryReader(new MemoryStream(pack), Encoding.UTF8);
            var magic = r.ReadBytes(4);
            for (int i = 0; i < 4; i++)
                if (magic.Length != 4 || magic[i] != Magic[i]) throw new Exception("not a mod pack");
            int n = r.ReadInt32();
            if (n < 1 || n > MaxFiles) throw new Exception("bad file count");
            var l = new List<KeyValuePair<string, byte[]>>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < n; i++)
            {
                string name = r.ReadString();
                int size = r.ReadInt32();
                if (!Ok(name) || !seen.Add(name) || size < 0 || size > MaxBytes)
                    throw new Exception("bad file in pack");
                var b = r.ReadBytes(size);
                if (b.Length != size) throw new Exception("pack is cut short");
                l.Add(new KeyValuePair<string, byte[]>(name, b));
            }
            return l;
        }

        /// <summary>True when the pack holds a program. Checked from the files themselves, never from what the sender claims.</summary>
        public static bool ContainsCode(byte[] pack)
        {
            foreach (var f in Files(pack))
                if (f.Key.EndsWith(".dll", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        public static void Extract(byte[] pack, string folder)
        {
            string root = Path.GetFullPath(folder) + Path.DirectorySeparatorChar;
            foreach (var f in Files(pack))
            {
                string p = Path.GetFullPath(Path.Combine(folder, f.Key.Replace('/', Path.DirectorySeparatorChar)));
                if (!p.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new Exception("bad path in pack");
                Directory.CreateDirectory(Path.GetDirectoryName(p));
                File.WriteAllBytes(p, f.Value);
            }
        }

        public static string Hash(byte[] b)
        {
            using (var h = new SHA256Managed())
            {
                var s = new StringBuilder();
                foreach (byte x in h.ComputeHash(b)) s.Append(x.ToString("x2"));
                return s.ToString();
            }
        }
    }
}
