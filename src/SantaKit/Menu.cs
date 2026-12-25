using System;
using System.Collections.Generic;
using UnityEngine;

namespace SantaKit
{
    /// <summary>The menu: play, mods, outfit and settings. Also takes the place of the game's pause menu.</summary>
    public static class Menu
    {
        static readonly string[] pages = { "play", "mods", "outfit", "settings" }, labels = { "Play", "Mods", "My Santa", "Settings" };
        static int page, settingsTab, playTab, hostTab;
        static float pickScroll;
        static bool open, firstMenu = true;
        static float slide, modScroll, infoScroll, setScroll, listScroll, mapScroll, modeScroll, playerScroll;
        static int matchTab;
        static string category = "All", code = "";
        static ModInfo picked;
        static readonly List<Canvas> hidden = new List<Canvas>();
        static bool uiOff;
        public static bool Open { get { return open; } }

        /// <summary>How far the outfit camera has swung round, 0 to 1.</summary>
        internal static float Mirror, MirrorYaw = 205;

        public static void Show(string name)
        {
            int i = Array.IndexOf(pages, name);
            if (i >= 0) page = i;
            else if (name == "graphics" || name == "controls" || name == "sound")
            {
                page = 3;
                settingsTab = name == "graphics" ? 0 : name == "controls" ? 1 : 2;
            }
            else if (name == "hostmods")
            {
                page = 0;
                playTab = 2;
                hostTab = 1;
            }
            else if (name == "host")
            {
                page = 0;
                playTab = 2;
            }
            else if (name == "find")
            {
                page = 0;
                playTab = 1;
            }
            else if (name == "modes" || name == "players")
            {
                page = 0;
                matchTab = name == "modes" ? 1 : 2;
            }
            open = true;
            Ui.StopListening();
        }

        public static void Close()
        {
            open = false;
            GUIUtility.keyboardControl = 0;
            Ui.StopListening();
        }

        public static void Toggle()
        {
            if (Ui.Listening || Chat.Open) return;
            if (open) Close();
            else
            {
                if (Session.InMatch) page = 0;
                open = true;
            }
        }

        internal static void Tick()
        {
            if (Session.InMainMenu && firstMenu && Camera.allCamerasCount > 0)
            {
                firstMenu = false;
                if (Kit.OpenAtStart.On && !Dev.Active) Show("play");
            }
            if (!Session.InMainMenu && !Session.InMatch) open = false;
            if (Kit.MenuKey.KeyCode != KeyCode.None && Input.GetKeyDown(Kit.MenuKey.KeyCode) && !Ui.Listening && !Chat.Open
                && (Session.InMatch || Session.InMainMenu))
                Toggle();
            Preview.Tick();
            slide = Mathf.MoveTowards(slide, open ? 1 : 0, Time.unscaledDeltaTime * 6);
            Mirror = Mathf.MoveTowards(Mirror, open && page == 2 && Session.InMatch ? 1 : 0, Time.unscaledDeltaTime * 2.5f);
            if (Mirror > 0 && Input.GetMouseButton(0) && Input.mousePosition.x > Screen.width * .6f)
                MirrorYaw += Input.GetAxisRaw("Mouse X") * 6;
            if (Session.InMainMenu)
            {
                bool cover = open || Blocking;
                if (cover && !uiOff)
                {
                    uiOff = true;
                    hidden.Clear();
                    foreach (var c in UnityEngine.Object.FindObjectsOfType<Canvas>())
                        if (c.isRootCanvas && c.enabled)
                        {
                            c.enabled = false;
                            hidden.Add(c);
                        }
                }
                else if (!cover && uiOff)
                {
                    uiOff = false;
                    foreach (var c in hidden)
                        if (c) c.enabled = true;
                    hidden.Clear();
                }
                var e = UnityEngine.EventSystems.EventSystem.current;
                if (cover && e)
                {
                    e.enabled = false;
                    events = e;
                }
                else if (!cover && events)
                {
                    events.enabled = true;
                    events = null;
                }
            }
            else uiOff = false;
            if (page == 0 && playTab == 1 && open && Session.InMainMenu) Servers.Tick();
        }

        static UnityEngine.EventSystems.EventSystem events;
        static bool Blocking { get { return Session.Busy || Session.Asking != null || Session.Problem != "" || Session.Status != ""; } }

