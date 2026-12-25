using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SantaKit
{
    /// <summary>
    /// Reads the JSON files in a mod's folder, so weapons, maps, outfits and emotes can be made without writing code.
    /// weapons/*.json, maps/*.json, cosmetics/*.json and emotes/*.json. The formats are described in docs/ and schemas/.
    /// </summary>
    static class Content
    {
        public static void Load(SantaMod mod)
        {
            Each(mod, "weapons", (j, n) => mod.AddFrom(ReadWeapon(j, mod, n)));
            Each(mod, "cosmetics", (j, n) => mod.AddFrom(ReadCosmetic(j, mod, n)));
            Each(mod, "emotes", (j, n) => mod.AddFrom(ReadEmote(j, mod, n)));
            Each(mod, "music", (j, n) => mod.AddFrom(new Song(j.Text("id", mod.Info.Id + "/" + n), j.Text("name", n), Model.SafePath(mod.Info.Folder, j.Text("file", "music/" + n + ".ogg")),
                Word(j, "for", SongFor.Both))));
            Each(mod, "rules", (j, n) => ReadRules(j, mod));
            Each(mod, "maps", (j, n) => mod.AddFrom(new JsonMap(j, mod, n)));
        }

        static void Each(SantaMod mod, string dir, Action<JsonObject, string> f)
        {
            string d = Path.Combine(mod.Info.Folder, dir);
            if (!Directory.Exists(d)) return;
            var files = Directory.GetFiles(d, "*.json");
            Array.Sort(files, string.CompareOrdinal);
            foreach (var p in files)
            {
                string shown = dir + "/" + Path.GetFileName(p);
                try
                {
                    var j = Json.Parse(File.ReadAllText(p), Path.GetFileName(p));
                    f(j, Path.GetFileNameWithoutExtension(p));
                    Leftovers(j, shown);
                }
                catch (Exception e) { throw new FormatException(shown + ": " + Mods.Real(e).Message, e); }
            }
        }

        public static void Leftovers(JsonObject j, string where)
        {
            var u = j.Unread();
            if (u.Count > 0)
            {
                string s = where + ": unknown \"" + string.Join("\", \"", u.ToArray()) + "\" (spelling?)";
                Kit.Log.LogWarning(s);
                Dev.Warnings.Add(s);
            }
        }

        static T Word<T>(JsonObject j, string key, T fallback)
        {
            string s = j.Text(key, null);
            if (s == null) return fallback;
            foreach (var n in Enum.GetNames(typeof(T)))
                if (string.Equals(n, s, StringComparison.OrdinalIgnoreCase)) return (T)Enum.Parse(typeof(T), n);
            throw new FormatException("\"" + key + "\" should be one of: " + string.Join(", ", Enum.GetNames(typeof(T))).ToLowerInvariant());
        }

        public static GroundType Ground(JsonObject j) { return Word(j, "ground", GroundType.Snow); }

        static string Sound(JsonObject j, SantaMod mod, string fallback)
        {
            string s = j.Text("sound", fallback);
            return s.EndsWith(".wav") ? Model.SafePath(mod.Info.Folder, s) : s;
        }

        // ---- weapons ----
        static Weapon ReadWeapon(JsonObject j, SantaMod mod, string file)
        {
            string type = j.Text("type", "");
            var model = Model.Read(j.Object("model"), mod.Info.Folder, "weapon");
            Weapon w;
            switch (type)
            {
                case "melee":
                    {
                        var m = new JsonMelee { model = model };
                        w = m;
                        m.Damage = j.Whole("damage", m.Damage);
                        m.Reach = j.Number("reach", m.Reach);
                        m.Angle = j.Number("angle", m.Angle);
                        m.Push = j.Number("push", m.Push);
                        m.Lift = j.Number("lift", m.Lift);
                        m.WindUp = j.Number("windUp", m.WindUp);
                        m.SwingPitch = j.Number("swingPitch", m.SwingPitch);
                        break;
                    }
                case "gun":
                    {
                        var g = new JsonGun { model = model, Ammo = 20 };
                        w = g;
                        g.Damage = j.Whole("damage", g.Damage);
                        g.Range = j.Number("range", g.Range);
                        g.Spread = j.Number("spread", g.Spread);
                        g.Recoil = j.Number("recoil", g.Recoil);
                        g.Tracer = j.Color("tracer", g.Tracer);
                        g.Sound = Sound(j, mod, g.Sound);
                        g.pellets = Mathf.Clamp(j.Whole("pellets", 1), 1, 12);
                        break;
                    }
                case "projectile":
                    {
                        var p = new JsonLauncher { model = model, Ammo = 5, Delay = 1.5f };
                        w = p;
                        p.shot = Model.Read(j.Object("shot"), mod.Info.Folder, "shot");
                        p.Damage = j.Whole("damage", p.Damage);
                        p.Speed = j.Number("speed", p.Speed);
                        p.Gravity = j.Number("gravity", p.Gravity);
                        p.Upward = j.Number("upward", p.Upward);
                        p.Life = j.Number("life", p.Life);
                        p.HitSize = j.Number("hitSize", p.HitSize);
                        p.BlastRadius = j.Number("blastRadius", p.BlastRadius);
                        p.BlastDamage = j.Whole("blastDamage", p.BlastDamage);
                        p.BlastPush = j.Number("blastPush", p.BlastPush);
                        p.Kick = j.Number("kick", p.Kick);
                        p.Bounces = j.Flag("bounces", false);
                        p.Recoil = j.Number("recoil", p.Recoil);
                        p.Trail = j.Color("trail", p.Trail);
                        p.spin = j.Vector("spin", Vector3.zero);
                        p.Sound = Sound(j, mod, p.Sound);
                        break;
                    }
                case "ride":
                    {
                        var r = new JsonRide { model = model, MoveSpeed = 1.4f };
                        w = r;
                        r.SeatHeight = j.Number("seatHeight", r.SeatHeight);
                        r.Rolls = j.Flag("rolls", false);
                        r.Tilts = j.Flag("tilts", true);
                        r.ReadPose(j.Object("pose"));
                        r.JumpSpeed = j.Number("jumpSpeed", r.JumpSpeed);
                        r.RamDamage = j.Number("ramDamage", r.RamDamage);
                        r.RamSpeed = j.Number("ramSpeed", r.RamSpeed);
                        r.RamReach = j.Number("ramReach", r.RamReach);
                        break;
                    }
                default:
                    throw new FormatException("\"type\" should be melee, gun, projectile or ride");
            }
            w.Id = j.Text("id", mod.Info.Id + "/" + file);
            w.Name = j.Text("name", file);
            w.Hint = j.Text("hint", "");
            w.Rarity = Word(j, "rarity", Rarity.Common);
            w.Delay = j.Number("delay", w.Delay);
            w.MoveSpeed = j.Number("moveSpeed", w.MoveSpeed);
            w.Ammo = Mathf.Clamp(j.Whole("ammo", w.Ammo), 0, 65535);
            w.Drops = j.Flag("drops", true);
            return w;
        }

        sealed class JsonMelee : MeleeWeapon
        {
            public Model model;
            public override void Build(Transform p) { model.Build(p); }
        }

        sealed class JsonGun : GunWeapon
        {
            public Model model;
            public int pellets;
            public override void Build(Transform p) { model.Build(p); }

            public override void Attack(Santa s)
            {
                for (int i = 1; i < pellets; i++)
                {
                    int a = s.Ammo;
                    base.Attack(s);
                    if (s.Weapon != this) s.Equip(this);
                    s.Ammo = a;
                }
                base.Attack(s);
            }
        }

        sealed class JsonLauncher : ProjectileWeapon
        {
            public Model model, shot;
            public Vector3 spin;
            public override void Build(Transform p) { model.Build(p); }

            public override void BuildShot(Transform p)
            {
                var t = Shapes.Group(p, "Spin");
                shot.Build(t);
                if (spin != Vector3.zero) t.gameObject.AddComponent<Spin>().Rate = spin;
            }
        }

        sealed class JsonRide : Ride
        {
            public Model model;
            public override void Build(Transform p) { model.Build(p); }

            // The numbers are read once, when the mod loads, so mistakes show up there.
            readonly PoseFrame at = new PoseFrame();

            public void ReadPose(JsonObject j)
            {
                at.Sit(SeatHeight);
                if (j == null) return;
                at.Seat = j.Vector("seat", at.Seat);
                at.BodyTurn = j.Vector("bodyTurn", at.BodyTurn);
                at.HeadTurn = j.Vector("headTurn", at.HeadTurn);
                at.HandLeft = j.Vector("handLeft", at.HandLeft);
                at.HandRight = j.Vector("handRight", at.HandRight);
                at.FootLeft = j.Vector("footLeft", at.FootLeft);
                at.FootRight = j.Vector("footRight", at.FootRight);
                at.FootLeftTurn = j.Vector("footLeftTurn", at.FootLeftTurn);
                at.FootRightTurn = j.Vector("footRightTurn", at.FootRightTurn);
                Leftovers(j, "pose");
            }

            public override void Pose(Santa s, PoseFrame f)
            {
                f.Seat = at.Seat;
                f.BodyTurn = at.BodyTurn;
                f.HeadTurn = at.HeadTurn;
                f.HandLeft = at.HandLeft;
                f.HandRight = at.HandRight;
                f.FootLeft = at.FootLeft;
                f.FootRight = at.FootRight;
                f.FootLeftTurn = at.FootLeftTurn;
                f.FootRightTurn = at.FootRightTurn;
            }
        }

        // ---- rules: the game's own numbers ----
        static void ReadRules(JsonObject j, SantaMod mod)
        {
            foreach (var n in Rules.Names)
            {
                float v = j.Number(n, float.NaN);
                if (!float.IsNaN(v)) mod.RuleFrom(n, v);
            }
        }

        // ---- cosmetics and emotes ----
        static Cosmetic ReadCosmetic(JsonObject j, SantaMod mod, string file)
        {
            var c = new Cosmetic(Word(j, "slot", Slot.Hat), j.Text("id", mod.Info.Id + "/" + file), j.Text("name", file));
            if (c.Slot == Slot.Suit || c.Slot == Slot.Trim) c.Color = j.Color("color", Palette.White);
            else if (c.Slot == Slot.Trail)
            {
                var col = j.Color("color", Palette.Gold);
                bool rainbow = j.Flag("rainbow", false);
                float size = j.Number("size", .6f), rise = j.Number("rise", .8f), life = j.Number("life", .9f);
                c.Trail = (s, p) => Fx.Glow(p, Vector3.up * rise, size, life, rainbow ? Palette.Hue(Time.time * .9f) : col);
            }
            else
            {
                var m = Model.Read(j.Object("model"), mod.Info.Folder, "cosmetic");
                c.Build = (t, s) => m.Build(t);
            }
            return c;
        }

        static Emote ReadEmote(JsonObject j, SantaMod mod, string file)
        {
            var frames = new List<KeyValuePair<float, EmotePose>>();
            foreach (var f in j.Objects("frames"))
            {
                var p = new EmotePose();
                p.Root = f.Vector("root", p.Root);
                p.Turn = f.Vector("turn", p.Turn);
                p.Body = f.Vector("body", p.Body);
                p.BodyTurn = f.Vector("bodyTurn", p.BodyTurn);
                p.HeadTurn = f.Vector("headTurn", p.HeadTurn);
                p.HandLeft = f.Vector("handLeft", p.HandLeft);
                p.HandRight = f.Vector("handRight", p.HandRight);
                p.FootLeft = f.Vector("footLeft", p.FootLeft);
                p.FootRight = f.Vector("footRight", p.FootRight);
                frames.Add(new KeyValuePair<float, EmotePose>(f.Number("beat", frames.Count), p));
                Leftovers(f, file + " frame");
            }
            if (frames.Count < 2) throw new FormatException("an emote needs at least 2 \"frames\"");
            for (int i = 1; i < frames.Count; i++)
                if (frames[i].Key <= frames[i - 1].Key)
                    throw new FormatException("\"beat\" has to go up with every frame");
            if (frames[0].Key != 0) throw new FormatException("the first frame should be at beat 0");
            float length = j.Number("beats", Mathf.Ceil(frames[frames.Count - 1].Key + .01f));
            if (length <= frames[frames.Count - 1].Key)
                throw new FormatException("\"beats\" should be more than the last frame's beat");
            var e = new Emote(j.Text("id", mod.Info.Id + "/" + file), j.Text("name", file), Mathf.Clamp(j.Number("bpm", 120), 30, 300), b =>
            {
                b = Mathf.Repeat(b, length);
                int i = frames.Count - 1;
                while (frames[i].Key > b) i--;
                var n = i + 1 < frames.Count ? frames[i + 1] : new KeyValuePair<float, EmotePose>(length, frames[0].Value);
                return EmotePose.Lerp(frames[i].Value, n.Value, Mathf.SmoothStep(0, 1, (b - frames[i].Key) / (n.Key - frames[i].Key)));
            });
            string music = j.Text("music", null);
            if (music != null) e.MusicFile = Model.SafePath(mod.Info.Folder, music);
            e.TuneSeed = j.Whole("tune", 0);
            return e;
        }

        // ---- maps ----
        sealed class JsonMap : Map
        {
            readonly List<Action<MapBuilder>> steps = new List<Action<MapBuilder>>();

            public JsonMap(JsonObject j, SantaMod mod, string file)
            {
                Id = j.Text("id", mod.Info.Id + "/" + file);
                Name = j.Text("name", file);
                Description = j.Text("description", "");
                KillHeight = j.Number("killHeight", KillHeight);
                var sky = j.Object("sky");
                if (sky != null) Sky = ReadSky(sky);
                int n = 0;
                foreach (var o in j.Objects("objects")) Read(o, mod, "object " + (++n));
                foreach (var s in j.List("spawns"))
                {
                    if (s is JsonObject)
                    {
                        var c = (JsonObject)s;
                        int count = c.Whole("circle", 20);
                        float r = c.Number("radius", 30);
                        Leftovers(c, "spawns");
                        steps.Add(b => b.SpawnCircle(count, r));
                    }
                    else
                    {
                        var p = JsonObject.ToVector(s, "spawns");
                        steps.Add(b => b.Spawn(p));
                    }
                }
                foreach (var s in j.List("presents"))
                {
                    if (s is JsonObject)
                    {
                        var c = (JsonObject)s;
                        int count = c.Whole("circle", 9);
                        float r = c.Number("radius", 20);
                        Leftovers(c, "presents");
                        steps.Add(b => b.PresentCircle(count, r));
                    }
                    else
                    {
                        var p = JsonObject.ToVector(s, "presents");
                        steps.Add(b => b.Present(p));
                    }
                }
                var mid = j.Vector("centrePresent", Vector3.zero);
                steps.Add(b => b.Present(mid, true));
            }

            void Read(JsonObject o, SantaMod mod, string where)
            {
                string type = o.Text("type", "box");
                Vector3 at = o.Vector("at", Vector3.zero);
                var turn = o.Vector("turn", Vector3.zero);
                float yaw = o.Number("yaw", 0);
                Action<MapBuilder> a;
                float width, height, length, size, scale;
                try
                {
                    switch (type)
                    {
                        case "box":
                            {
                                var sz = o.Vector("size", Vector3.one);
                                var c = o.Color("color", Palette.Snow);
                                var g = Ground(o);
                                turn.y += yaw;
                                a = b => b.Box(at, sz, c, turn, g);
                                break;
                            }
                        case "ramp":
                            {
                                width = o.Number("width", 6);
                                length = o.Number("length", 8);
                                height = o.Number("height", 3);
                                var c = o.Color("color", Palette.Snow);
                                var g = Ground(o);
                                a = b => b.Ramp(at, width, length, height, yaw, c, g);
                                break;
                            }
                        case "cylinder":
                            {
                                width = o.Number("width", 4);
                                height = o.Number("height", 4);
                                var c = o.Color("color", Palette.Snow);
                                var g = Ground(o);
                                a = b => b.Cylinder(at, width, height, c, turn, g);
                                break;
                            }
                        case "ball":
                            {
                                size = o.Number("size", 4);
                                var c = o.Color("color", Palette.Snow);
                                var g = Ground(o);
                                a = b => b.Ball(at, size, c, g);
                                break;
                            }
                        case "light":
                            {
                                var c = o.Color("color", Palette.Gold);
                                float range = o.Number("range", 30), s = o.Number("strength", 1);
                                a = b => b.Light(at, c, range, s);
                                break;
                            }
                        case "neon":
                            {
                                var sz = o.Vector("size", new Vector3(.2f, .2f, 10));
                                var c = o.Color("color", Palette.Cyan);
                                a = b => Fx.Neon(b.Root, at, sz, c, yaw);
                                break;
                            }
                        case "tree":
                            height = o.Number("height", 12);
                            a = b => b.Tree(at, height);
                            break;
                        case "candycane":
                            height = o.Number("height", 20);
                            a = b => b.CandyCane(at, height, yaw);
                            break;
                        case "gift":
                            {
                                size = o.Number("size", 3);
                                var c = o.Color("color", Palette.Red);
                                var r = o.Color("ribbon", Palette.Gold);
                                a = b => b.Gift(at, size, c, r);
                                break;
                            }
                        case "obj":
                            {
                                string f = Model.SafePath(mod.Info.Folder, o.Text("file", ""));
                                scale = o.Number("scale", 1);
                                bool solid = o.Flag("solid", true);
                                var g = Ground(o);
                                ObjFile.Load(f);
                                a = b => b.Obj(f, at, scale, yaw, solid, g);
                                break;
                            }
                        case "decor":
                            {
                                var m = Model.Read(o.Object("model"), mod.Info.Folder, "decor");
                                a = b => m.Build(b.Decor(at, yaw));
                                break;
                            }
                        default:
                            throw new FormatException("\"type\" should be box, ramp, cylinder, ball, light, neon, tree, candycane, gift, obj or decor, not \"" + type + "\"");
                    }
                    // The same thing several times: "repeat": { "count": 8, "step": [4,0,0], "turnStep": 45 }
                    var rep = o.Object("repeat");
                    if (rep != null)
                    {
                        int count = Mathf.Clamp(rep.Whole("count", 2), 1, 500);
                        var step = rep.Vector("step", Vector3.zero);
                        float ts = rep.Number("turnStep", 0);
                        Leftovers(rep, where + " repeat");
                        var first = at;
                        float y0 = yaw;
                        var t0 = turn;
                        var one = a;
                        a = b =>
                        {
                            for (int i = 0; i < count; i++)
                            {
                                at = first + step * i;
                                yaw = y0 + ts * i;
                                turn = t0 + new Vector3(0, ts * i, 0);
                                one(b);
                            }
                            at = first;
                            yaw = y0;
                            turn = t0;
                        };
                    }
                }
                catch (FormatException e) { throw new FormatException(where + " (" + type + "): " + e.Message); }
                Leftovers(o, where);
                steps.Add(a);
            }

            static Sky ReadSky(JsonObject j)
            {
                string p = j.Text("preset", "night");
                Sky s;
                if (p == "night") s = Sky.Night();
                else if (p == "day") s = Sky.Day();
                else if (p == "sunset") s = Sky.Sunset();
                else throw new FormatException("\"preset\" should be night, day or sunset");
                s.Top = j.Color("top", s.Top);
                s.Middle = j.Color("middle", s.Middle);
                s.Horizon = j.Color("horizon", s.Horizon);
                s.Below = j.Color("below", s.Below);
                s.Ambient = j.Color("ambient", s.Ambient);
                s.Sun = j.Color("sun", s.Sun);
                s.SunStrength = j.Number("sunStrength", s.SunStrength);
                s.SunAngle = j.Vector("sunAngle", s.SunAngle);
                s.Fog = j.Color("fog", s.Fog);
                s.FogAmount = j.Number("fogAmount", s.FogAmount);
                s.Stars = j.Flag("stars", s.Stars);
                s.Moon = j.Flag("moon", s.Moon);
                s.Aurora = j.Flag("aurora", s.Aurora);
                s.Snow = j.Flag("snow", s.Snow);
                Leftovers(j, "sky");
                return s;
            }

            public override void Build(MapBuilder b)
            {
                foreach (var s in steps) s(b);
            }
        }
    }
}
