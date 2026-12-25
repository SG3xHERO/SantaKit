using System;
using System.Collections.Generic;
using UnityEngine;

namespace SantaKit
{
    public enum Slot { Suit, Trim, Hat, Face, Back, Trail }

    /// <summary>One thing a Santa can wear.</summary>
    public class Cosmetic
    {
        public readonly string Id, Name;
        public readonly Slot Slot;
        public SantaMod Mod { get; internal set; }

        /// <summary>For Suit (the red parts) and Trim (beard and fur).</summary>
        public Color Color = Color.white;

        /// <summary>For Hat, Face and Back. Zero is the top of the hat's brim, the middle of the face, or the middle of the back; +z is forwards.</summary>
        public Action<Transform, Santa> Build;

        /// <summary>For Trail: draw one puff at this spot. Called about 30 times a second while the Santa runs.</summary>
        public Action<Santa, Vector3> Trail;

        internal string code;

        public Cosmetic(Slot slot, string id, string name)
        {
            Slot = slot;
            Id = id;
            Name = name;
        }
    }

    /// <summary>What one Santa wears. Sent as six short codes.</summary>
    public class Outfit
    {
        readonly string[] codes = { "", "", "", "", "", "" };

        public Cosmetic this[Slot s]
        {
            get { return Cosmetics.FromCode(s, codes[(int)s]); }
            set { codes[(int)s] = value == null ? "" : value.code; }
        }

        public override string ToString() { return string.Join(".", codes); }

        public static Outfit Parse(string s)
        {
            var o = new Outfit();
            var p = (s ?? "").Split('.');
            for (int i = 0; i < 6 && i < p.Length; i++)
                if (p[i].Length <= 4) o.codes[i] = p[i];
            return o;
        }
    }

    /// <summary>Every cosmetic from every running mod, and dressing Santas.</summary>
    public static class Cosmetics
    {
        public static readonly List<Cosmetic> All = new List<Cosmetic>();
        public static readonly string[] SlotNames = { "Suit", "Beard and fur", "Hat", "Face", "Back", "Trail" };

        static string Code(string id)
        {
            uint h = 2166136261;
            foreach (char c in id) h = unchecked((h ^ c) * 16777619);
            return ((h ^ (h >> 15)) & 0xffff).ToString("x");
        }

        internal static void Add(Cosmetic c)
        {
            c.code = Code(c.Id);
            var o = All.Find(x => x.Slot == c.Slot && x.code == c.code);
            if (o != null)
                throw new Exception("the cosmetic id \"" + c.Id + "\" clashes with \"" + o.Id + "\". Pick another id");
            All.Add(c);
            Redress();
        }

        internal static void Remove(Cosmetic c)
        {
            All.Remove(c);
            Redress();
        }

        internal static Cosmetic FromCode(Slot s, string code) { return code == "" ? null : All.Find(c => c.Slot == s && c.code == code); }
        public static List<Cosmetic> For(Slot s) { return All.FindAll(c => c.Slot == s); }
        static Outfit mine;
        public static Outfit Mine { get { return mine ?? (mine = Outfit.Parse(Kit.Settings["outfit"])); } }

        static void Changed()
        {
            Kit.Settings["outfit"] = Mine.ToString();
            var me = Santa.Mine;
            if (me)
            {
                if (Session.Modded) SendNow();
                else Wear(me, Mine);
            }
        }

        public static void Choose(Slot s, Cosmetic c)
        {
            Mine[s] = c;
            Changed();
        }

        public static void Step(Slot s, int by)
        {
            var l = For(s);
            int i = l.IndexOf(Mine[s]) + 1 + by, n = l.Count + 1;
            i = (i % n + n) % n;
            Choose(s, i == 0 ? null : l[i - 1]);
        }

        public static void Shuffle()
        {
            foreach (Slot s in Enum.GetValues(typeof(Slot)))
            {
                var l = For(s);
                int i = UnityEngine.Random.Range(-1, l.Count);
                Mine[s] = i < 0 ? null : l[i];
            }
            Changed();
        }

        public static Outfit Random()
        {
            var o = new Outfit();
            foreach (Slot s in Enum.GetValues(typeof(Slot)))
            {
                var l = For(s);
                int i = UnityEngine.Random.Range(-1, l.Count);
                o[s] = i < 0 ? null : l[i];
            }
            return o;
        }

        static void SendNow()
        {
            var me = Santa.Mine;
            if (me) Net.Send("outfit", me.Key, Mine);
        }

        /// <summary>Dress a bot, for everyone to see. Host only.</summary>
        public static void Dress(Santa bot, Outfit o)
        {
            bot.outfit = o;
            if (BoltNetwork.isServer && All.Count > 0) Net.Send("outfit", bot.Key, o);
        }

        static float next;
        internal static void SendSoon(float s) { next = Mathf.Min(next, Time.time + s); }

        // Sent again now and then, so people who join late see it too.
        internal static void Tick()
        {
            if (next > Time.time + 9) next = 0;
            if (Time.time < next || All.Count == 0) return;
            next = Time.time + 8;
            SendNow();
            if (BoltNetwork.isServer)
                foreach (var s in Santa.Living())
                    if (s.IsBot && s.outfit != null) Net.Send("outfit", s.Key, s.outfit);
        }

        internal static void Received(string[] v)
        {
            var s = Santa.FromKey(v[0]);
            if (s && (s.worn == null || s.outfit == null || s.outfit.ToString() != v[1])) Wear(s, Outfit.Parse(v[1]));
        }

        static void Redress()
        {
            if (Session.InMatch)
                foreach (var s in Santa.Living())
                    if (s.outfit != null) Wear(s, s.outfit);
        }