        internal static void Draw()
        {
            if (Session.InMainMenu && Blocking)
            {
                Fade(.72f);
                Message();
                return;
            }
            if (!open)
            {
                if (Session.InMainMenu && Ui.Button(new Rect(Ui.U, Ui.U, Ui.U * 12, Ui.U * 2.4f), "Back to SantaKit", Ui.Accent, 1.05f))
                    Show("play");
                return;
            }
            float u = Ui.U, w = Screen.width, h = Screen.height;
            bool mirror = page == 2 && Session.InMatch;
            var old = GUI.color;
            GUI.color = new Color(1, 1, 1, slide);
            float W = Mathf.Min(w - u * 4, u * 74), x = (w - W) / 2;
            if (mirror)
            {
                Ui.Fill(new Rect(0, 0, u * 31, h), new Color(.03f, .045f, .09f, .93f));
                Ui.Shade(new Rect(0, 0, w, u * 8), new Color(.02f, .03f, .07f, .9f), true);
            }
            else
            {
                Fade(Session.InMatch ? .82f : .55f);
                Ui.Shade(new Rect(0, 0, w, h * .4f), new Color(.02f, .03f, .08f, .75f), true);
                Ui.Shade(new Rect(0, h * .5f, w, h * .5f), new Color(.02f, .03f, .08f, .8f), false);
                Snow(w, h, u);
            }
            // ---- the top ----
            float ty = u * 1.2f - (1 - slide) * u * 2;
            Ui.Text(new Rect(x, ty, u * 14, u * 1.3f), "LONG LIVE", .95f, Ui.Cream);
            Ui.Big(new Rect(x, ty + u * 1.05f, u * 14, u * 2.6f), "SANTA!", 2.35f, Color.white);
            float nx = x + u * 14;
            for (int i = 0; i < 4; i++)
            {
                string s = i == 0 && Session.InMatch ? "Match" : labels[i];
                float tw = Ui.BigWidth(s, 1.2f) + u * 2.4f;
                var r = new Rect(nx, ty + u * .7f, tw, u * 2.7f);
                bool hot = Ui.Hover(r);
                Ui.Big(r, s, 1.2f, i == page ? Color.white : new Color(1, 1, 1, hot ? .9f : .58f), TextAnchor.MiddleCenter);
                if (i == page) Ui.Stripes(new Rect(r.x + u * .9f, r.yMax, r.width - u * 1.8f, u * .32f));
                if (Ui.Click(r))
                {
                    page = i;
                    Ui.StopListening();
                }
                nx += tw;
            }
            if (!mirror)
            {
                var c = new Rect(x + W - u * 13, ty + u * .55f, u * 13, u * 3);
                Ui.Disc(new Rect(c.xMax - u * 3, c.y, u * 3, u * 3), Ui.Accent);
                Ui.Big(new Rect(c.xMax - u * 3, c.y, u * 3, u * 3), Stats.Level.ToString(), 1.4f, Color.white, TextAnchor.MiddleCenter);
                Ui.Text(new Rect(c.x, c.y + u * .15f, u * 9.4f, u * 1.4f), Stats.Title, .95f, Color.white, TextAnchor.MiddleRight);
                var bar = new Rect(c.xMax - u * 10.2f, c.y + u * 1.9f, u * 6.6f, u * .4f);
                Ui.Fill(bar, new Color(1, 1, 1, .15f), 1);
                Ui.Fill(new Rect(bar.x, bar.y, bar.width * Stats.Progress, bar.height), Ui.Gold, 1);
            }
            // ---- the bottom ----
            float by = h - u * 3.4f;
            if (Session.InMatch)
            {
                if (Side(ref x, by, "Resume", true)) Close();
                if (Side(ref x, by, "Leave match", false))
                {
                    Close();
                    Session.Leave();
                }
            }
            else
            {
                if (Side(ref x, by, "Quit", false)) Application.Quit();
                if (Side(ref x, by, "Original menu", false)) Close();
            }
            x = (w - W) / 2;
            if (!mirror) Ui.Text(new Rect(x, by, W, u * 2.1f), "SantaKit " + Kit.Version, .75f, Ui.Faint, TextAnchor.MiddleRight);
            var a = new Rect(x, u * 7.2f + (1 - slide) * u * 1.5f, W, h - u * 11.8f);
            if (mirror) a = new Rect(u * 2, a.y, u * 27, a.height);
            if (page == 0)
            {
                if (Session.InMatch) Match(a);
                else Play(a);
            }
            else if (page == 1) ModsPage(a);
            else if (page == 2) OutfitPage(a);
            else SettingsPage(a);
            GUI.color = old;
        }

        static void Fade(float a) { Ui.Fill(new Rect(0, 0, Screen.width, Screen.height), new Color(.02f, .03f, .07f, a)); }

        static void Snow(float w, float h, float u)
        {
            if (Event.current.type != EventType.Repaint) return;
            float t = Time.realtimeSinceStartup;
            for (int i = 0; i < 46; i++)
            {
                float k = Mathf.Repeat(i * .618f, 1), s = u * (.14f + .26f * k), v = .03f + .05f * k;
                float y = Mathf.Repeat(i * .377f + t * v, 1.1f) - .05f, x = Mathf.Repeat(i * .7549f + Mathf.Sin(t * .3f + i) * .015f, 1);
                Ui.Disc(new Rect(x * w, y * h, s, s), new Color(1, 1, 1, (.12f + .28f * k) * slide));
            }
        }

        static bool Side(ref float x, float y, string s, bool main)
        {
            float u = Ui.U, w = Ui.TextWidth(s, .95f) + u * 2.6f;
            var r = new Rect(x, y, w, u * 2.1f);
            x += w + u * .7f;
            return Ui.Button(r, s, main ? Ui.Accent : new Color(1, 1, 1, .1f), .95f);
        }

        static void Title(Rect a, string s, string sub)
        {
            float u = Ui.U;
            Ui.Big(new Rect(a.x, a.y, a.width, u * 2.2f), s, 1.7f, Color.white);
            if (sub != null) Ui.Text(new Rect(a.x, a.y + u * 2.2f, a.width, u * 1.3f), sub, .9f, Ui.Dim);
        }

        static void Head(float x, float y, float w, string s) { Ui.Text(new Rect(x, y, w, Ui.U * 1.4f), s, .9f, Ui.Cream); }

        static int Tabs(Rect r, string[] names, int on)
        {
            float u = Ui.U, x = r.x;
            for (int i = 0; i < names.Length; i++)
            {
                float w = Ui.TextWidth(names[i], .95f) + u * 2;
                var b = new Rect(x, r.y, w, r.height);
                Ui.Fill(b, i == on ? new Color(1, 1, 1, .2f) : Ui.Hover(b) ? Ui.CardHot : Ui.Card, 3);
                Ui.Text(b, names[i], .95f, i == on ? Color.white : Ui.Dim, TextAnchor.MiddleCenter);
                if (Ui.Click(b)) on = i;
                x += w + u * .5f;
            }
            return on;
        }

