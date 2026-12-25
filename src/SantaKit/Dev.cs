using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace SantaKit
{
    /// <summary>
    /// Plays a short script by itself and writes a report, so people and AI agents can check a mod without touching the game. Started by tools/santa.ps1 run.
    /// </summary>
    static class Dev
    {
        public static bool Active, Playing, Board;

        /// <summary>Two copies of the game play together: this one hosts, or joins the other.</summary>
        public static bool Online;

        /// <summary>Pretend nothing is installed or downloaded, so everything has to come from the host.</summary>
        public static bool Fresh;

        static bool client;
        static string codeFile, waitFor;
        public static HashSet<string> Only;
        public static readonly List<string> Warnings = new List<string>();
        static readonly List<object> errors = new List<object>(), shots = new List<object>(), notes = new List<object>();
        static string outDir, steps, map;
        static readonly Dictionary<string, float> held = new Dictionary<string, float>();

        public static string Folder { get { return outDir; } }

        public static bool Hold(string key)
        {
            float t;
            return held.TryGetValue(key, out t) && Time.time < t;
        }

        public static void Read()
        {
            var l = Session.Launch;
            if (l == null || l["action"] != "dev") return;
            Active = true;
            outDir = l["out"];
            Directory.CreateDirectory(outDir);
            map = l.ContainsKey("map") ? l["map"] : "";
            steps = l.ContainsKey("steps") ? l["steps"] : "";
            Fresh = l.ContainsKey("fresh");
            Online = l.ContainsKey("codefile");
            if (Online)
            {
                codeFile = l["codefile"];
                client = l["role"] == "client";
                waitFor = l["waitfor"];
            }
            if (l.ContainsKey("folder") && l["folder"] != "")
                foreach (var d in l["folder"].Split('|'))
                    if (Directory.Exists(d)) Mods.ExtraDirs.Add(d);
            Only = new HashSet<string>((l.ContainsKey("mods") ? l["mods"] : "").Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries));
            Application.logMessageReceived += (m, s, t) => { if (t == LogType.Exception || t == LogType.Error) Error(m + "\n" + s); };
            BepInEx.Logging.Logger.Listeners.Add(new Catch());
            // Somebody is probably working on this PC. No sound, and leave the mouse alone.
            Application.runInBackground = true;
            AudioListener.volume = 0;
            Kit.Me.StartCoroutine(Script());
        }

        class Catch : BepInEx.Logging.ILogListener
        {
            public void LogEvent(object s, BepInEx.Logging.LogEventArgs e)
            {
                if (e.Source.SourceName != "Unity Log" && (e.Level & (BepInEx.Logging.LogLevel.Error | BepInEx.Logging.LogLevel.Fatal)) != 0)
                    Error(e.Source.SourceName + ": " + e.Data);
            }

            public void Dispose() { }
        }

        static void Error(string s)
        {
            if (errors.Count < 40 && !errors.Contains(s)) errors.Add(s);
        }

        static float F(string[] p, int i, float d)
        {
            float v;
            return p.Length > i && float.TryParse(p[i], System.Globalization.NumberStyles.Float, Kit.Inv, out v) ? v : d;
        }

        static IEnumerator Script()
        {
            float t0 = Time.realtimeSinceStartup;
            while (!Session.InMainMenu) yield return null;
            yield return new WaitForSeconds(1.2f);
            foreach (var m in Mods.All)
                if (Only.Contains(m.Id) && !m.Active) Error(m.Id + ": " + (m.Problem ?? "did not start"));
            foreach (var id in Only)
                if (Mods.Find(id) == null) Error("There is no mod called \"" + id + "\"");
            bool play = true;
            if (steps.StartsWith("menu-only"))
            {
                play = false;
                steps = steps.Substring(9).TrimStart(';');
            }
            if (play)
            {
                Menu.Close();
                float t = Time.realtimeSinceStartup;
                if (client)
                {
                    while (!File.Exists(codeFile) && Time.realtimeSinceStartup - t < 45) yield return null;
                    if (File.Exists(codeFile)) Session.Join(File.ReadAllText(codeFile), null);
                    else Error("The host never got ready");
                }
                else if (errors.Count == 0) Session.Host(map);
                while (errors.Count == 0 && Session.Problem == "" && !Santa.Mine && Time.realtimeSinceStartup - t < 50)
                {
                    if (Session.Asking != null)
                    {
                        notes.Add("asked about: " + string.Join(", ", Session.Asking.ConvertAll(o => o.id + (o.known ? " (known)" : o.code ? " (program)" : "")).ToArray()));
                        Session.Answer = 1;
                        yield return null;
                    }
                    yield return null;
                }
                if (Online && !client && Santa.Mine)
                {
                    File.WriteAllText(codeFile, Session.Code);
                    t = Time.realtimeSinceStartup;
                    while (Santa.Living().FindAll(s => !s.IsBot).Count < 2 && Time.realtimeSinceStartup - t < 45) yield return null;
                    if (Santa.Living().FindAll(s => !s.IsBot).Count < 2) Error("The second player did not arrive");
                }
                if (Session.Problem != "") Error(Session.Problem);
                else if (!Santa.Mine) Error("The match did not start");
                else
                    notes.Add("In the match after " + (Time.realtimeSinceStartup - t0).ToString("0.0", Kit.Inv) + " s, map loaded in "
                        + Maps.LoadedIn.ToString("0.00", Kit.Inv) + " s");
                yield return new WaitForSeconds(1.5f);
            }
            if (!play || Santa.Mine)
                foreach (var raw in steps.Split(';'))
                {
                    var p = raw.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
                    if (p.Length == 0) continue;
                    float wait = 0;
                    string bad = null;
                    try { wait = Do(p); }
                    catch (Exception e) { bad = raw.Trim() + ": " + Mods.Real(e).Message; }
                    if (bad != null) Error(bad);
                    if (p[0] == "shot")
                    {
                        yield return new WaitForEndOfFrame();
                        Shot(p.Length > 1 ? p[1] : "shot" + (shots.Count + 1));
                    }
                    if (wait > 0) yield return new WaitForSeconds(wait);
                }
            // The host stays until the other player is done.
            if (Online && !client)
                for (float t = Time.realtimeSinceStartup; !File.Exists(waitFor) && Time.realtimeSinceStartup - t < 40;) yield return null;
            int frames = 0;
            float f0 = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - f0 < 1)
            {
                frames++;
                yield return null;
            }
            var mods = new List<object>();
            foreach (var m in Mods.All)
                if (Only.Contains(m.Id))
                {
                    var j = new JsonObject();
                    j.Set("id", m.Id);
                    j.Set("running", m.Active);
                    j.Set("problem", m.Problem);
                    mods.Add(j);
                }
            var r = new JsonObject();
            r.Set("ok", errors.Count == 0);
            r.Set("errors", errors);
            r.Set("warnings", Warnings);
            r.Set("notes", notes);
            r.Set("mods", mods);
            r.Set("weapons", Weapons.All.ConvertAll(w => (object)w.Id));
            r.Set("maps", Maps.All.ConvertAll(m => (object)m.Id));
            r.Set("emotes", Emotes.All.ConvertAll(e => (object)e.Id));
            r.Set("cosmetics", Cosmetics.All.Count);
            r.Set("map", Maps.Current != null ? Maps.Current.Id : "");
            r.Set("fps", frames);
            r.Set("screenshots", shots);
            File.WriteAllText(Path.Combine(outDir, "report.json"), Json.Write(r));
            yield return new WaitForSecondsRealtime(.3f);
            Application.Quit();
        }

        static void Shot(string name)
        {
            var t = new Texture2D(Screen.width, Screen.height, TextureFormat.RGB24, false);
            t.ReadPixels(new Rect(0, 0, Screen.width, Screen.height), 0, 0);
            t.Apply();
            foreach (char c in Path.GetInvalidFileNameChars()) name = name.Replace(c, '-');
            string p = Path.Combine(outDir, name + ".png");
            File.WriteAllBytes(p, t.EncodeToPNG());
            shots.Add(p);
            UnityEngine.Object.Destroy(t);
        }

        static float clickAt = -9;
        static Vector2 clicked;

        /// <summary>A click made by a test step.</summary>
        internal static bool Clicked(Rect r)
        {
            if (Time.realtimeSinceStartup - clickAt > .5f || Event.current.type != EventType.Repaint) return false;
            if (!r.Contains(GUIUtility.ScreenToGUIPoint(clicked))) return false;
            clickAt = -9;
            return true;
        }

        static readonly string[] NeedSanta = { "give", "dummy", "goto", "look", "emote", "attack", "walk", "run", "jump", "trick" };

        static Santa Other(Santa me)
        {
            var o = Santa.Living().Find(s => s != me && !s.IsPractice && !s.IsBot);
            if (!o) throw new Exception("there is no other player");
            return o;
        }

        static string Look(string what, Santa me)
        {
            switch (what)
            {
                case "weapon": return me && me.Weapon != null ? me.Weapon.Id : "none";
                case "other-weapon": return Other(me).Weapon != null ? Other(me).Weapon.Id : "none";
                case "other-emote": return Other(me).EmoteId ?? "none";
                case "map": return Maps.Current != null ? Maps.Current.Id : "original";
                case "alive": return Santa.Living().Count.ToString();
                case "update": return Updates.Ready ?? "none";
                case "screen": return Session.InMatch ? "match" : !Session.InMainMenu ? "loading" : Menu.Open && OldMenu() == 0 ? "menu" : "old-menu";
                case "mouse": return Cursor.visible && Cursor.lockState == CursorLockMode.None ? "free" : "locked";
                case "problem": return Session.Problem == "" ? "none" : "shown";
                case "song": return Music.Current != null ? Music.Current.Id : "original";
                case "songs": return Music.All.FindAll(s => s.clip != null && Array.IndexOf(AudioLibrary.Instance.CombatMusic, s.clip) >= 0).Count.ToString();
                case "mode": return Modes.Current != null ? Modes.Current.Id : "original";
                case "round": return GameModeManager.Instance.IsRoundActive() ? "running" : GameModeManager.Instance.HasRoundEnded() ? "over" : "waiting";
                case "points": return Score.Mine == null ? "none" : Score.Mine.Points.ToString();
                case "team": return Score.Mine == null ? "0" : Score.Mine.Team.ToString();
                case "health": return me ? me.State.HitPoints.ToString() : "0";
                case "sky": return Sky.Current != null ? "custom" : "original";
            }
            throw new Exception("I can check: weapon, other-weapon, other-emote, map, mode, round, points, team, health, alive, sky");
        }

        /// <summary>Tests leave the mouse alone. This hides it in a match, the way playing does.</summary>
        internal static bool MouseHidden;

        static int OldMenu()
        {
            int n = 0;
            foreach (var c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                if (c.isRootCanvas && c.enabled) n++;
            return n;
        }

        // Returns how long to wait before the next step.
        static float Do(string[] p)
        {
            var me = Santa.Mine;
            float s = F(p, 1, 1);
            if (!me && Array.IndexOf(NeedSanta, p[0]) >= 0)
                throw new Exception("your Santa is not alive at this point");
            switch (p[0])
            {
                case "wait":
                    return s;
                case "shot":
                    return 0;
                case "give":
                    {
                        var w = Weapons.Find(p[1]);
                        if (w == null) throw new Exception("no such weapon");
                        me.Equip(w);
                        return .4f;
                    }
                case "dummy":
                    {
                        var f = me.transform.forward;
                        Santa.SpawnPractice(me.transform.position + f * F(p, 1, 9) + Vector3.up * 2, Quaternion.LookRotation(-f));
                        return .8f;
                    }
                case "scene":
                    foreach (var g in UnityEngine.SceneManagement.SceneManager.GetActiveScene().GetRootGameObjects())
                    {
                        if (!g.activeSelf) continue;
                        var t = new HashSet<string>();
                        foreach (var c in g.GetComponentsInChildren<Component>())
                            if (c && !(c is Transform)) t.Add(c.GetType().Name);
                        notes.Add("scene: " + g.name + " at " + g.transform.position + ": " + string.Join(" ", new List<string>(t).ToArray()));
                    }
                    return 0;
                case "start":
                    Playing = true;
                    return .1f;
                // Santas stand still until a round runs, so start one.
                case "attack":
                case "walk":
                case "run":
                case "jump":
                case "trick":
                    if (!Playing && !GameModeManager.Instance.IsRoundActive()) Playing = true;
                    held[p[0]] = Time.time + F(p, 1, .3f);
                    return p.Length > 2 && p[2] == "and" ? 0 : F(p, 1, .3f);
                case "goto":
                    me.transform.position = new Vector3(F(p, 1, 0), F(p, 2, 0), F(p, 3, 0));
                    me.Velocity = Vector3.zero;
                    return .2f;
                case "look":
                    me.transform.localEulerAngles = new Vector3(0, F(p, 1, 0), 0);
                    me.Body.CameraRoot.localEulerAngles = new Vector3(F(p, 2, 0), 0, 0);
                    return .1f;
                case "map":
                    Maps.Change(p.Length > 1 ? p[1] : "");
                    return 1.5f;
                case "song":
                    if (p.Length > 1) Music.Play(Music.All.Find(x => x.Id == p[1]));
                    else Music.Next();
                    return .2f;
                case "mode":
                    Modes.Change(p.Length > 1 ? p[1] : "");
                    return .5f;
                case "say":
                    Net.Ask("say", string.Join(" ", p, 1, p.Length - 1));
                    return .4f;
                case "vote":
                    Net.Ask("vote", (int)s - 1);
                    return .3f;
                case "finish":
                    Modes.FinishByPoints();
                    return .5f;
                case "hurt":
                    Combat.Hurt(me, me, (int)s, Vector3.forward, null, "a test");
                    return .3f;
                case "score":
                    foreach (var x in Score.All)
                        notes.Add("score: " + x.Name + " points " + x.Points + " kills " + x.Kills + " deaths " + x.Deaths + " wins " + x.Wins + " team " + x.Team
                            + " level " + x.Level + " ping " + x.Ping + (x.Alive ? "" : " (out)"));
                    foreach (var x in Chat.Lines) notes.Add("chat: " + x.name + ": " + x.text);
                    notes.Add("round " + Look("round", me) + ", mode " + Modes.CurrentName + ", time left " + Mathf.CeilToInt(Modes.TimeLeft));
                    return 0;
                case "board":
                    Board = s > 0;
                    return .2f;
                case "click":
                    clicked = new Vector2(F(p, 1, 0) * Screen.width, F(p, 2, 0) * Screen.height);
                    clickAt = Time.realtimeSinceStartup;
                    return .4f;
                case "emote":
                    {
                        var e = Emotes.Find(p[1]);
                        if (e == null) throw new Exception("no such emote");
                        Emotes.Play(me, e);
                        return .5f;
                    }
                case "wear":
                    {
                        var c = Cosmetics.All.Find(x => x.Id == p[1]);
                        if (c == null) throw new Exception("no such cosmetic");
                        Cosmetics.Choose(c.Slot, c);
                        return .4f;
                    }
                case "disable":
                    {
                        var m = Mods.Find(p[1]);
                        m.Enabled = false;
                        Mods.Stop(m);
                        return .3f;
                    }
                case "enable":
                    {
                        var m = Mods.Find(p[1]);
                        m.Enabled = true;
                        Mods.StartNow(m);
                        return .3f;
                    }
                case "set":
                    {
                        var st = (p[1] == "santakit" ? Kit.Settings : Mods.Find(p[1]).Instance.Settings).All.Find(x => x.Key == p[2]);
                        if (st == null) throw new Exception("no such setting");
                        st.Value = F(p, 3, 0);
                        return .1f;
                    }
                case "menu":
                    Menu.Show(p.Length > 1 ? p[1] : "play");
                    return .4f;
                case "leave":
                    Menu.Close();
                    Session.Leave();
                    return .1f;
                case "host":
                    MouseHidden = false;
                    Session.Host(p.Length > 1 ? p[1] : "");
                    return .1f;
                case "hide-mouse":
                    MouseHidden = true;
                    return .1f;
                case "close":
                    Menu.Close();
                    return .2f;
                case "window":
                    Display.Mode.Index = (int)s;
                    Display.ApplyWindow();
                    return 1.5f;
                case "quality":
                    Display.Preset.Index = (int)s;
                    return .3f;
                case "bloom":
                    Display.Bloom.On = s > 0;
                    return .2f;
                case "expect":
                    {
                        if (p.Length < 3) throw new Exception("say what to expect, like: expect weapon skateboard");
                        string got = Look(p[1], me);
                        if (got != p[2]) throw new Exception("expected " + p[2] + ", got " + got);
                        notes.Add("ok: " + string.Join(" ", p));
                        return 0;
                    }
                case "give-other":
                    {
                        var w = Weapons.Find(p[1]);
                        if (w == null) throw new Exception("no such weapon");
                        Other(me).Equip(w);
                        return .5f;
                    }
                // Host: put the other player in front of you, face to face.
                case "duel":
                    {
                        var o = Other(me);
                        var ahead = me.transform.forward;
                        o.transform.position = me.transform.position + ahead * F(p, 1, 8) + Vector3.up;
                        o.transform.rotation = Quaternion.LookRotation(-ahead);
                        o.Velocity = Vector3.zero;
                        return .5f;
                    }
                case "net":
                    notes.Add("region " + Link.NameOf(Link.Want) + ", ping " + Link.Ping + " ms, nearest " + Link.PingTo(Link.Mine) + " ms, game's own region "
                        + Link.PingTo("us") + " ms");
                    return 0;
                case "log":
                    if (!me || !me.Valid)
                    {
                        notes.Add("out of the match, others " + Santa.Living().Count);
                        return 0;
                    }
                    foreach (var o in Santa.Living())
                        if (o != me)
                            notes.Add("other: " + o.DisplayName + " at " + o.transform.position + ", health " + o.State.HitPoints + ", weapon "
                                + Weapons.NameOf(o) + (o.Emoting ? ", dancing " + o.EmoteId : "") + (o.outfit != null ? ", outfit " + o.outfit : ""));
                    notes.Add("position " + me.transform.position + ", health " + me.State.HitPoints + ", weapon " + Weapons.NameOf(me) + ", others "
                        + (Santa.Living().Count - 1) + ", fps " + Mathf.RoundToInt(1 / Time.smoothDeltaTime));
                    return 0;
            }
            throw new Exception("unknown step");
        }
    }
}
