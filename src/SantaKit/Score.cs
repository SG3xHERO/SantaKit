using System;
using System.Collections.Generic;
using UnityEngine;

namespace SantaKit
{
    /// <summary>One line of the scoreboard. Stays the same person when their Santa dies and comes back.</summary>
    public class Player
    {
        /// <summary>"host", "c" and a number for everybody else, or a bot's name.</summary>
        public string Key;

        public string Name = "Santa";
        public int Kills, Deaths, Wins, Points, Streak, Team, Ping, Level;

        /// <summary>Key of the Santa they have now. Empty while they are out.</summary>
        internal string SantaKey = "";

        internal float Seen, Sent;
        internal string Last;
        public bool IsBot { get { return Key.StartsWith("BOT "); } }
        public bool IsHost { get { return Key == "host"; } }
        public bool Alive { get { return SantaKey != ""; } }
        public Santa Santa { get { return SantaKey == "" ? null : Santa.FromKey(SantaKey); } }
    }

    /// <summary>Points, kills, wins and teams. The host counts, everyone sees the same.</summary>
    public static class Score
    {
        static readonly Dictionary<string, Player> players = new Dictionary<string, Player>();

        /// <summary>Team 0 is nobody's. Modes with teams use 1 and 2.</summary>
        public static readonly string[] TeamNames = { "", "Naughty", "Nice" };

        public static readonly Color[] TeamColors = { Color.white, new Color(1f, .3f, .3f), new Color(.35f, .85f, .45f) };

        /// <summary>Everyone in the match, best first.</summary>
        public static List<Player> All
        {
            get
            {
                var l = new List<Player>();
                foreach (var p in players.Values)
                    if (Time.time - p.Seen < 7) l.Add(p);
                l.Sort((x, y) =>
                {
                    int c = y.Points.CompareTo(x.Points);
                    if (c == 0) c = y.Wins.CompareTo(x.Wins);
                    if (c == 0) c = y.Kills.CompareTo(x.Kills);
                    if (c == 0) c = x.Deaths.CompareTo(y.Deaths);
                    return c != 0 ? c : string.CompareOrdinal(x.Key, y.Key);
                });
                return l;
            }
        }

        public static Player Find(string key)
        {
            Player p;
            return players.TryGetValue(key, out p) ? p : null;
        }

        static string mine;

        /// <summary>The person at this PC. Null for a moment after joining.</summary>
        public static Player Mine { get { return BoltNetwork.isServer ? Find("host") : mine == null ? null : Find(mine); } }

        static string KeyOf(Santa s)
        {
            if (s.IsPractice) return null;
            if (s.IsBot) return s.BotName;
            var c = s.Body.entity.controller;
            return c != null ? KeyOf(c) : "host";
        }

        internal static string KeyOf(BoltConnection c) { return c == null ? "host" : "c" + c.ConnectionId; }

        /// <summary>The player a Santa belongs to. Null for practice Santas.</summary>
        public static Player Of(Santa s)
        {
            if (!s || !s.Valid) return null;
            if (!BoltNetwork.isServer)
            {
                string id = s.Key;
                foreach (var p in players.Values)
                    if (p.SantaKey == id) return p;
                return null;
            }
            string k = KeyOf(s);
            return k == null ? null : Get(k);
        }

        static Player Get(string key)
        {
            Player p;
            if (!players.TryGetValue(key, out p)) players[key] = p = new Player { Key = key };
            return p;
        }

        public static int TeamOf(Santa s)
        {
            var p = Of(s);
            return p == null ? 0 : p.Team;
        }

        /// <summary>True when both are on the same team. False when there are no teams.</summary>
        public static bool Friends(Santa a, Santa b)
        {
            if (!a || !b || a == b) return false;
            int t = TeamOf(a);
            return t != 0 && t == TeamOf(b);
        }

        /// <summary>Points of a whole team this round.</summary>
        public static int TeamPoints(int team)
        {
            int n = 0;
            foreach (var p in players.Values)
                if (p.Team == team && Time.time - p.Seen < 7) n += p.Points;
            return n;
        }

        /// <summary>Give points for this round. Host only.</summary>
        public static void Add(Santa s, int points)
        {
            var p = BoltNetwork.isServer ? Of(s) : null;
            if (p != null) p.Points += points;
        }

