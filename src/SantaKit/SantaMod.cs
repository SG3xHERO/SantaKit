using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;

namespace SantaKit
{
    /// <summary>
    /// Start here. A code mod has one public class that inherits from this.
    /// Everything added through these methods is taken away again when the mod is switched off, so there is nothing to clean up by hand.
    /// </summary>
    public abstract class SantaMod
    {
        public ModInfo Info { get; internal set; }
        public ManualLogSource Log { get; internal set; }
        public ModSettings Settings { get; internal set; }
        internal readonly List<Action> undo = new List<Action>();
        internal Harmony harmony;

        /// <summary>The mod was switched on. Add weapons, maps, settings and so on here.</summary>
        public virtual void OnEnable() { }

        /// <summary>The mod is being switched off.</summary>
        public virtual void OnDisable() { }

        /// <summary>A match has loaded and the map is ready. Runs for the host and every player.</summary>
        public virtual void OnMatchStart() { }

        /// <summary>Every frame while in a match.</summary>
        public virtual void OnUpdate(float dt) { }

        /// <summary>Every physics step while in a match, on the host only. Decide damage, movement and rules here.</summary>
        public virtual void OnHostTick(float dt) { }

        /// <summary>A round began. Host only.</summary>
        public virtual void OnRoundStart() { }

        /// <summary>A round ended. Host only.</summary>
        public virtual void OnRoundEnd() { }

        /// <summary>Somebody lost health. by can be the victim itself, or null. Host only.</summary>
        public virtual void OnHurt(Santa victim, Santa by, int damage, string how) { }

        /// <summary>Somebody died. killer is null when nobody is to blame. Host only.</summary>
        public virtual void OnDied(Santa victim, Santa killer, string how) { }

        /// <summary>Somewhere a bot should go right now, or null. Host only.</summary>
        public virtual Vector3? BotGoal(Santa bot) { return null; }

        /// <summary>Draw on the screen while in a match. Use the Ui class.</summary>
        public virtual void OnGui() { }

        protected void Add(Weapon w)
        {
            w.Mod = this;
            Weapons.Add(w);
            undo.Add(() => Weapons.Remove(w));
        }

        protected void Add(Map m)
        {
            m.Mod = this;
            Maps.Add(m);
            undo.Add(() => Maps.Remove(m));
        }

        protected void Add(Cosmetic c)
        {
            c.Mod = this;
            Cosmetics.Add(c);
            undo.Add(() => Cosmetics.Remove(c));
        }

        protected void Add(Emote e)
        {
            e.Mod = this;
            Emotes.Add(e);
            undo.Add(() => Emotes.Remove(e));
        }

        /// <summary>A song for the menu, the match or both.</summary>
        protected void Add(Song s)
        {
            s.Mod = this;
            Music.Add(s);
            undo.Add(() => Music.Remove(s));
        }

        protected void Add(Sky s)
        {
            s.Mod = this;
            Sky.Add(s);
            undo.Add(() => Sky.Remove(s));
        }

        protected void Add(GameMode m)
        {
            m.Mod = this;
            Modes.Add(m);
            undo.Add(() => Modes.Remove(m));
        }

        /// <summary>Change one of the game's own numbers, for example SetRule("moveSpeed", 14). Rules.Names has all of them.</summary>
        protected void SetRule(string name, float value) { undo.Add(Rules.Set(name, value)); }

        internal void RuleFrom(string name, float value) { SetRule(name, value); }
        internal void AddFrom(Weapon w) { Add(w); }
        internal void AddFrom(Map m) { Add(m); }
        internal void AddFrom(Cosmetic c) { Add(c); }
        internal void AddFrom(Emote e) { Add(e); }
        internal void AddFrom(Song s) { Add(s); }

        /// <summary>Apply every [HarmonyPatch] class in this mod. Use it to change the game itself.</summary>
        protected void PatchAll()
        {
            if (harmony == null)
            {
                harmony = new Harmony("santakit.mod." + Info.Id);
                undo.Add(() => harmony.UnpatchSelf());
            }
            harmony.PatchAll(GetType().Assembly);
        }

        /// <summary>
        /// Receive messages sent with Send. Handlers run on every PC, the sender's too.
        /// Players may only use channels that say allowPlayers, and then the first value must be their own Santa's Key.
        /// </summary>
        protected void Listen(string channel, Action<string[]> handler, bool allowPlayers = false)
        {
            string c = Info.Id + "." + channel;
            Net.Listen(c, handler, allowPlayers);
            undo.Add(() => Net.Forget(c));
        }

        /// <summary>Send a small message to everyone in the match. Up to about 100 letters in total, no | in the values.</summary>
        public void Send(string channel, params object[] values) { Net.Send(Info.Id + "." + channel, values); }

        /// <summary>
        /// Receive what players send with Ask. Runs on the host only. The first value is the Key of the Player who asked, which cannot be faked.
        /// </summary>
        protected void ListenHost(string channel, Action<string, string[]> handler)
        {
            string c = Info.Id + "." + channel;
            Net.ListenHost(c, handler);
            undo.Add(() => Net.ForgetHost(c));
        }