        // ---- questions and progress ----
        static void Message()
        {
            float u = Ui.U;
            var ask = Session.Asking;
            float W = u * 36, H = ask != null ? u * (13 + Mathf.Min(ask.Count, 8) * 2.1f) : u * 12;
            var r = new Rect((Screen.width - W) / 2, (Screen.height - H) / 2, W, H);
            Ui.Fill(r, Ui.Dark, 4);
            Ui.Stripes(new Rect(r.x + u * 1.5f, r.y, W - u * 3, u * .32f));
            var t = new Rect(r.x + u * 2, r.y + u * 1.4f, W - u * 4, u * 2);
            if (ask != null)
            {
                Ui.Big(t, "This server uses mods", 1.6f, Color.white);
                bool code = false;
                float y = t.y + u * 2.8f;
                for (int i = 0; i < ask.Count; i++)
                {
                    var m = ask[i];
                    if (m.code && !m.known) code = true;
                    if (i >= 8) continue;
                    Ui.Fill(new Rect(t.x, y, t.width, u * 1.9f), Ui.Card, 2);
                    Ui.Text(new Rect(t.x + u * .8f, y, t.width * .55f, u * 1.9f),
                        i == 7 && ask.Count > 8 ? "and " + (ask.Count - 7) + " more" : m.name + "  " + m.version, .95f, Color.white);
                    if (i < 7 || ask.Count <= 8)
                        Ui.Text(new Rect(t.x, y, t.width - u * .8f, u * 1.9f),
                            m.known ? "You have it" : (m.size / 1024 + 1) + " KB" + (m.code ? ", program" : ", no program"), .85f,
                            m.known ? Ui.Good : m.code ? Ui.Gold : Ui.Dim, TextAnchor.MiddleRight);
                    y += u * 2.1f;
                }
                Ui.Text(new Rect(t.x, y + u * .5f, t.width, u * 3), code ? "Programs run on your PC with full access. Only continue if you trust "
                    + (Session.HostName ?? "the person who gave you this code") + "." : "These mods only contain models, maps and settings.", .95f,
                    code ? Ui.Gold : Ui.Dim, TextAnchor.UpperLeft, true);
                if (Ui.Button(new Rect(t.x, r.yMax - u * 3.8f, u * 15, u * 2.5f), "Download and join", Ui.Accent, 1.05f))
                    Session.Answer = 1;
                if (Ui.Button(new Rect(r.xMax - u * 11, r.yMax - u * 3.8f, u * 9, u * 2.5f), "Cancel"))
                    Session.Answer = -1;
                return;
            }
            if (Session.Problem != "")
            {
                Ui.Big(t, "That didn't work", 1.6f, Color.white);
                Ui.Text(new Rect(t.x, t.y + u * 2.6f, t.width, u * 5), Session.Problem, 1, new Color(1, 1, 1, .85f), TextAnchor.UpperLeft, true);
                if (Ui.Button(new Rect(r.xMax - u * 11, r.yMax - u * 3.6f, u * 9, u * 2.4f), "OK", Ui.Accent))
                    Session.Problem = "";
                return;
            }
            Ui.Text(new Rect(r.x, r.y + u * 2.5f, r.width, u * 3), Session.Status == "" ? "One moment..." : Session.Status, 1.4f, Color.white,
                TextAnchor.MiddleCenter);
            for (int i = 0; i < 3; i++)
                Ui.Disc(new Rect(r.center.x + (i - 1) * u * 1.6f - u * .35f, r.y + u * 7.5f, u * .7f, u * .7f),
                    Palette.Alpha(Color.white, .25f + .75f * Mathf.Clamp01(Mathf.Sin(Time.realtimeSinceStartup * 5 - i * .9f))));
        }

        // ---- play ----
        static void Play(Rect a)
        {
            float u = Ui.U;
            playTab = Tabs(new Rect(a.x, a.y, a.width, u * 2.1f), new[] { "Quick play", "Find a server", "Host a match" }, playTab);
            var b = new Rect(a.x, a.y + u * 3.4f, a.width, a.height - u * 3.4f);
            if (playTab == 0) Home(b);
            else if (playTab == 1) FindServer(b);
            else HostMatch(b);
        }

        static bool Tile(Rect r, string big, string small, Color c, float size)
        {
            float u = Ui.U;
            bool hot = Ui.Hover(r);
            Ui.Fill(r, hot ? Color.Lerp(c, Color.white, .1f) : c, 4);
            if (hot) Ui.Stripes(new Rect(r.x + u, r.y, r.width - u * 2, u * .32f));
            float hh = Ui.TextHeight(small, 1, r.width - u * 3.2f);
            Ui.Big(new Rect(r.x + u * 1.6f, r.yMax - u * 2.2f - hh - u * size * 1.2f, r.width, u * size * 1.2f), big, size, Color.white);
            Ui.Text(new Rect(r.x + u * 1.6f, r.yMax - u * 1.5f - hh, r.width - u * 3.2f, hh), small, 1, new Color(1, 1, 1, .85f), TextAnchor.UpperLeft, true);
            return Ui.Click(r);
        }

        static void Home(Rect a)
        {
            float u = Ui.U, g = u * 1.1f, lw = a.width * .6f, H = Mathf.Min(a.height, u * 27);
            var bots = Mods.Find("bots");
            if (Tile(new Rect(a.x, a.y, lw, H * .56f), "PLAY NOW", bots == null ? "Straight into a match by yourself, on a random map."
                : "Straight into a match against bots, on a random map with a random mode.", Ui.Accent, 3.2f)) QuickPlay();
            float hw = (lw - g) / 2, y2 = a.y + H * .56f + g, h2 = H - H * .56f - g;
            if (Tile(new Rect(a.x, y2, hw, h2), "Host", "Your map, your mode, your mods. Friends get the mods when they join.", new Color(.1f, .42f, .28f, .95f), 1.9f))
                playTab = 2;
            if (Tile(new Rect(a.x + hw + g, y2, hw, h2), "Join", "Your friends' matches, public ones, or a code.", new Color(.13f, .27f, .52f, .95f), 1.9f))
                playTab = 1;
            float x = a.x + lw + g, w = a.width - lw - g, y = a.y;
            var r = new Rect(x, y, w, u * 10.6f);
            int on = Mods.All.FindAll(m => m.Enabled).Count;
            bool update = Updates.Ready != null;
            string about = update ? "You have " + Kit.Version + ". The game closes, the SantaKit app updates it, and you press Play again. Friends need the same version."
                : "Maps, modes, weapons, rides, bots and outfits. All of them are on until you say otherwise. When you host, you decide what is in the match.";
            Ui.Fill(r, new Color(.05f, .07f, .13f, .88f), 4);
            Ui.Stripes(new Rect(r.x + u * 1.4f, r.y, w - u * 2.8f, u * .3f));
            Ui.Big(new Rect(r.x + u * 1.4f, r.y + u * .9f, w, u * 2), update ? "SantaKit " + Updates.Ready + " is out" : on == Mods.All.Count ? on + " mods" : on + " of " + Mods.All.Count + " mods", 1.5f, Color.white);
            Ui.Text(new Rect(r.x + u * 1.4f, r.y + u * 3, w - u * 2.8f, u * 4), about, .92f, new Color(1, 1, 1, .85f), TextAnchor.UpperLeft, true);
            if (Ui.Button(new Rect(r.x + u * 1.4f, r.yMax - u * 3.2f, u * 11, u * 2.3f), update ? "Update" : "See them all"))
            {
                if (update) Updates.Start(); else page = 1;
            }
            y = r.yMax + g;
            float left = a.y + H - y;
            if (left < u * 6) return;
            var q = new Rect(x, y, w, Mathf.Min(left, u * 9.4f));
            Ui.Fill(q, new Color(.05f, .07f, .13f, .88f), 4);
            string[] n = { "Wins", "Knockouts", "Rounds", "Best streak" };
            int[] v = { Stats.Wins, Stats.Kills, Stats.Rounds, Stats.BestStreak };
            for (int i = 0; i < 4; i++)
            {
                var c = new Rect(q.x + (i % 2) * w / 2, q.y + (i / 2) * q.height / 2, w / 2, q.height / 2);
                Ui.Big(new Rect(c.x + u * 1.4f, c.y, u * 5, c.height), v[i].ToString(), 1.6f, i == 0 ? Ui.Gold : Color.white);
                Ui.Text(new Rect(c.x + u * 5.6f, c.y, c.width - u * 5, c.height), n[i], .95f, Ui.Dim);
            }
        }