        // ---- host ----
        internal static void Reset()
        {
            players.Clear();
            mine = null;
        }

        internal static void NewRound()
        {
            foreach (var p in players.Values)
            {
                p.Points = 0;
                p.Streak = 0;
            }
        }

        internal static void Died(Santa victim, Santa killer, string how)
        {
            var v = Of(victim);
            var k = killer && killer != victim && killer.Valid ? Of(killer) : null;
            if (GameModeManager.Instance.IsRoundActive())
            {
                if (v != null)
                {
                    v.Deaths++;
                    v.Streak = 0;
                }
                if (k != null)
                {
                    k.Kills++;
                    k.Streak++;
                }
            }
            if (v != null) v.SantaKey = "";
            Net.Send("death", k != null ? k.Name : "", victim.IsPractice ? "Practice Santa" : v != null ? v.Name : victim.DisplayName, how,
                k != null ? k.Team : 0, v != null ? v.Team : 0, k != null ? k.Streak : 0, k != null ? k.Key : "", v != null ? v.Key : "");
        }

        internal static void HostTick()
        {
            var here = new Dictionary<string, int>();
            here["host"] = 0;
            foreach (var c in BoltNetwork.clients) here[KeyOf(c)] = Mathf.RoundToInt(c.PingNetwork * 1000);
            foreach (var p in players.Values) p.SantaKey = "";
            foreach (var s in Santa.Living())
            {
                var p = Of(s);
                if (p == null) continue;
                p.SantaKey = s.Key;
                if (s.DisplayName != "Santa") p.Name = s.DisplayName;
                if (p.IsBot) p.Seen = Time.time;
            }
            foreach (var h in here)
            {
                var p = Get(h.Key);
                if (p.Seen == 0 && !p.IsHost) greet.Add(p);
                p.Seen = Time.time;
                p.Ping = h.Value;
            }
            greet.RemoveAll(p =>
            {
                if (p.Name == "Santa") return Time.time - p.Seen > 7;
                Chat.Say(p.Name + " joined");
                return true;
            });
            var m = Modes.Current;
            foreach (var p in players.Values)
            {
                if (Time.time - p.Seen > 7)
                {
                    if (!p.IsBot && p.Last != "left")
                    {
                        p.Last = "left";
                        Chat.Say(p.Name + " left");
                    }
                    continue;
                }
                if (m == null || m.Teams == 0) p.Team = 0;
                else if (p.Team == 0) p.Team = Smallest(m.Teams);
                string row = p.Kills + "|" + p.Deaths + "|" + p.Wins + "|" + p.Points + "|" + p.Team + "|" + p.Level + "|" + p.SantaKey;
                if (row == p.Last && Time.time - p.Sent < 2.5f) continue;
                p.Last = row;
                p.Sent = Time.time;
                Net.Send("row", p.Key, p.Name, p.Kills, p.Deaths, p.Wins, p.Points, p.Team, p.Level, p.SantaKey, p.Ping, p.Streak);
            }
        }

        static readonly List<Player> greet = new List<Player>();

        static int Smallest(int teams)
        {
            var n = new int[teams + 1];
            foreach (var p in players.Values)
                if (p.Team > 0 && p.Team <= teams && Time.time - p.Seen < 7) n[p.Team]++;
            int best = 1;
            for (int i = 2; i <= teams; i++)
                if (n[i] < n[best]) best = i;
            return best;
        }

        /// <summary>Make new teams. Host only.</summary>
        internal static void Shuffle()
        {
            var l = All;
            foreach (var p in l) p.Team = 0;
            var m = Modes.Current;
            if (m == null || m.Teams == 0) return;
            while (l.Count > 0)
            {
                // People first, so bots even things out.
                var people = l.FindAll(p => !p.IsBot);
                var from = people.Count > 0 ? people : l;
                var one = from[UnityEngine.Random.Range(0, from.Count)];
                one.Team = Smallest(m.Teams);
                l.Remove(one);
            }
        }