        /// <summary>Send a small message to the host alone. Works while dead, too. Up to about 80 letters.</summary>
        public void Ask(string channel, params object[] values) { Net.Ask(Info.Id + "." + channel, values); }

        /// <summary>Run something when the mod is switched off, for example to remove an event handler.</summary>
        protected void Undo(Action a) { undo.Add(a); }

        /// <summary>Full path of a file in the mod's folder.</summary>
        public string Asset(string relative) { return Path.Combine(Info.Folder, relative); }
    }

    /// <summary>Used for mods made only of JSON and models.</summary>
    sealed class ContentMod : SantaMod { }

    /// <summary>The things a mod's settings page can hold. Values are saved for each player.</summary>
    public class Setting
    {
        public enum Kind { Toggle, Slider, Choice, Key }
        public string Key, Label, Help;
        public Kind Type;
        public float Min, Max, Step = 1;
        public string[] Choices;
        public Action Changed;
        float value;
        float fallback;
        internal ModSettings owner;
        internal Setting(float start) { value = fallback = start; }

        public float Value
        {
            get { return value; }
            set
            {
                float v = Type == Kind.Slider ? Mathf.Clamp(Mathf.Round(value / Step) * Step, Min, Max) : Type == Kind.Choice
                    ? Mathf.Clamp(Mathf.Round(value), 0, Choices.Length - 1) : value;
                if (v == this.value || float.IsNaN(v)) return;
                this.value = v;
                owner.Save();
                if (Changed != null) Changed();
            }
        }

        public bool On { get { return value > .5f; } set { Value = value ? 1 : 0; } }
        public int Index { get { return Mathf.RoundToInt(value); } set { Value = value; } }
        public KeyCode KeyCode { get { return (KeyCode)Index; } }
        public bool Pressed { get { return value > 0 && !Menu.Open && !Chat.Open && Input.GetKeyDown(KeyCode); } }
        public void Reset() { Value = fallback; }

        internal void Load(float v)
        {
            value = v;
            value = Type == Kind.Slider ? Mathf.Clamp(v, Min, Max) : Type == Kind.Choice ? Mathf.Clamp(v, 0, Choices.Length - 1) : v;
        }

        public string Shown
        {
            get
            {
                return Type == Kind.Toggle ? (On ? "On" : "Off") : Type == Kind.Choice ? Choices[Index] : Type == Kind.Key
                    ? (value == 0 ? "None" : KeyCode.ToString()) : value.ToString(Step < 1 ? "0.##" : "0", Kit.Inv);
            }
        }
    }

    public class ModSettings
    {
        readonly string file;
        readonly Dictionary<string, string> saved = new Dictionary<string, string>();
        public readonly List<Setting> All = new List<Setting>();

        internal ModSettings(string id)
        {
            string dir = Path.Combine(Kit.Dir, "settings");
            Directory.CreateDirectory(dir);
            file = Path.Combine(dir, id + ".txt");
            if (File.Exists(file))
                foreach (var l in File.ReadAllLines(file))
                {
                    int i = l.IndexOf('=');
                    if (i > 0) saved[l.Substring(0, i).Trim()] = l.Substring(i + 1).Trim();
                }
        }

        Setting Add(Setting s)
        {
            var old = All.Find(x => x.Key == s.Key);
            if (old != null) return old;
            s.owner = this;
            string v;
            float f;
            if (saved.TryGetValue(s.Key, out v) && float.TryParse(v, System.Globalization.NumberStyles.Float, Kit.Inv, out f))
                s.Load(f);
            All.Add(s);
            return s;
        }

        public Setting Toggle(string key, string label, bool start, string help = "")
        {
            return Add(new Setting(start ? 1 : 0) { Key = key, Label = label, Help = help, Type = Setting.Kind.Toggle });
        }

        public Setting Slider(string key, string label, float start, float min, float max, float step = 1, string help = "")
        {
            return Add(new Setting(start) { Key = key, Label = label, Help = help, Type = Setting.Kind.Slider, Min = min, Max = max, Step = step });
        }

        public Setting Choice(string key, string label, int start, string[] choices, string help = "")
        {
            return Add(new Setting(start) { Key = key, Label = label, Help = help, Type = Setting.Kind.Choice, Choices = choices,
                Max = choices.Length - 1 });
        }

        public Setting Hotkey(string key, string label, KeyCode start, string help = "")
        {
            return Add(new Setting((int)start) { Key = key, Label = label, Help = help, Type = Setting.Kind.Key });
        }

        /// <summary>Free text that is saved but not shown on the settings page.</summary>
        public string this[string key]
        {
            get
            {
                string v;
                return saved.TryGetValue(key, out v) ? v : null;
            }
            set
            {
                saved[key] = (value ?? "").Replace("\r", "").Replace("\n", " ");
                Save();
            }
        }

        internal void Save()
        {
            if (Dev.Active) return;
            foreach (var s in All) saved[s.Key] = s.Value.ToString("R", Kit.Inv);
            var l = new List<string>();
            foreach (var e in saved) l.Add(e.Key + "=" + e.Value);
            try { File.WriteAllLines(file, l.ToArray()); }
            catch (Exception e) { Kit.Log.LogWarning("Settings not saved: " + e.Message); }
        }
    }
}