        static void QuickPlay()
        {
            var b = Mods.Find("bots");
            if (b != null && b.Problem == null) Mods.SetEnabled(b, true);
            var maps = Maps.All.ConvertAll(m => m.Id);
            maps.Add("");
            var modes = Modes.All.ConvertAll(m => m.Id);
            modes.Add("");
            Session.Host(maps[UnityEngine.Random.Range(0, maps.Count)], modes[UnityEngine.Random.Range(0, modes.Count)], true);
        }

        static void FindServer(Rect a)
        {
            float u = Ui.U;
            var list = Servers.List;
            var v = new Rect(a.x, a.y, a.width, a.height - u * 4);
            if (list.Count == 0)
            {
                Ui.Fill(v, Ui.Card, 3);
                Ui.Text(new Rect(v.x, v.center.y - u * 2.5f, v.width, u * 2), Servers.State != "" ? Servers.State : "No servers right now", 1.15f,
                    Color.white, TextAnchor.MiddleCenter);
                Ui.Text(new Rect(v.x, v.center.y - u * .4f, v.width, u * 1.5f), "Host a match yourself, or join a friend with a code.", .9f, Ui.Dim,
                    TextAnchor.MiddleCenter);
                if (Ui.Button(new Rect(v.center.x - u * 6, v.center.y + u * 2, u * 12, u * 2.3f), "Host a match"))
                    playTab = 2;
            }
            else
            {
                float iw = Ui.BeginScroll(v, list.Count * u * 3.6f, ref listScroll);
                for (int i = 0; i < list.Count; i++)
                {
                    var s = list[i];
                    var r = new Rect(0, i * u * 3.6f, iw, u * 3.3f);
                    Ui.Fill(r, Ui.Hover(r) ? Ui.CardHot : Ui.Card, 2);
                    Ui.Text(new Rect(r.x + u, r.y + u * .3f, r.width * .6f, u * 1.6f), s.name + (s.friend ? "   ★ friend" : ""), 1.05f, Color.white);
                    Ui.Text(new Rect(r.x + u, r.y + u * 1.75f, r.width - u * 16, u * 1.2f), s.map + (s.mode == "" ? "" : "   ·   " + s.mode) + (s.mods == "" ? "" : "   ·   " + s.mods), .8f,
                        Ui.Dim);
                    Ui.Text(new Rect(r.xMax - u * 14, r.y, u * 6.5f, r.height), s.players + (s.players == "1" ? " player" : " players") + (s.ping > 0 ? "   ~" + s.ping + " ms" : ""), .9f,
                        Color.white, TextAnchor.MiddleRight);
                    if (Ui.Button(new Rect(r.xMax - u * 6.4f, r.y + u * .55f, u * 5.6f, u * 2.2f), "Join", Ui.Accent))
                        Session.JoinLobby(s.id, s.name);
                }
                Ui.EndScroll();
            }
            var q = new Rect(a.x, a.yMax - u * 2.8f, a.width, u * 2.5f);
            Ui.Text(new Rect(q.x, q.y, u * 8, q.height), "Have a code?", 1, Color.white);
            code = Ui.Field(new Rect(q.x + u * 8, q.y, q.width - u * 21, q.height), code, 40, "SANTA-XXXX-XXXX-XXXX");
            if (Ui.Button(new Rect(q.xMax - u * 12.4f, q.y, u * 6, q.height), "Join", Ui.Accent))
                Session.Join(code, null);
            if (Ui.Button(new Rect(q.xMax - u * 6, q.y, u * 6, q.height), "Refresh")) Servers.Refresh();
        }