        // ---- everyone ----
        internal static void ReadRow(string[] v)
        {
            if (BoltNetwork.isServer) return;
            var p = Get(v[0]);
            p.Name = v[1];
            p.Kills = Net.ToWhole(v[2]);
            p.Deaths = Net.ToWhole(v[3]);
            p.Wins = Net.ToWhole(v[4]);
            p.Points = Net.ToWhole(v[5]);
            p.Team = Net.ToWhole(v[6]);
            p.Level = Net.ToWhole(v[7]);
            p.SantaKey = v[8];
            p.Ping = Net.ToWhole(v[9]);
            p.Streak = Net.ToWhole(v[10]);
            p.Seen = Time.time;
            var me = Santa.Mine;
            if (me && me.Key == p.SantaKey) mine = p.Key;
        }

        /// <summary>Send a player home. Host only.</summary>
        internal static void Remove(Player p)
        {
            foreach (var c in BoltNetwork.clients)
                if (KeyOf(c) == p.Key)
                {
                    c.Disconnect();
                    Chat.Say(p.Name + " was removed by the host");
                    return;
                }
        }
    }

    /// <summary>What people write to each other.</summary>
    public static class Chat
    {
        internal class Line
        {
            public string name, text;
            public int team;
            public float at;
        }

        internal static readonly List<Line> Lines = new List<Line>();
        static Setting key;
        internal static string Typing;

        /// <summary>True while the player is writing.</summary>
        public static bool Open { get { return Typing != null; } }

        internal static void Init()
        {
            key = Kit.Settings.Hotkey("chatkey", "Chat", KeyCode.T);
            Net.ListenHost("say", (from, v) =>
            {
                var p = Score.Find(from);
                string t = Kit.Plain(v[0], 90);
                if (p != null && t != "") Net.Send("chat", p.Name, p.Team, t);
            });
            Net.Listen("chat", v => Add(v[0], Net.ToWhole(v[1]), v[2]), false);
        }

        /// <summary>A line from the match itself, for everyone. Host only.</summary>
        public static void Say(string text) { if (BoltNetwork.isServer) Net.Send("chat", "", 0, Kit.Plain(text, 90)); }

        static void Add(string name, int team, string text)
        {
            Lines.Add(new Line { name = name, team = Mathf.Clamp(team, 0, 2), text = text, at = Time.time });
            if (Lines.Count > 30) Lines.RemoveAt(0);
        }

        internal static void Close()
        {
            Typing = null;
            GUIUtility.keyboardControl = 0;
        }

        internal static void Tick()
        {
            if (Open || Menu.Open || !Session.Modded || Dev.Active) return;
            if (key.Pressed) Typing = "";
        }

        internal static void Draw(float u, float bottom)
        {
            float w = u * 26, y = bottom;
            if (Open)
            {
                var e = Event.current;
                if (e.type == EventType.KeyDown && (e.keyCode == KeyCode.Escape || e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter))
                {
                    string s = Typing;
                    if (e.keyCode != KeyCode.Escape && s.Trim() != "") Net.Ask("say", Kit.Plain(s, 80));
                    closed = Time.realtimeSinceStartup;
                    Close();
                    e.Use();
                }
                else
                {
                    y -= u * 2.2f;
                    GUI.SetNextControlName("chat");
                    Typing = Ui.Field(new Rect(u, y, w, u * 2), Typing, 80, "Say something, then press Enter");
                    GUI.FocusControl("chat");
                    y -= u * .3f;
                }
            }
            for (int i = Lines.Count - 1, n = 0; i >= 0 && n < (Open ? 10 : 6); i--, n++)
            {
                var l = Lines[i];
                float a = Open ? 1 : Mathf.Clamp01(9 - (Time.time - l.at));
                if (a <= 0) break;
                y -= u * 1.45f;
                float x = u * 1.2f;
                if (l.name != "")
                {
                    Ui.Text(new Rect(x, y, w, u * 1.4f), l.name, .88f, Palette.Alpha(l.team == 0 ? Ui.Gold : Score.TeamColors[l.team], a));
                    x += Ui.TextWidth(l.name, .88f) + u * .5f;
                }
                Ui.Text(new Rect(x, y, w, u * 1.4f), l.text, .88f, new Color(1, 1, 1, (l.name == "" ? .7f : 1) * a));
            }
        }

        static float closed = -9;

        /// <summary>The Escape that closed the chat should not also open the menu.</summary>
        internal static bool JustClosed { get { return Time.realtimeSinceStartup - closed < .15f; } }

        internal static void Reset()
        {
            Lines.Clear();
            Typing = null;
        }
    }
}
