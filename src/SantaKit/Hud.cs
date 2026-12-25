using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace SantaKit
{
    /// <summary>Everything on the screen during a match. Takes the place of the game's own bars and big letters, unless the player wants those back.</summary>
    public static class Hud
    {
        class Feed
        {
            public string killer, victim, how;
            public int killerTeam, victimTeam;
            public bool mine;
            public float at;
        }

        public static Setting On, Markers, Edges, ShowFeed, ShowPing, Board;
        static readonly List<Feed> feed = new List<Feed>();
        static readonly List<CanvasGroup> old = new List<CanvasGroup>();
        static readonly string[] oldNames = { "RespawnButtonMenu", "HealthBar", "StaminaBar", "CrossbowUI", "RoundStartCountDownDisplay", "WinnerPanel" };
        static Santa last;
        static PickupItemController near;
        static float shown = 1, lag = 1, hurt, hitAt = -9, killAt = -9, scan, weaponAt, diedAt, startAt = -9, endAt = -9, countAt, streakAt = -9;
        static int lastHp = -1, hitSum, countWas = -1, streak;
        static string weaponWas = "", victim = "";
        static bool active;
        static Texture2D edge;

        internal static void Init()
        {
            var s = Kit.Settings;
            On = s.Toggle("hud", "SantaKit's display", true, "Off brings back the game's own bars");
            Markers = s.Toggle("markers", "Hit markers and damage", true);
            Edges = s.Toggle("edges", "Red edges when hurt", true);
            ShowFeed = s.Toggle("feed", "Show who got whom", true);
            ShowPing = s.Toggle("showping", "Show ping and frames per second", true);
            Board = s.Hotkey("boardkey", "Scoreboard (hold)", KeyCode.Tab);
            Net.Listen("hit", v =>
            {
                var x = Santa.FromKey(v[0]);
                if (!x || !x.IsMine) return;
                if (Time.time - hitAt > 1.1f) hitSum = 0;
                hitSum += Net.ToWhole(v[1]);
                hitAt = Time.time;
                if (v[2] == "1") killAt = Time.time;
            }, false);
            Net.Listen("death", v =>
            {
                var me = Score.Mine;
                var f = new Feed { killer = v[0], victim = v[1], how = v[2], killerTeam = Net.ToWhole(v[3]), victimTeam = Net.ToWhole(v[4]), at = Time.time };
                f.mine = me != null && (v[6] == me.Key || v[7] == me.Key);
                feed.Add(f);
                if (feed.Count > 6) feed.RemoveAt(0);
                if (me != null && v[6] == me.Key)
                {
                    victim = v[1];
                    streak = Net.ToWhole(v[5]);
                    streakAt = Time.time;
                }
                Stats.Death(v[6], v[7], Net.ToWhole(v[5]));
            }, false);
        }

        internal static void Reset()
        {
            feed.Clear();
            old.Clear();
            last = null;
            near = null;
            hurt = 0;
            active = false;
            startAt = endAt = hitAt = killAt = streakAt = -9;
            countWas = -1;
            diedAt = 0;
        }

        // The old displays keep running, because they also play the sounds. They just can't be seen.
        static void HideOld()
        {
            if (old.Count == 0)
            {
                var root = UIRoot.Instance;
                if (!root) return;
                foreach (var n in oldNames)
                {
                    var t = root.transform.Find(n);
                    if (!t) continue;
                    var g = t.GetComponent<CanvasGroup>();
                    old.Add(g ? g : t.gameObject.AddComponent<CanvasGroup>());
                }
            }
            foreach (var g in old)
                if (g) g.alpha = On.On ? 0 : 1;
        }

        internal static void Tick(float dt)
        {
            HideOld();
            var me = Santa.Mine;
            if (me != last)
            {
                if (!me)
                {
                    diedAt = Time.time;
                    Kit.NoToast();
                }
                last = me;
                lastHp = -1;
                shown = lag = 1;
                hurt = 0;
                near = null;
            }
            bool a = GameModeManager.Instance.IsRoundActive();
            if (a != active)
            {
                active = a;
                if (a) startAt = Time.time;
                else endAt = Time.time;
            }
            hurt = Mathf.MoveTowards(hurt, 0, dt * 1.4f);
            if (!me || !me.Valid) return;
            int hp = me.State.HitPoints;
            if (lastHp >= 0 && hp < lastHp)
            {
                hurt = Mathf.Min(1, hurt + .35f + (lastHp - hp) / 90f);
                if (On.On) Fx.ShakeAmount = Mathf.Max(Fx.ShakeAmount, .45f);
            }
            lastHp = hp;
            float f = Mathf.Clamp01(hp / (float)Mathf.Max(1, me.Body.StartHitpoints));
            shown = Mathf.MoveTowards(shown, f, dt * 4);
            lag = lag < shown ? shown : Mathf.MoveTowards(lag, shown, dt * .45f);
            if ((scan -= dt) > 0) return;
            scan = .15f;
            near = null;
            float best = 5;
            foreach (var p in Object.FindObjectsOfType<PickupItemController>())
            {
                float d = (p.transform.position - me.transform.position).magnitude;
                if (d < best)
                {
                    best = d;
                    near = p;
                }
            }
        }

        internal static bool TableOpen { get { return Session.InMatch && !Chat.Open && (Dev.Board || Input.GetKey(Board.KeyCode)); } }

        // ---- drawing ----
        internal static void Draw()
        {
            float u = Ui.U, w = Screen.width, h = Screen.height;
            var me = Santa.Mine;
            if (!On.On)
            {
                if (me && me.Alive && IsGun(me) && me.Weapon != null && !Kit.HideCrosshair) Crosshair(w / 2, h / 2, u, Color.white);
                Chat.Draw(u, h - u * 9);
                if (TableOpen) Table();
                return;
            }
            if (hurt > 0) Vignette(new Color(.85f, .02f, .05f, hurt * .75f));
            if (me && me.Alive)
            {
                if (shown < .3f) Vignette(new Color(.8f, 0, .04f, .22f + .14f * Mathf.Sin(Time.time * 6)));
                Health(me, new Rect(u * 1.2f, h - u * 5.4f, u * 18, u * 4.2f), u);
                HeldWeapon(me, new Rect(w - u * 19.2f, h - u * 5.4f, u * 18, u * 4.2f), u);
                if (IsGun(me) && !Kit.HideCrosshair) Crosshair(w / 2, h / 2, u, Weapons.ColorOf(me.Weapon != null ? me.Weapon.Rarity : Rarity.Common));
                if (near && near.entity && near.entity.isAttached) Prompt(h * .7f, u);
            }
            else if (active) Waiting(u, w, h);
            if (Markers.On) Marker(w / 2, h / 2, u);
            Top(u, w);
            if (ShowFeed.On) DrawFeed(u, w);
            Center(u, w, h);
            Chat.Draw(u, h - u * 6.4f);
            if (TableOpen) Table();
        }

        static bool IsGun(Santa me)
        {
            int slot = me.State.EquippedWeapon;
            return slot == 2 || slot == 3 || (me.Weapon != null && !(me.Weapon is Ride) && !(me.Weapon is MeleeWeapon));
        }

        static void Vignette(Color c)
        {
            if (!Edges.On || Event.current.type != EventType.Repaint) return;
            if (!edge) edge = Fx.Tex(64, 64, (x, y) =>
            {
                return new Color(1, 1, 1, Mathf.Clamp01((x * x + y * y - .55f) * 1.1f));
            });
            GUI.color = c;
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), edge);
            GUI.color = Color.white;
        }

        static string Clock(float s)
        {
            int n = Mathf.CeilToInt(s);
            return n / 60 + ":" + (n % 60).ToString("00");
        }

        // The middle of the top edge: what is being played and how it stands.
        static void Top(float u, float w)
        {
            if (ShowPing.On)
            {
                int p = Link.Ping;
                string s = Mathf.RoundToInt(1 / Mathf.Max(.001f, Time.smoothDeltaTime)) + " fps" + (Session.Offline || !Session.Modded && BoltNetwork.isServer ? ""
                    : BoltNetwork.isServer ? "   hosting" : "   " + p + " ms");
                Ui.Text(new Rect(u * 1.2f, u * .7f, u * 14, u * 1.2f), s, .72f, p > 150 ? new Color(1, .6f, .4f, .9f) : new Color(1, 1, 1, .6f));
            }
            var g = GameModeManager.Instance;
            var m = Modes.Current;
            float x = w / 2, y = u * .8f;
            if (!active)
            {
                if (g.IsWaitingForRoundToStart()) Pill(x, y, u, Session.Modded ? Modes.CurrentName : "Last Santa Standing", Ui.Gold);
                return;
            }
            var mine = Score.Mine;
            if (m != null && m.Teams > 0)
            {
                int my = mine == null ? 0 : mine.Team;
                for (int i = 1; i <= 2; i++)
                {
                    var r = new Rect(i == 1 ? x - u * 10.6f : x + u * 3.4f, y, u * 7.2f, u * 2.6f);
                    Ui.Fill(r, Palette.Alpha(Color.Lerp(Score.TeamColors[i], Color.black, .45f), my == i ? .92f : .6f), 2);
                    Ui.Text(new Rect(r.x + u * .8f, r.y, r.width - u * 1.6f, r.height), Score.TeamNames[i], .85f, Color.white,
                        i == 1 ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
                    Ui.Big(new Rect(r.x + u * .8f, r.y, r.width - u * 1.6f, r.height), Score.TeamPoints(i).ToString(), 1.7f, Color.white,
                        i == 1 ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
                }
                Mid(new Rect(x - u * 3.1f, y, u * 6.2f, u * 2.6f), u, m);
                return;
            }
            if (m == null || !m.Respawns)
            {
                int left = Santa.Living().Count;
                var r = new Rect(x - u * 5, y, u * 10, u * 2.6f);
                Ui.Fill(r, Ui.Glass, 2);
                float tw = Modes.TimeLeft > 0 ? u * 3.6f : 0;
                Ui.Big(new Rect(r.x + u * .8f, r.y, u * 2.6f, r.height), left.ToString(), 1.8f, left <= 3 ? Ui.Gold : Color.white, TextAnchor.MiddleRight);
                Ui.Text(new Rect(r.x + u * 3.8f, r.y, u * 6, r.height), left == 1 ? "Santa left" : "Santas left", .9f, new Color(1, 1, 1, .85f));
                if (tw > 0) Ui.Text(new Rect(x - u * 5, r.yMax, u * 10, u * 1.4f), Clock(Modes.TimeLeft), .85f, Color.white, TextAnchor.MiddleCenter);
                return;
            }
            // Everyone for themselves: you, and who you have to beat.
            var all = Score.All;
            Player rival = null;
            foreach (var p in all)
                if (p != mine)
                {
                    rival = p;
                    break;
                }
            Mid(new Rect(x - u * 3.1f, y, u * 6.2f, u * 2.6f), u, m);
            if (mine != null) Side(new Rect(x - u * 12.4f, y, u * 9, u * 2.6f), u, "You", mine.Points, true, all.Count > 0 && all[0] == mine);
            if (rival != null) Side(new Rect(x + u * 3.4f, y, u * 9, u * 2.6f), u, rival.Name, rival.Points, false, all[0] == rival);
        }

        static void Mid(Rect r, float u, GameMode m)
        {
            Ui.Fill(r, Ui.Glass, 2);
            bool hurry = Modes.TimeLeft > 0 && Modes.TimeLeft < 15;
            if (Modes.TimeLeft > 0)
                Ui.Big(new Rect(r.x, r.y + u * .1f, r.width, m.PointsToWin > 0 ? u * 1.7f : r.height), Clock(Modes.TimeLeft), 1.4f,
                    hurry ? new Color(1, .45f, .4f) : Color.white, TextAnchor.MiddleCenter);
            if (m.PointsToWin > 0)
                Ui.Text(new Rect(r.x, r.y + u * 1.55f, r.width, u), "first to " + m.PointsToWin, .68f, Ui.Dim, TextAnchor.MiddleCenter);
        }

        static void Side(Rect r, float u, string name, int points, bool left, bool leads)
        {
            Ui.Fill(r, left ? Palette.Alpha(Ui.Accent, .8f) : Ui.Glass, 2);
            var t = new Rect(r.x + u * .8f, r.y, r.width - u * 3.6f, r.height);
            if (!left) t.x += u * 2;
            Ui.Text(t, Ui.Fit(name, .85f, t.width), .85f, leads ? Ui.Gold : Color.white, left ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
            Ui.Big(new Rect(r.x + u * .8f, r.y, r.width - u * 1.6f, r.height), points.ToString(), 1.7f, Color.white,
                left ? TextAnchor.MiddleRight : TextAnchor.MiddleLeft);
        }

        static void Pill(float x, float y, float u, string s, Color c)
        {
            float w = Ui.TextWidth(s, .95f) + u * 2.4f;
            var r = new Rect(x - w / 2, y, w, u * 2);
            Ui.Fill(r, Ui.Glass, 3);
            Ui.Text(r, s, .95f, c, TextAnchor.MiddleCenter);
        }

        static void Bar(Rect r, float back, float front, Color c)
        {
            Ui.Fill(r, new Color(0, 0, 0, .55f), 1);
            if (back > front) Ui.Fill(new Rect(r.x, r.y, r.width * back, r.height), new Color(1, 1, 1, .75f), 1);
            Ui.Fill(new Rect(r.x, r.y, r.width * front, r.height), c, 1);
            Ui.Fill(new Rect(r.x + 2, r.y + 2, Mathf.Max(0, r.width * front - 4), r.height * .28f), new Color(1, 1, 1, .18f), 1);
        }

        static void Health(Santa me, Rect r, float u)
        {
            Ui.Fill(r, Ui.Glass, 2);
            Ui.Stripes(new Rect(r.x, r.y, u * .5f, r.height), 1);
            bool low = shown < .3f;
            Ui.Big(new Rect(r.x + u * 1.1f, r.y + u * .25f, u * 4.6f, u * 2.9f), Mathf.Max(0, me.State.HitPoints).ToString(), 2.5f,
                low ? new Color(1, .42f, .4f) : Color.white, TextAnchor.MiddleLeft);
            float x = r.x + u * 5.9f, w = r.xMax - x - u;
            var c = low ? new Color(.95f, .2f, .2f) : Color.Lerp(new Color(1, .7f, .25f), Ui.Good, Mathf.Clamp01(shown * 2 - .8f));
            Bar(new Rect(x, r.y + u * 1.05f, w, u * 1.25f), lag, shown, c);
            float s = Mathf.Clamp01(me.Stamina / Mathf.Max(.01f, me.Body.StartStamina));
            Bar(new Rect(x, r.y + u * 2.75f, w, u * .45f), 0, s, s < .2f ? new Color(1, .55f, .2f) : new Color(.45f, .82f, 1));
        }

        static void HeldWeapon(Santa me, Rect r, float u)
        {
            var w = me.Weapon;
            int slot = me.State.EquippedWeapon;
            string name = Weapons.NameOf(me);
            if (name != weaponWas)
            {
                weaponWas = name;
                weaponAt = Time.time;
            }
            var c = slot == 0 ? new Color(1, 1, 1, .5f) : Weapons.ColorOf(w != null ? w.Rarity : Rarity.Common);
            bool gun = IsGun(me), counts = gun && (w == null || w.Ammo > 0);
            Ui.Fill(r, Ui.Glass, 2);
            Ui.Fill(new Rect(r.xMax - u * .5f, r.y, u * .5f, r.height), c, 1);
            float x = r.x + u, right = r.xMax - u * 1.3f - (counts ? u * 4.6f : 0);
            float pop = 1 + .22f * Mathf.Clamp01(1 - (Time.time - weaponAt) * 4);
            Ui.Big(new Rect(x, r.y + u * .55f, right - x, u * 1.8f), Ui.Fit(name, 1.25f, right - x), 1.25f * pop, Color.white, TextAnchor.MiddleRight);
            string hint = slot == 0 ? "Grab a present" : w is Ride || slot == 4 ? Controls.Sprint.Shown + " to charge" : gun ? "" : "Click to swing";
            if (!counts)
            {
                Ui.Text(new Rect(x, r.y + u * 2.4f, right - x, u * 1.2f), hint, .78f, Ui.Dim, TextAnchor.MiddleRight);
                return;
            }
            int ammo = me.Ammo, max = w != null ? w.Ammo : Mathf.Max(ammo, 15);
            Ui.Big(new Rect(right + u * .2f, r.y + u * .3f, u * 4.4f, u * 2.9f), ammo.ToString(), 2.5f, ammo <= max * .25f ? new Color(1, .5f, .4f)
                : Color.white, TextAnchor.MiddleRight);
            int n = Mathf.Min(max, 20);
            float step = (right - x) / n;
            for (int i = 0; i < n; i++)
                Ui.Fill(new Rect(x + i * step, r.y + u * 2.85f, step * .7f, u * .4f),
                    i >= n - Mathf.CeilToInt(ammo * (float)n / max) ? c : new Color(1, 1, 1, .16f));
        }

        static void Crosshair(float x, float y, float u, Color c)
        {
            float a = u * .35f, l = u * .5f;
            for (int k = 0; k < 2; k++)
            {
                float t = k == 0 ? 4 : 2;
                var q = k == 0 ? new Color(0, 0, 0, .4f) : Color.white;
                float o = k == 0 ? 1 : 0;
                Ui.Fill(new Rect(x - a - l - o, y - t / 2, l + 2 * o, t), q);
                Ui.Fill(new Rect(x + a - o, y - t / 2, l + 2 * o, t), q);
                Ui.Fill(new Rect(x - t / 2, y - a - l - o, t, l + 2 * o), q);
                Ui.Fill(new Rect(x - t / 2, y + a - o, t, l + 2 * o), q);
            }
            Ui.Fill(new Rect(x - 1, y - 1, 2, 2), c);
        }

        static void Marker(float x, float y, float u)
        {
            float a = Mathf.Clamp01(1.2f - (Time.time - hitAt) * 1.6f);
            bool k = Time.time - killAt < 1;
            if (a > 0)
            {
                var m = GUI.matrix;
                for (int i = 0; i < 4; i++)
                {
                    GUIUtility.RotateAroundPivot(45 + i * 90, new Vector2(x, y));
                    Ui.Fill(new Rect(x + u * .5f, y - 1.5f, u * .8f, 3), k ? new Color(1, .25f, .25f, a) : new Color(1, 1, 1, a));
                    GUI.matrix = m;
                }
                Ui.Big(new Rect(x + u * 1.6f, y - u * 2.4f, u * 6, u * 1.6f), hitSum.ToString(), 1.25f, Palette.Alpha(k ? Ui.Gold : Color.white, a));
            }
            float b = Mathf.Clamp01(2.4f - (Time.time - streakAt));
            if (b <= 0) return;
            string[] words = { "", "", "DOUBLE TROUBLE", "HAT TRICK", "ON FIRE", "UNSTOPPABLE" };
            Ui.Text(new Rect(x - u * 15, y + u * 5, u * 30, u * 1.6f), "You got " + victim, 1.05f, new Color(1, 1, 1, b), TextAnchor.MiddleCenter);
            if (streak > 1)
                Ui.Big(new Rect(x - u * 15, y + u * 6.4f, u * 30, u * 2), words[Mathf.Min(streak, 5)], 1.4f, Palette.Alpha(Ui.Gold, b), TextAnchor.MiddleCenter);
        }

        static void Prompt(float y, float u)
        {
            var w = Presents.In(near);
            string s = Presents.NameOf(near), k = Controls.PickUp.Shown;
            float tw = Ui.TextWidth(s, 1.05f), kw = Mathf.Max(u * 1.6f, Ui.TextWidth(k, 1) + u * .8f), W = tw + kw + u * 2.4f;
            var r = new Rect((Screen.width - W) / 2, y, W, u * 2.4f);
            Ui.Fill(r, Ui.Glass, 2);
            Ui.Fill(new Rect(r.x + u * .5f, r.yMax - u * .15f, r.width - u, u * .15f), Weapons.ColorOf(w != null ? w.Rarity : Rarity.Common));
            var key = new Rect(r.x + u * .6f, r.y + u * .4f, kw, u * 1.6f);
            Ui.Fill(key, new Color(1, 1, 1, .92f), 1);
            Ui.Text(key, k, 1, new Color(.05f, .07f, .13f), TextAnchor.MiddleCenter, false, false);
            Ui.Text(new Rect(key.xMax + u * .8f, r.y, tw + u, r.height), s, 1.05f, Color.white);
        }

        static void Waiting(float u, float w, float h)
        {
            var m = Modes.Current;
            string big = "You're out", small = "Watching until the next round";
            if (m != null && m.Respawns)
            {
                float s = m.RespawnDelay - (Time.time - diedAt);
                big = "Back in " + Mathf.Max(1, Mathf.CeilToInt(s));
                small = "";
            }
            Ui.Big(new Rect(0, h - u * 8.5f, w, u * 2.4f), big, 1.7f, Color.white, TextAnchor.MiddleCenter);
            Ui.Text(new Rect(0, h - u * 6.2f, w, u * 1.4f), small, .9f, Ui.Dim, TextAnchor.MiddleCenter);
        }

        static void DrawFeed(float u, float w)
        {
            float y = u * .8f;
            foreach (var f in feed)
            {
                float a = Mathf.Clamp01(6 - (Time.time - f.at));
                if (a <= 0) continue;
                float vw = Ui.TextWidth(f.victim, .84f), hw = Ui.TextWidth(f.how, .74f), kw = f.killer == "" ? 0 : Ui.TextWidth(f.killer, .84f) + u * .8f;
                float W = vw + hw + kw + u * 2.4f;
                var r = new Rect(w - W - u * 1.2f, y, W, u * 1.65f);
                Ui.Fill(r, f.mine ? Palette.Alpha(Ui.Accent, .75f * a) : Palette.Alpha(Ui.Glass, Ui.Glass.a * a), 2);
                float x = r.x + u * .8f;
                System.Func<int, Color> c = t => Palette.Alpha(t == 0 ? Color.white : Color.Lerp(Score.TeamColors[t], Color.white, .3f), a);
                if (kw > 0)
                {
                    Ui.Text(new Rect(x, r.y, kw, r.height), f.killer, .84f, c(f.killerTeam));
                    x += kw;
                    Ui.Text(new Rect(x, r.y, hw, r.height), f.how, .74f, new Color(1, 1, 1, .6f * a));
                    Ui.Text(new Rect(x + hw + u * .8f, r.y, vw, r.height), f.victim, .84f, c(f.victimTeam));
                }
                else
                {
                    Ui.Text(new Rect(x, r.y, vw, r.height), f.victim, .84f, c(f.victimTeam));
                    Ui.Text(new Rect(x + vw + u * .6f, r.y, hw, r.height), f.how, .74f, new Color(1, 1, 1, .6f * a));
                }
                y += u * 1.9f;
            }
        }

        // Countdown, start, winner and votes.
        static void Center(float u, float w, float h)
        {
            var g = GameModeManager.Instance;
            float y = h * .2f;
            if (g.HasRoundEnded())
            {
                float t = Mathf.Clamp01((Time.time - endAt) * 3);
                var r = new Rect(0, y - u * .4f, w, u * 6.4f);
                Ui.Band(r, new Color(.03f, .04f, .09f, .82f * t));
                Ui.Stripes(new Rect(w / 2 - u * 9 * t, r.y, u * 18 * t, u * .35f), 0);
                Ui.Text(new Rect(0, y + u * .3f, w, u * 1.6f), "WINNER", .95f, Palette.Alpha(Ui.Gold, t), TextAnchor.MiddleCenter);
                Ui.Big(new Rect(0, y + u * 1.6f, w, u * 3.6f), Kit.Plain(g.GetRoundWinnerName(), 30), 2.8f, new Color(1, 1, 1, t), TextAnchor.MiddleCenter);
                if (Vote.Open) Votes(u, w, y + u * 8);
                return;
            }
            if (g.IsWaitingForRoundToStart())
            {
                int n = g.GetVisualSecondsToGameStart();
                int people = Santa.Living().Count;
                if (people < 2 && !Session.Offline || n <= 0)
                {
                    Ui.Big(new Rect(0, y, w, u * 2.6f), "Waiting for players", 1.8f, Color.white, TextAnchor.MiddleCenter);
                    if (Session.Hosting && !Session.Offline)
                        Ui.Text(new Rect(0, y + u * 2.6f, w, u * 1.5f), "Invite friends from the menu (" + Kit.MenuKey.Shown + "), or share " + Session.Code, .95f, Ui.Dim, TextAnchor.MiddleCenter);
                    return;
                }
                if (n != countWas)
                {
                    countWas = n;
                    countAt = Time.time;
                }
                float k = 1 + .35f * Mathf.Clamp01(1 - (Time.time - countAt) * 4);
                var m = Modes.Current;
                Ui.Text(new Rect(0, y, w, u * 1.6f), m == null ? "Last Santa standing wins" : m.Goal != "" ? m.Goal : m.Description, 1.15f, Color.white, TextAnchor.MiddleCenter);
                Ui.Big(new Rect(0, y + u * 1.6f, w, u * 6), n.ToString(), 4.4f * k, n <= 3 ? Ui.Gold : Color.white, TextAnchor.MiddleCenter);
                return;
            }
            countWas = -1;
            float s = Time.time - startAt;
            if (s >= 2) return;
            float a = Mathf.Clamp01((2 - s) * 2);
            Ui.Big(new Rect(0, y + u, w, u * 5), "HO HO GO!", 3.6f + Mathf.Clamp01(1 - s * 4), Palette.Alpha(Ui.Gold, a), TextAnchor.MiddleCenter);
        }

        static void Votes(float u, float w, float y)
        {
            var l = Vote.Choices;
            float cw = u * 15, x = (w - (l.Count * (cw + u) - u)) / 2;
            Ui.Text(new Rect(0, y - u * 1.9f, w, u * 1.5f), l.Count < 2 ? "Next up" : "What next? Press 1 to " + l.Count + "     " + Mathf.CeilToInt(Vote.Ends - Time.time), 1, Color.white, TextAnchor.MiddleCenter);
            for (int i = 0; i < l.Count; i++)
            {
                var r = new Rect(x + i * (cw + u), y, cw, u * 5.4f);
                bool on = Vote.Mine == i;
                Ui.Fill(r, on ? Palette.Alpha(Ui.Accent, .92f) : Ui.Glass, 3);
                Ui.Big(new Rect(r.x + u, r.y + u * .4f, u * 2, u * 2.2f), (i + 1).ToString(), 1.7f, on ? Color.white : Ui.Gold);
                Ui.Text(new Rect(r.x + u, r.y + u * .5f, cw - u * 2, u * 2), l[i].votes == 0 ? "" : l[i].votes + (l[i].votes == 1 ? " vote" : " votes"), .8f, Color.white, TextAnchor.MiddleRight);
                Ui.Text(new Rect(r.x + u, r.y + u * 2.4f, cw - u * 2, u * 1.4f), Ui.Fit(Maps.NameOf(l[i].map), 1.05f, cw - u * 2), 1.05f, Color.white);
                Ui.Text(new Rect(r.x + u, r.y + u * 3.7f, cw - u * 2, u * 1.2f), Modes.NameOf(l[i].mode), .82f, new Color(1, 1, 1, .75f));
            }
        }

        // ---- scoreboard ----
        static void Table()
        {
            var l = Score.All;
            float u = Ui.U, W = Mathf.Min(Screen.width * .86f, u * 46), H = u * (7 + Mathf.Max(1, l.Count) * 2.05f);
            var p = new Rect((Screen.width - W) / 2, Mathf.Max(u * 2, (Screen.height - H) / 2), W, H);
            Ui.Fill(p, Ui.Dark, 3);
            Ui.Stripes(new Rect(p.x + u * 1.4f, p.y, W - u * 2.8f, u * .3f), 0);
            Ui.Big(new Rect(p.x + u * 1.5f, p.y + u * .9f, W, u * 2.2f), Session.Modded ? Modes.CurrentName : "Last Santa Standing", 1.7f, Color.white);
            Ui.Text(new Rect(p.x, p.y + u * .9f, W - u * 1.5f, u * 2.2f), Maps.Current != null ? Maps.Current.Name : "Original map", 1, Ui.Gold, TextAnchor.MiddleRight);
            var m = Modes.Current;
            bool points = m != null;
            float[] at = { .5f, .605f, .7f, .8f, .92f };
            string[] head = { points ? "POINTS" : "", "WINS", "KILLS", "DEATHS", "PING" };
            for (int i = 0; i < 5; i++)
                Ui.Text(new Rect(p.x + W * at[i] - u * 3, p.y + u * 3.7f, u * 6, u * 1.3f), head[i], .68f, Ui.Dim, TextAnchor.MiddleCenter);
            if (l.Count == 0)
                Ui.Text(new Rect(p.x, p.y + u * 5.2f, W, u * 1.8f), Session.Modded ? "Counting..." : "Scores are kept in SantaKit matches", 1, Ui.Dim, TextAnchor.MiddleCenter);
            if (m != null && m.Teams > 0) l.Sort((a, b) => a.Team != b.Team ? a.Team.CompareTo(b.Team) : b.Points.CompareTo(a.Points));
            var mine = Score.Mine;
            for (int i = 0; i < l.Count; i++)
            {
                var r = l[i];
                var q = new Rect(p.x + u * .8f, p.y + u * (5.1f + i * 2.05f), W - u * 1.6f, u * 1.85f);
                Ui.Fill(q, r == mine ? Palette.Alpha(Ui.Accent, .8f) : Ui.Card, 2);
                if (r.Team > 0) Ui.Fill(new Rect(q.x, q.y, u * .4f, q.height), Score.TeamColors[r.Team], 1);
                var c = r.Alive || !active ? Color.white : Ui.Faint;
                Ui.Text(new Rect(q.x + u * .9f, q.y, u * 2, q.height), r.IsBot ? "" : Mathf.Max(1, r.Level).ToString(), .8f, Ui.Gold);
                Ui.Text(new Rect(q.x + u * 2.9f, q.y, W * .4f, q.height), r.Name, 1, c);
                string[] v = { points ? r.Points.ToString() : "", r.Wins.ToString(), r.Kills.ToString(), r.Deaths.ToString(),
                    r.IsBot ? "bot" : r.IsHost ? "host" : r.Ping.ToString() };
                for (int k = 0; k < 5; k++)
                    Ui.Text(new Rect(p.x + W * at[k] - u * 3, q.y, u * 6, q.height), v[k], 1, k == 1 && r.Wins > 0 ? Ui.Gold : c, TextAnchor.MiddleCenter);
            }
        }

        // The little "F" of the game. Ours says what is inside.
        [HarmonyPatch(typeof(PickupItemController), "isLocalPlayerInRange")]
        static class NoOldPrompt
        {
            static bool Prefix(ref bool __result)
            {
                __result = false;
                return !On.On;
            }
        }
    }
}