        static void HostMatch(Rect a)
        {
            float u = Ui.U, g = u * 1.2f, cw = (a.width - g * 2) / 3, y = a.y, x = a.x + (cw + g) * 2;
            var shared = Mods.All.FindAll(m => !m.ClientOnly);
            int on = shared.FindAll(m => m.Enabled).Count;
            hostTab = Tabs(new Rect(a.x, y - u * .2f, cw * 2, u * 2), new[] { "Map and mode", "Mods in this match   " + on + " / " + shared.Count }, hostTab);
            var left = new Rect(a.x, y + u * 2.6f, cw * 2 + g, a.height - u * 2.6f);
            if (Maps.Find(Session.LastMap) == null) Session.LastMap = "";
            if (hostTab == 0)
            {
                MapList(new Rect(left.x, left.y, cw, left.height), Session.LastMap, id => Session.LastMap = id);
                ModeList(new Rect(left.x + cw + g, left.y, cw, left.height), Modes.Find(Session.LastMode) == null ? "" : Session.LastMode, id => Session.LastMode = id);
            }
            else ModPicker(left, shared);
            Head(x, y, cw, "Server name");
            string n = Session.ServerName, n2 = Ui.Field(new Rect(x, y + u * 1.8f, cw, u * 2.2f), n, 32, "Santa's Workshop");
            if (n2 != n) Session.ServerName = n2;
            y += u * 4.6f;
            Head(x, y, cw, "Who can join");
            int d = Ui.Stepper(new Rect(x, y + u * 1.8f, cw, u * 2.2f), Session.WhoNames[Session.WhoCanJoin]);
            if (d != 0) Session.WhoCanJoin = (Session.WhoCanJoin + d + 4) % 4;
            y += u * 4.6f;
            Head(x, y, cw, "Server region");
            int k = Ui.Stepper(new Rect(x, y + u * 1.8f, cw, u * 2.2f), Link.Region.Index == 0 && Link.PingTo(Link.Mine) >= 0 ? "Nearest: " + Link.NameOf(Link.Mine) : Link.Region.Shown);
            if (k != 0) Link.Region.Index = (Link.Region.Index + k + Link.Region.Choices.Length) % Link.Region.Choices.Length;
            y += u * 4.6f;
            Head(x, y, cw, "After " + Vote.Rounds.Index + (Vote.Rounds.Index == 1 ? " round" : " rounds"));
            Vote.Rounds.Value = Ui.Slider(new Rect(x + u * 9.5f, y, cw - u * 10, u * 1.5f), Vote.Rounds.Value, Vote.Rounds.Min, Vote.Rounds.Max);
            Ui.Control(new Rect(x, y + u * 1.8f, cw, u * 2.2f), Vote.After);
            if (Ui.Button(new Rect(x, a.yMax - u * 3.8f, cw, u * 3.8f), "START", Ui.Accent, 1.7f)) Session.Host(Session.LastMap);
        }

        // What is in the next match. The host's choice counts for everybody.
        static void ModPicker(Rect a, List<ModInfo> list)
        {
            float u = Ui.U, g = u * .5f, h = u * 2.5f;
            if (Ui.Button(new Rect(a.xMax - u * 15.4f, a.y - u * 2.8f, u * 7.4f, u * 2), "All on", .9f)) Mods.SetShared(true);
            if (Ui.Button(new Rect(a.xMax - u * 7.4f, a.y - u * 2.8f, u * 7.4f, u * 2), "All off", .9f)) Mods.SetShared(false);
            const int Columns = 3;
            float H = 0;
            foreach (var c in ModInfo.Categories)
            {
                int n = list.FindAll(m => m.Category == c).Count;
                if (n > 0) H += u * 2.1f + (n + Columns - 1) / Columns * (h + g);
            }
            float w = Ui.BeginScroll(a, H, ref pickScroll), cw = (w - g * (Columns - 1)) / Columns, y = 0;
            foreach (var c in ModInfo.Categories)
            {
                var of = list.FindAll(m => m.Category == c);
                if (of.Count == 0) continue;
                Ui.Text(new Rect(u * .2f, y, w, u * 1.8f), c, .95f, Ui.Cream, TextAnchor.LowerLeft);
                y += u * 2.1f;
                for (int i = 0; i < of.Count; i++)
                {
                    var m = of[i];
                    var r = new Rect(i % Columns * (cw + g), y + i / Columns * (h + g), cw, h);
                    Ui.Fill(r, m.Enabled ? Ui.Hover(r) ? new Color(.2f, .55f, .36f, .95f) : new Color(.13f, .42f, .28f, .95f) : Ui.Hover(r) ? new Color(.16f, .19f, .27f, .9f)
                        : new Color(.07f, .09f, .15f, .85f), 3);
                    Ui.Text(new Rect(r.x + u * .9f, r.y, r.width - u * 4, h), m.Name, .95f, m.Enabled ? Color.white : Ui.Dim);
                    Ui.Text(new Rect(r.x, r.y, r.width - u * .9f, h), m.Problem != null && m.Enabled ? "!" : m.Enabled ? "on" : "off", .8f,
                        m.Problem != null && m.Enabled ? Ui.Gold : m.Enabled ? new Color(1, 1, 1, .8f) : Ui.Dim, TextAnchor.MiddleRight);
                    if (Ui.Click(r)) Mods.SetEnabled(m, !m.Enabled);
                }
                y += (of.Count + Columns - 1) / Columns * (h + g);
            }
            Ui.EndScroll();
        }

        static void ModeList(Rect a, string chosen, Action<string> pick)
        {
            float u = Ui.U, y = 0;
            int n = Modes.All.Count + 1;
            float iw = a.width - u * 2.4f, H = 0;
            Func<GameMode, string> about = m => m == null ? "One life each. The last one standing wins." : m.Description == "" ? m.Goal : m.Description;
            for (int i = 0; i < n; i++) H += u * 3.3f + Ui.TextHeight(about(i == 0 ? null : Modes.All[i - 1]), .84f, iw);
            float w = Ui.BeginScroll(a, H, ref modeScroll);
            for (int i = 0; i < n; i++)
            {
                var m = i == 0 ? null : Modes.All[i - 1];
                string id = m == null ? "" : m.Id, s = about(m);
                float h = Ui.TextHeight(s, .84f, iw);
                Pick(new Rect(0, y, w, h + u * 3), m == null ? "Last Santa Standing" : m.Name, s, id == chosen);
                if (Ui.Click(new Rect(0, y, w, h + u * 3))) pick(id);
                y += h + u * 3.3f;
            }
            Ui.EndScroll();
            if (n == 1) Ui.Text(new Rect(a.x, a.y + u * 5.4f, a.width, u * 3), "Mods can add more ways to play.", .85f, Ui.Dim, TextAnchor.UpperCenter);
        }