        // In a mode with teams, the suit shows the team.
        static readonly Cosmetic[] teams = { null, new Cosmetic(Slot.Suit, "team-naughty", "Naughty") { Color = new Color(.95f, .1f, .1f) },
            new Cosmetic(Slot.Suit, "team-nice", "Nice") { Color = new Color(.12f, .75f, .3f) } };

        static Color32[] pixels;
        static int pw, ph;
        static readonly Dictionary<string, Material> dyed = new Dictionary<string, Material>();

        static Material Dye(Material src, Cosmetic suit, Cosmetic trim)
        {
            string k = (suit == null ? "" : suit.Color.ToString()) + (trim == null ? "" : "/" + trim.Color);
            Material m;
            if (dyed.TryGetValue(k, out m) && m) return m;
            var tex = src.mainTexture;
            if (pixels == null)
            {
                pw = tex.width;
                ph = tex.height;
                var rt = RenderTexture.GetTemporary(pw, ph, 0, RenderTextureFormat.ARGB32);
                Graphics.Blit(tex, rt);
                var old = RenderTexture.active;
                RenderTexture.active = rt;
                var t = new Texture2D(pw, ph);
                t.ReadPixels(new Rect(0, 0, pw, ph), 0, 0);
                t.Apply();
                RenderTexture.active = old;
                RenderTexture.ReleaseTemporary(rt);
                pixels = t.GetPixels32();
                UnityEngine.Object.Destroy(t);
            }
            var px = (Color32[])pixels.Clone();
            for (int i = 0; i < px.Length; i++)
            {
                Color c = px[i], o = c;
                float mx = c.maxColorComponent, mn = Mathf.Min(c.r, Mathf.Min(c.g, c.b));
                if (suit != null && c.r == mx && mx > .35f && mn < .17f && c.g < .2f)
                    o = suit.Color * Mathf.Lerp(.62f, 1.05f, (mx - .5f) * 2.4f);
                else if (trim != null && mn > .66f && mx - mn < .09f) o = trim.Color * mx;
                o.a = c.a;
                px[i] = o;
            }
            var nt = new Texture2D(pw, ph, TextureFormat.ARGB32, false) { filterMode = tex.filterMode, wrapMode = tex.wrapMode,
                hideFlags = HideFlags.DontUnloadUnusedAsset };
            nt.SetPixels32(px);
            nt.Apply();
            m = new Material(src) { name = "SantaModel dyed", mainTexture = nt };
            dyed[k] = m;
            return m;
        }

        static readonly string[] body = { "model_Head", "model_Body", "model_HandR", "model_HandL", "model_FootL", "model_FootR" };
        internal static bool IsBody(string part) { return Array.IndexOf(body, part) >= 0; }

        /// <summary>Dress a Santa on this PC only. Players' own choices are sent to everyone by themselves.</summary>
        public static void Wear(Santa s, Outfit o)
        {
            s.outfit = o;
            if (s.Repainted) return;
            s.worn = s.worn ?? new List<GameObject>();
            var suit = o[Slot.Suit];
            s.dressedFor = Score.TeamOf(s);
            if (s.dressedFor > 0) suit = teams[s.dressedFor];
            PutOn(s.transform, s.Body.TiltRoot, o, suit, s, s.worn, ref s.plainSkin);
        }

        /// <summary>Dresses a Santa's shapes. In the menu's preview there is no Santa behind them, and s is null.</summary>
        internal static void PutOn(Transform root, Transform tilt, Outfit o, Cosmetic suit, Santa s, List<GameObject> worn, ref Material plain)
        {
            foreach (var g in worn)
                if (g) UnityEngine.Object.DestroyImmediate(g);
            worn.Clear();
            var trim = o[Slot.Trim];
            foreach (var r in root.GetComponentsInChildren<MeshRenderer>(true))
                if (IsBody(r.name) && r.sharedMaterial && r.sharedMaterial.name.StartsWith("SantaModel"))
                {
                    if (plain == null) plain = r.sharedMaterial;
                    r.sharedMaterial = suit == null && trim == null ? plain : Dye(plain, suit, trim);
                }
            var b = tilt.Find("Body");
            var head = b ? b.Find("Head") : null;
            if (!head) return;
            Put(s, o[Slot.Hat], head, new Vector3(0, 1.12f, 0), worn);
            Put(s, o[Slot.Face], head, new Vector3(0, .72f, .62f), worn);
            Put(s, o[Slot.Back], b, Vector3.zero, worn);
        }

        static void Put(Santa s, Cosmetic c, Transform parent, Vector3 at, List<GameObject> worn)
        {
            if (c == null || c.Build == null) return;
            var t = Shapes.Group(parent, "Outfit", at.x, at.y, at.z);
            worn.Add(t.gameObject);
            try { c.Build(t, s); }
            catch (Exception e)
            {
                if (s) Mods.Fault(c.Mod.Info, "cosmetic " + c.Id, e); // without a Santa it is not the mod's fault
            }
        }

        internal static void Tick(Santa s, float dt)
        {
            if (Session.Modded && s.dressedFor != Score.TeamOf(s)) Wear(s, s.outfit ?? new Outfit());
            if (s.outfit == null || s.Speed < 3 || Fx.Level == 0) return;
            var c = s.outfit[Slot.Trail];
            if (c == null || c.Trail == null || (s.trailWait += dt) < .035f) return;
            s.trailWait = 0;
            try { c.Trail(s, s.transform.position + Vector3.up * .35f + UnityEngine.Random.insideUnitSphere * .5f); }
            catch (Exception e) { Mods.Fault(c.Mod.Info, "trail " + c.Id, e); }
        }
    }
}
