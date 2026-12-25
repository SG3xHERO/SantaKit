using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx;
using HarmonyLib;
using UnityEngine;

namespace SantaKit
{
    /// <summary>Finds mods, switches them on and off, and keeps the set in a match the same for everybody.</summary>
    public static class Mods
    {
        public static readonly List<ModInfo> All = new List<ModInfo>();
        static readonly Dictionary<string, Assembly> code = new Dictionary<string, Assembly>(); // by fingerprint of the dll
        static readonly List<ModInfo> borrowed = new List<ModInfo>(); // the host's versions, only for this match
        public static string Dir { get { return Path.Combine(Paths.GameRootPath, "Mods"); } }
        static string OffFile { get { return Path.Combine(Kit.Dir, "off.txt"); } }

        /// <summary>Extra folders to look in, used by the developer tools.</summary>
        public static readonly List<string> ExtraDirs = new List<string>();

        public static IEnumerable<ModInfo> Active
        {
            get
            {
                foreach (var m in All)
                    if (m.Active) yield return m;
                foreach (var m in borrowed)
                    if (m.Active) yield return m;
            }
        }

        static List<ModInfo> ActiveList() { return new List<ModInfo>(Active); }
        public static ModInfo Find(string id) { return All.Find(m => m.Id == id); }

        // Mods are on until somebody switches them off.
        public static void Scan()
        {
            Directory.CreateDirectory(Dir);
            var off = new HashSet<string>(File.Exists(OffFile) ? File.ReadAllLines(OffFile) : new string[0]);
            var found = new List<ModInfo>();
            var dirs = new List<string>(ExtraDirs);
            dirs.Add(Dir);
            if (Dev.Fresh) dirs.Clear();
            foreach (var root in dirs)
                foreach (var d in Directory.GetDirectories(root))
                {
                    if (!File.Exists(Path.Combine(d, "mod.json"))) continue;
                    var m = ModInfo.Read(d);
                    if (found.Exists(x => x.Id == m.Id))
                    {
                        Kit.Log.LogWarning("Two mods are called " + m.Id + ". Using the first.");
                        continue;
                    }
                    var old = Find(m.Id);
                    if (old != null && old.Active)
                    {
                        m.Instance = old.Instance;
                        m.Instance.Info = m;
                    }
                    m.Enabled = !off.Contains(m.Id);
                    found.Add(m);
                }
            foreach (var gone in All)
                if (gone.Active && !found.Exists(x => x.Id == gone.Id)) Stop(gone);
            All.Clear();
            found.Sort((a, b) =>
            {
                int c = Array.IndexOf(ModInfo.Categories, a.Category).CompareTo(Array.IndexOf(ModInfo.Categories, b.Category));
                return c != 0 ? c : string.CompareOrdinal(a.Name, b.Name);
            });
            All.AddRange(found);
        }

        static void Save()
        {
            if (Dev.Active) return;
            var l = new List<string>();
            foreach (var m in All)
                if (!m.Enabled) l.Add(m.Id);
            File.WriteAllLines(OffFile, l.ToArray());
        }

        /// <summary>Switch a mod on or off. Mods it needs come along, and mods that need it go too.</summary>
        public static void SetEnabled(ModInfo m, bool on)
        {
            if (m.Enabled == on) return;
            Switch(m, on);
            Save();
            if (!Session.InMatch || m.ClientOnly) Sync();
        }

        /// <summary>Switch everything players share with the host on or off.</summary>
        public static void SetShared(bool on)
        {
            foreach (var m in All)
                if (!m.ClientOnly) Switch(m, on);
            Save();
            if (!Session.InMatch) Sync();
        }

        static void Switch(ModInfo m, bool on)
        {
            if (m.Enabled == on) return;
            m.Enabled = on;
            if (on)
            {
                foreach (var r in m.Requires)
                {
                    var q = Find(r);
                    if (q != null) Switch(q, true);
                }
            }
            else
                foreach (var o in All)
                    if (o.Enabled && o.Requires.Contains(m.Id)) Switch(o, false);
        }

        /// <summary>Make what is running match what is switched on.</summary>
        public static void Sync()
        {
            foreach (var m in new List<ModInfo>(borrowed)) Stop(m);
            borrowed.Clear();
            foreach (var m in All)
                if (m.Active && !m.Enabled) Stop(m);
            foreach (var m in All)
                if (m.Enabled) Start(m);
        }

        /// <summary>For the game's own servers: nothing that changes the rules may run.</summary>
        public static void OnlyClientMods()
        {
            foreach (var m in ActiveList())
                if (!m.ClientOnly) Stop(m);
        }

        /// <summary>Run exactly the host's mods, next to the player's own client-only ones.</summary>
        public static void UseForMatch(List<ModInfo> host)
        {
            foreach (var m in ActiveList())
                if (!m.ClientOnly && !host.Exists(h => h.Id == m.Id && h.Hash == m.Hash)) Stop(m);
            borrowed.Clear();
            foreach (var h in host)
            {
                var mine = Find(h.Id);
                if (mine != null && mine.Problem == null && mine.Hash == h.Hash)
                {
                    Start(mine, host);
                    if (!mine.Active) throw new Exception(mine.Name + ": " + mine.Problem);
                }
                else
                {
                    if (mine != null && mine.Active) Stop(mine);
                    borrowed.Add(h);
                    Start(h, host);
                    if (!h.Active) throw new Exception(h.Name + ": " + h.Problem);
                }
            }
        }