        static void Pick(Rect r, string name, string about, bool on)
        {
            float u = Ui.U;
            Ui.Fill(r, on ? Palette.Alpha(Ui.Accent, .85f) : Ui.Hover(r) ? new Color(.16f, .19f, .27f, .9f) : new Color(.07f, .09f, .15f, .85f), 3);
            Ui.Text(new Rect(r.x + u, r.y + u * .4f, r.width - u * 2, u * 1.6f), name, 1.08f, Color.white);
            Ui.Text(new Rect(r.x + u, r.y + u * 2, r.width - u * 2, r.height - u * 2.4f), about, .84f, on ? new Color(1, 1, 1, .9f) : Ui.Dim, TextAnchor.UpperLeft, true);
        }

        static void MapList(Rect a, string chosen, Action<string> pick)
        {
            float u = Ui.U, y = 0;
            int n = Maps.All.Count + 1;
            float iw = a.width - u * 2.4f, H = 0;
            Func<Map, string> about = m => m == null ? "The mountain top the game came with." : m.Description == "" ? "From " + m.Mod.Info.Name : m.Description;
            for (int i = 0; i < n; i++) H += u * 3.3f + Ui.TextHeight(about(i == 0 ? null : Maps.All[i - 1]), .84f, iw);
            float w = Ui.BeginScroll(a, H, ref mapScroll);
            for (int i = 0; i < n; i++)
            {
                var m = i == 0 ? null : Maps.All[i - 1];
                string id = m == null ? "" : m.Id, s = about(m);
                float h = Ui.TextHeight(s, .84f, iw);
                Pick(new Rect(0, y, w, h + u * 3), m == null ? "Original map" : m.Name, s, id == chosen);
                if (Ui.Click(new Rect(0, y, w, h + u * 3))) pick(id);
                y += h + u * 3.3f;
            }
            Ui.EndScroll();
            if (n == 1) Ui.Text(new Rect(a.x, a.y + u * 5.4f, a.width, u * 3), "Switch on a map mod to see more here.", .85f, Ui.Dim, TextAnchor.UpperCenter);
        }

        static void Match(Rect a)
        {
            float u = Ui.U;
            Title(a, (Maps.Current != null ? Maps.Current.Name : "Original map") + "  ·  " + (Session.Modded ? Modes.CurrentName : "Last Santa Standing"),
                !Session.Modded ? "A normal match. Only mods that change nothing for others are running." : Session.Hosting ? "You are the host. "
                + (Session.Offline ? "" : "Servers in " + Link.NameOf(Link.Want) + ".") : "You are a guest. Ping " + Link.Ping + " ms, through " + Link.NameOf(Link.Want) + ".");
            float y = a.y + u * 4.4f;
            if (!Session.Modded) return;
            if (!Session.Hosting)
            {
                Players(new Rect(a.x, y, Mathf.Min(a.width, u * 40), a.yMax - y));
                return;
            }
            if (!Session.Offline)
            {
                var c = new Rect(a.x, y, a.width, u * 3.4f);
                Ui.Fill(c, new Color(.07f, .09f, .15f, .85f), 3);
                Ui.Big(new Rect(a.x + u * 1.2f, y, a.width, u * 3.4f), Session.Code, 1.35f, Ui.Gold);
                if (Ui.Button(new Rect(a.xMax - u * 20.4f, y + u * .6f, u * 9, u * 2.2f), "Copy code")) GUIUtility.systemCopyBuffer = Session.Code;
                if (Ui.Button(new Rect(a.xMax - u * 10.8f, y + u * .6f, u * 9.8f, u * 2.2f), "Invite friends", Ui.Accent)) Session.Invite();
                y += u * 4.4f;
            }
            matchTab = Tabs(new Rect(a.x, y, a.width, u * 2), new[] { "Map", "Mode", "Players" }, matchTab);
            if (Ui.Button(new Rect(a.xMax - u * 24.4f, y, u * 11.8f, u * 2), "End this round", .9f))
            {
                Modes.Finish("Nobody");
                Close();
            }
            if (Ui.Button(new Rect(a.xMax - u * 12, y, u * 12, u * 2), "Add a practice Santa", .9f))
            {
                var me = Santa.Mine;
                if (me)
                {
                    Santa.SpawnPractice(me.transform.position + me.transform.forward * 9 + Vector3.up * 2,
                        Quaternion.LookRotation(-me.transform.forward));
                    Close();
                }
            }
            y += u * 3;
            var v = new Rect(a.x, y, Mathf.Min(a.width, u * 44), a.yMax - y);
            if (matchTab == 0)
                MapList(v, Maps.Wanted, id =>
                {
                    Maps.Change(id);
                    Close();
                });
            else if (matchTab == 1) ModeList(v, Modes.Wanted, Modes.Change);
            else Players(v);
        }

        static void Players(Rect a)
        {
            float u = Ui.U;
            var l = Score.All;
            float w = Ui.BeginScroll(a, l.Count * u * 2.7f, ref playerScroll), y = 0;
            foreach (var p in l)
            {
                var r = new Rect(0, y, w, u * 2.4f);
                Ui.Fill(r, new Color(.07f, .09f, .15f, .85f), 2);
                Ui.Text(new Rect(u, y, u * 3, r.height), p.IsBot ? "bot" : Mathf.Max(1, p.Level).ToString(), .85f, Ui.Gold);
                Ui.Text(new Rect(u * 4, y, w * .5f, r.height), p.Name, 1.05f, Color.white);
                bool kick = Session.Hosting && !p.IsBot && !p.IsHost;
                Ui.Text(new Rect(0, y, w - (kick ? u * 8 : u), r.height), p.Wins + " wins   " + p.Kills + " knockouts" + (p.IsBot || p.IsHost ? "" : "   " + p.Ping + " ms"),
                    .85f, Ui.Dim, TextAnchor.MiddleRight);
                if (kick && Ui.Button(new Rect(w - u * 6.8f, y + u * .25f, u * 6.4f, u * 1.9f), "Remove", .9f)) Score.Remove(p);
                y += u * 2.7f;
            }
            Ui.EndScroll();
        }