        /// <summary>The mods a host shares with the players.</summary>
        public static List<ModInfo> Shared()
        {
            var l = new List<ModInfo>();
            foreach (var m in Active)
                if (!m.ClientOnly) l.Add(m);
            return l;
        }

        static void Start(ModInfo m) { Start(m, All); }
        internal static void StartNow(ModInfo m) { Start(m, All); }

        static void Start(ModInfo m, List<ModInfo> from)
        {
            if (m.Active) return;
            if (m.Problem != null && !m.Problem.StartsWith("Needs ")) return;
            m.Problem = null;
            foreach (var r in m.Requires)
            {
                var q = from.Find(x => x.Id == r);
                if (q == null)
                {
                    m.Problem = "Needs the mod \"" + r + "\", which is not installed";
                    return;
                }
                if (q == m) continue;
                if (!q.Active) Start(q, from);
                if (!q.Active)
                {
                    m.Problem = "Needs \"" + q.Name + "\", which did not start";
                    return;
                }
            }
            SantaMod mod = null;
            try
            {
                mod = Create(m);
                mod.Info = m;
                mod.Log = BepInEx.Logging.Logger.CreateLogSource(m.Name);
                mod.Settings = new ModSettings(m.Id);
                m.Instance = mod;
                Content.Load(mod);
                mod.OnEnable();
                if (Session.InMatch) mod.OnMatchStart();
                Kit.Log.LogInfo("Switched on " + m.Name + " " + m.Version);
            }
            catch (Exception e)
            {
                e = Real(e);
                m.Problem = e.Message;
                Kit.Log.LogError(m.Name + " did not start: " + e);
                if (m.Instance != null) Stop(m);
            }
        }

        internal static Exception Real(Exception e)
        {
            while ((e is TargetInvocationException || e is HarmonyException || e is TypeInitializationException) && e.InnerException != null)
                e = e.InnerException;
            var t = e as ReflectionTypeLoadException;
            return t != null && t.LoaderExceptions.Length > 0 ? t.LoaderExceptions[0] : e;
        }

        static SantaMod Create(ModInfo m)
        {
            if (!m.HasCode) return new ContentMod();
            var b = File.ReadAllBytes(Path.Combine(m.Folder, m.Entry));
            string h = ModPack.Hash(b);
            Assembly a;
            if (!code.TryGetValue(h, out a)) code[h] = a = Assembly.Load(b);
            foreach (var t in a.GetTypes())
                if (!t.IsAbstract && typeof(SantaMod).IsAssignableFrom(t)) return (SantaMod)Activator.CreateInstance(t);
            throw new Exception(m.Entry + " has no class that inherits from SantaMod");
        }

        internal static void Stop(ModInfo m)
        {
            var mod = m.Instance;
            if (mod == null) return;
            foreach (var o in ActiveList())
                if (o != m && o.Requires.Contains(m.Id)) Stop(o);
            Santa.DropWeaponsOf(mod);
            try { mod.OnDisable(); }
            catch (Exception e) { Kit.Log.LogError(m.Name + ": " + e); }
            for (int i = mod.undo.Count - 1; i >= 0; i--)
                try { mod.undo[i](); }
            catch (Exception e) { Kit.Log.LogError(m.Name + ": " + e); }
            mod.undo.Clear();
            m.Instance = null;
            if (mod.Log != null) BepInEx.Logging.Logger.Sources.Remove(mod.Log);
            Kit.Log.LogInfo("Switched off " + m.Name);
        }

        /// <summary>Read every mod from disk again, without restarting the game.</summary>
        public static void Reload()
        {
            if (Session.InMatch && !Session.Offline)
            {
                Kit.Toast("RELOAD", "Leave the match first", 2);
                return;
            }
            foreach (var m in ActiveList()) Stop(m);
            borrowed.Clear();
            All.Clear();
            Scan();
            Sync();
            Maps.Refresh();
            Kit.Toast("MODS RELOADED", ActiveList().Count + " switched on", 2);
        }

        /// <summary>Lets one mod use another mod's classes.</summary>
        internal static Assembly Resolve(object o, ResolveEventArgs a)
        {
            string n = new AssemblyName(a.Name).Name;
            if (n == "SantaKit") return typeof(Mods).Assembly;
            foreach (var m in Active)
                if (m.HasCode && m.Instance.GetType().Assembly.GetName().Name == n)
                    return m.Instance.GetType().Assembly;
            return null;
        }

        // One broken mod must not take the others down with it.
        static readonly Dictionary<string, int> faults = new Dictionary<string, int>();

        internal static void Each(string what, Action<SantaMod> f)
        {
            foreach (var m in ActiveList())
            {
                if (!m.Active) continue;
                try { f(m.Instance); }
                catch (ExitGUIException) { throw; }
                catch (Exception e) { Fault(m, what, e); }
            }
        }

        internal static void Fault(ModInfo m, string what, Exception e)
        {
            int n;
            faults.TryGetValue(m.Id, out n);
            faults[m.Id] = ++n;
            if (n <= 3 || n % 500 == 0) Kit.Log.LogError(m.Name + " " + what + ": " + e);
            if (n == 3) Kit.Toast(m.Name.ToUpper(), "This mod is having problems. See BepInEx/LogOutput.log", 4);
        }
    }
}