        // ---- mods ----
        static void ModsPage(Rect a)
        {
            float u = Ui.U;
            int on = 0;
            foreach (var m in Mods.All)
                if (m.Enabled) on++;
            Title(a, "Mods", on + " of " + Mods.All.Count + " switched on");
            if (Ui.Button(new Rect(a.xMax - u * 17.4f, a.y + u * .2f, u * 8.2f, u * 2.1f), "Open folder", .9f))
                System.Diagnostics.Process.Start("explorer.exe", "\"" + Mods.Dir + "\"");
            if (Ui.Button(new Rect(a.xMax - u * 8.6f, a.y + u * .2f, u * 8.6f, u * 2.1f), "Reload", .9f))
            {
                Mods.Reload();
                picked = null;
            }
            var cats = new List<string> { "All" };
            foreach (var c in ModInfo.Categories)
                if (Mods.All.Exists(m => m.Category == c)) cats.Add(c);
            int ci = Mathf.Max(0, cats.IndexOf(category));
            float chip = u * 1.8f;
            category = cats[Tabs(new Rect(a.x, a.y + u * 4.1f, a.width, chip), cats.ToArray(), ci)];
            float top = a.y + u * 6.9f;
            bool locked = Session.InMatch;
            if (locked)
            {
                Ui.Text(new Rect(a.x, top, a.width, u * 1.4f), "Mods that change the match can be switched after you leave it.", .82f, Ui.Gold);
                top += u * 1.8f;
            }
            if (Mods.All.Count == 0)
            {
                Ui.Text(new Rect(a.x, top, a.width, u * 6), "No mods yet. Put mod folders in the Mods folder and press Reload.", 1.1f, Ui.Dim,
                    TextAnchor.MiddleCenter);
                return;
            }
            var list = Mods.All.FindAll(m => category == "All" || m.Category == category);
            float lw = a.width * .56f;
            var v = new Rect(a.x, top, lw - u * .8f, a.yMax - top);
            float H = 0;
            string last = null;
            foreach (var m in list)
            {
                if (category == "All" && m.Category != last)
                {
                    H += u * 2;
                    last = m.Category;
                }
                H += u * 3.5f;
            }
            float w = Ui.BeginScroll(v, H, ref modScroll), y = 0;
            last = null;
            if (picked == null || !Mods.All.Contains(picked)) picked = list.Count > 0 ? list[0] : null;
            foreach (var m in list)
            {
                if (category == "All" && m.Category != last)
                {
                    last = m.Category;
                    Ui.Text(new Rect(u * .2f, y, w, u * 1.8f), last, .95f, Ui.Cream, TextAnchor.LowerLeft);
                    y += u * 2;
                }
                var r = new Rect(0, y, w, u * 3.2f);
                Ui.Fill(r, m == picked ? new Color(.22f, .26f, .36f, .95f) : Ui.Hover(r) ? new Color(.16f, .19f, .27f, .9f) : new Color(.07f, .09f, .15f, .85f), 3);
                Ui.Fill(new Rect(r.x + u * .35f, r.y + u * .8f, u * .22f, r.height - u * 1.6f),
                    m.Problem != null && m.Enabled ? Ui.Gold : m.Enabled ? Ui.Good : new Color(1, 1, 1, .18f));
                Ui.Text(new Rect(u, y + u * .3f, w - u * 5, u * 1.5f), m.Name, 1.02f, Color.white);
                Ui.Text(new Rect(u, y + u * 1.7f, w - u * 5.5f, u * 1.1f),
                    m.Problem != null && m.Enabled ? "Has a problem" : m.Author + "   " + m.Version + (m.ClientOnly ? "   only for you" : ""), .74f,
                    Ui.Dim);
                GUI.enabled = !locked || m.ClientOnly;
                bool n = Ui.Switch(new Rect(0, y, w - u, u * 3.2f), m.Enabled);
                GUI.enabled = true;
                if (n != m.Enabled)
                {
                    picked = m;
                    Mods.SetEnabled(m, n);
                }
                if (Ui.Click(r))
                {
                    picked = m;
                    infoScroll = 0;
                }
                y += u * 3.5f;
            }
            Ui.EndScroll();
            if (picked != null) Info(new Rect(a.x + lw, top, a.width - lw, a.yMax - top), picked);
        }

        static void Info(Rect a, ModInfo m)
        {
            float u = Ui.U, p = u * 1.3f;
            Ui.Fill(a, new Color(.07f, .09f, .15f, .88f), 4);
            var set = m.Instance != null ? m.Instance.Settings.All : null;
            float W = a.width - 2 * p, dh = Ui.TextHeight(m.Description, .95f, W - u);
            float H = u * 5 + dh + (m.Problem != null ? u * 6 : 0) + (set != null && set.Count > 0 ? u * 2.2f : 0);
            if (set != null)
                foreach (var s in set) H += u * (s.Type == Setting.Kind.Toggle ? 3.7f : 5.4f);
            float w = Ui.BeginScroll(new Rect(a.x + p, a.y + p, W, a.height - 2 * p), H, ref infoScroll), y = 0;
            Ui.Big(new Rect(0, 0, w, u * 2), m.Name, 1.4f, Color.white);
            Ui.Text(new Rect(0, u * 2, w, u * 1.3f), m.Category + "   " + m.Version + (m.Author == "" ? "" : "   by " + m.Author), .8f, Ui.Dim);
            y = u * 3.9f;
            Ui.Text(new Rect(0, y, w, dh), m.Description, .95f, new Color(1, 1, 1, .88f), TextAnchor.UpperLeft, true);
            y += dh + u;
            if (m.Problem != null)
            {
                Ui.Text(new Rect(0, y, w, u * 5), m.Problem, .85f, Ui.Gold, TextAnchor.UpperLeft, true);
                y += u * 5.6f;
            }
            if (set != null && set.Count > 0)
            {
                Ui.Text(new Rect(0, y, w, u * 1.6f), "Settings", .95f, Ui.Cream);
                y += u * 2;
                foreach (var s in set) y += Narrow(new Rect(0, y, w, 0), s);
            }
            Ui.EndScroll();
        }

        // The same as Ui.Row, but with the control under the words.
        static float Narrow(Rect r, Setting s)
        {
            float u = Ui.U;
            if (s.Type == Setting.Kind.Toggle)
            {
                r.height = u * 3.3f;
                Ui.Fill(r, Ui.Card, 2);
                Ui.Text(new Rect(r.x + u * .8f, r.y, r.width - u * 4.5f, r.height), s.Label, .92f, Color.white, TextAnchor.MiddleLeft, true);
                Ui.Control(new Rect(r.x, r.y, r.width - u * .8f, r.height), s);
                return u * 3.6f;
            }
            r.height = u * 5;
            Ui.Fill(r, Ui.Card, 2);
            Ui.Text(new Rect(r.x + u * .8f, r.y + u * .25f, r.width, u * 1.5f), s.Label, .92f, Color.white);
            var c = new Rect(r.x + u * .8f, r.y + u * 2.4f, r.width - u * 1.6f, u * 1.9f);
            Ui.Control(c, s);
            return u * 5.3f;
        }

        // ---- outfit ----
        static void OutfitPage(Rect a)
        {
            float u = Ui.U;
            Title(a, "My Santa", "Drag your Santa to turn around");
            if (Cosmetics.All.Count == 0)
            {
                Ui.Text(new Rect(a.x, a.y + u * 6, a.width, u * 4), "Switch on a cosmetics mod to dress your Santa.", 1.05f, Ui.Dim,
                    TextAnchor.UpperLeft, true);
                if (Ui.Button(new Rect(a.x, a.y + u * 10.5f, u * 10, u * 2.4f), "Choose mods", Ui.Accent))
                {
                    page = 1;
                    category = "Cosmetics";
                }
                return;
            }
            float y = a.y + u * 4.6f, w = Mathf.Min(a.width, u * 24);
            if (!Session.InMatch)
            {
                float left = a.x + w + u * 2, top = u * 6;
                Preview.Draw(new Rect(left, top, Mathf.Min(a.xMax, Screen.width) - left, Screen.height - top - u * 4));
            }
            foreach (Slot s in Enum.GetValues(typeof(Slot)))
            {
                Ui.Text(new Rect(a.x, y, w, u * 1.3f), Cosmetics.SlotNames[(int)s], .9f, Ui.Cream);
                var c = Cosmetics.Mine[s];
                int d = Ui.Stepper(new Rect(a.x, y + u * 1.4f, w, u * 2.2f), c == null ? "Nothing special" : c.Name);
                if (d != 0) Cosmetics.Step(s, d);
                y += u * 4.1f;
            }
            if (Ui.Button(new Rect(a.x, y + u * .6f, w, u * 2.4f), "Surprise me", Ui.Accent)) Cosmetics.Shuffle();
        }

        // ---- settings ----
        static void SettingsPage(Rect a)
        {
            float u = Ui.U;
            Title(a, "Settings", null);
            settingsTab = Tabs(new Rect(a.x + u * 9, a.y + u * .1f, u * 30, u * 2), new[] { "Graphics", "Controls", "Sound", "On screen", "SantaKit" },
                settingsTab);
            var v = new Rect(a.x, a.y + u * 3.6f, a.width, a.height - u * 3.6f);
            var l = new List<Setting>();
            if (settingsTab == 0) l = Display.Page;
            else if (settingsTab == 1)
            {
                l.Add(Controls.Sensitivity);
                l.Add(Controls.Invert);
                l.AddRange(Controls.Keys);
                foreach (var s in Kit.Settings.All)
                    if (s.Type == Setting.Kind.Key && !l.Contains(s)) l.Add(s);
                foreach (var m in Mods.Active)
                    foreach (var s in m.Instance.Settings.All)
                        if (s.Type == Setting.Kind.Key) l.Add(s);
            }
            else if (settingsTab == 3) l.AddRange(new[] { Hud.On, Hud.Markers, Hud.Edges, Hud.ShowFeed, Hud.ShowPing });
            else if (settingsTab == 4)
            {
                l.Add(Link.Region);
                l.Add(Kit.OpenAtStart);
                l.Add(Kit.HotReload);
            }
            if (settingsTab == 2)
            {
                var g = GameSettingsManger.Instance;
                if (!g) return;
                float s = g.GetSoundVolume(), m = g.GetMusicVolume();
                float s2 = Volume(new Rect(v.x, v.y, v.width, u * 2.6f), "Sound", s),
                    m2 = Volume(new Rect(v.x, v.y + u * 3, v.width, u * 2.6f), "Music", m);
                if (s2 != s) g.SetSoundVolume(s2);
                if (m2 != m) g.SetMusicVolume(m2);
                return;
            }
            float H = 0;
            foreach (var s in l) H += u * (string.IsNullOrEmpty(s.Help) ? 2.85f : 3.65f);
            if (settingsTab == 1) H += u * 8;
            float w = Ui.BeginScroll(v, H, ref setScroll), y = 0;
            foreach (var s in l) y += Ui.Row(new Rect(0, y, w, 0), s);
            if (settingsTab == 1)
            {
                Ui.Text(new Rect(0, y + u * .6f, w, u * 1.5f), "Mouse buttons", .95f, Ui.Cream);
                string[] k = { "Attack", "Left", "Aim, do a trick on a ride, or whatever a mod uses it for", "Right" };
                y += u * 2.4f;
                for (int i = 0; i < k.Length; i += 2)
                {
                    Ui.Text(new Rect(u * .9f, y, w, u * 1.6f), k[i], .92f, Color.white);
                    Ui.Text(new Rect(0, y, w - u * .9f, u * 1.6f), k[i + 1], .92f, Ui.Dim, TextAnchor.MiddleRight);
                    y += u * 1.7f;
                }
            }
            Ui.EndScroll();
        }

        static float Volume(Rect r, string s, float v)
        {
            float u = Ui.U;
            Ui.Fill(r, Ui.Card, 2);
            Ui.Text(new Rect(r.x + u * .9f, r.y, r.width, r.height), s, 1, Color.white);
            Ui.Text(new Rect(r.x, r.y, r.width - u * .9f, r.height), Mathf.RoundToInt(v * 100) + "%", .95f, Color.white, TextAnchor.MiddleRight);
            return Mathf.Clamp01(Ui.Slider(new Rect(r.xMax - u * 18, r.y, u * 13.5f, r.height), v, 0, 1));
        }
    }
}
