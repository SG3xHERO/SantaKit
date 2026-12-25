using System;
using System.Collections.Generic;
using HarmonyLib;
using UnityEngine;

namespace SantaKit
{
    /// <summary>
    /// A way to play. Inherit from this and Add it in OnEnable. The game's own rules are Last Santa Standing: one life each, and the last one wins.
    /// Set the fields for the usual things. Override the methods for the rest.
    /// </summary>
    public abstract class GameMode
    {
        /// <summary>Unique, for example "deathmatch". Mods with one mode use the mod's id.</summary>
        public string Id;

        public string Name;
        public string Description = "";

        /// <summary>One short line shown to everyone when a round starts.</summary>
        public string Goal = "";

        public SantaMod Mod { get; internal set; }

        /// <summary>Come back after dying. Without it, everyone has one life.</summary>
        public bool Respawns = true;

        public float RespawnDelay = 3;

        /// <summary>Seconds a Santa cannot be hurt after coming back.</summary>
        public float SafeTime = 2;

        /// <summary>0, or 2 for Naughty against Nice.</summary>
        public int Teams;

        /// <summary>The first to have this many points wins. 0 means only time decides.</summary>
        public int PointsToWin;

        /// <summary>How long a round takes. 0 means as long as it needs.</summary>
        public float Minutes = 5;

        /// <summary>False when nothing should fall from the sky.</summary>
        public bool Presents = true;

        /// <summary>Where a bot should go when it has nothing better to do, or null. Host only.</summary>
        public virtual Vector3? BotGoal(Santa bot) { return null; }

        /// <summary>A round began. Host only.</summary>
        public virtual void OnStart() { }

        /// <summary>Every step while a round runs. Host only.</summary>
        public virtual void OnTick(float dt) { }

        /// <summary>A round ended. Host only.</summary>
        public virtual void OnEnd() { }

        /// <summary>A Santa just appeared, at the start or after dying. Give them a weapon here. Host only.</summary>
        public virtual void OnSpawn(Santa s) { }

        /// <summary>Somebody died. killer is null when nobody is to blame. Gives the killer a point unless you change it. Host only.</summary>
        public virtual void OnDied(Santa victim, Santa killer, string how)
        {
            if (killer && killer != victim) Score.Add(killer, 1);
        }

        /// <summary>Every frame, for everyone.</summary>
        public virtual void OnUpdate(float dt) { }

        /// <summary>Draw on the screen, for everyone. Use the Ui class.</summary>
        public virtual void OnGui() { }
    }

    /// <summary>Which mode is being played, and when a round is over.</summary>
    public static class Modes
    {
        public const string Original = "";
        public static readonly List<GameMode> All = new List<GameMode>();

        /// <summary>The mode being played, or null for Last Santa Standing.</summary>
        public static GameMode Current { get; private set; }

        /// <summary>Id of the mode for the next round. Empty is Last Santa Standing.</summary>
        public static string Wanted { get; private set; }

        /// <summary>Seconds left in this round. 0 without a time limit.</summary>
        public static float TimeLeft { get; private set; }

        static readonly System.Reflection.FieldInfo info = AccessTools.Field(typeof(GameModeManager), "_gameInfoController");
        static bool running;
        static float next, lonely;
        static readonly Dictionary<string, float> gone = new Dictionary<string, float>();
        static readonly HashSet<string> seen = new HashSet<string>();
        static Modes() { Wanted = ""; }
        public static GameMode Find(string id) { return All.Find(m => m.Id == id); }

        public static string NameOf(string id)
        {
            var m = Find(id);
            return id == Original ? "Last Santa Standing" : m != null ? m.Name : id;
        }

        public static string CurrentName { get { return Current != null ? Current.Name : NameOf(Original); } }
        static GameInfoController Info { get { return (GameInfoController)info.GetValue(GameModeManager.Instance); } }

        internal static void Add(GameMode m)
        {
            if (string.IsNullOrEmpty(m.Id)) m.Id = m.Mod.Info.Id;
            if (string.IsNullOrEmpty(m.Name)) m.Name = m.Id;
            if (Find(m.Id) != null || m.Id == Original) throw new Exception("there is already a mode called \"" + m.Id + "\"");
            All.Add(m);
        }

        internal static void Remove(GameMode m)
        {
            All.Remove(m);
            if (Wanted == m.Id) Wanted = Original;
            if (Current == m) Current = null;
        }

        /// <summary>Host: play this from the next round on.</summary>
        public static void Change(string id)
        {
            if (id != Original && Find(id) == null) return;
            Wanted = id;
            next = 0;
            if (Session.InMatch && BoltNetwork.isServer && running && (Current == null ? Original : Current.Id) != id) Chat.Say("Next round: " + NameOf(id));
        }

        internal static void Reset()
        {
            Current = null;
            running = false;
            TimeLeft = next = lonely = 0;
            gone.Clear();
            seen.Clear();
        }

        static void Safe(string what, Action<GameMode> f)
        {
            if (Current == null) return;
            try { f(Current); }
            catch (Exception e) { Mods.Fault(Current.Mod.Info, what, e); }
        }

        /// <summary>End the round now. name is who won. Host only.</summary>
        public static void Finish(string name)
        {
            if (!BoltNetwork.isServer || !Session.InMatch || !GameModeManager.Instance.IsRoundActive()) return;
            var s = Info.state;
            s.WinnerSteamName = name;
            s.CurrentRoundState = (int)RoundState.RoundEnded;
        }

        /// <summary>End the round with whoever has the most points as the winner. Host only.</summary>
        public static void FinishByPoints()
        {
            if (Current != null && Current.Teams > 0)
            {
                int best = 0;
                bool tie = false;
                for (int i = 1; i <= Current.Teams; i++)
                {
                    int a = Score.TeamPoints(i), b = best == 0 ? -1 : Score.TeamPoints(best);
                    if (a > b)
                    {
                        best = i;
                        tie = false;
                    }
                    else if (a == b) tie = true;
                }
                FinishTeam(tie ? 0 : best);
                return;
            }
            var l = Score.All;
            if (l.Count == 0 || l[0].Points <= 0 || (l.Count > 1 && l[1].Points == l[0].Points)) Finish("Nobody");
            else Finish(l[0]);
        }

        public static void Finish(Player p)
        {
            if (!GameModeManager.Instance.IsRoundActive()) return;
            p.Wins++;
            var s = p.Santa;
            Finish(p.Name);
            if (s && s.Alive) s.Body.PlayWinAnimation();
        }

        public static void FinishTeam(int team)
        {
            if (!GameModeManager.Instance.IsRoundActive()) return;
            if (team > 0)
                foreach (var p in Score.All)
                    if (p.Team == team)
                    {
                        p.Wins++;
                        var s = p.Santa;
                        if (s && s.Alive) s.Body.PlayWinAnimation();
                    }
            Finish(team == 0 ? "Nobody" : "Team " + Score.TeamNames[team]);
        }

        internal static void HostTick(float dt, bool active)
        {
            if (!active && running)
            {
                running = false;
                Safe("round end", m => m.OnEnd());
                // The game picks the winner itself in Last Santa Standing.
                var one = Santa.Living().FindAll(s => !s.IsPractice);
                if (Current == null && one.Count == 1 && GameModeManager.Instance.HasRoundEnded())
                {
                    var p = Score.Of(one[0]);
                    if (p != null) p.Wins++;
                }
                Vote.RoundOver();
            }
            if (!active)
            {
                seen.Clear();
                gone.Clear();
                if ((Current == null ? Original : Current.Id) != Wanted)
                {
                    Current = Find(Wanted);
                    next = 0;
                    Score.Shuffle();
                }
            }
            if (active && !running)
            {
                running = true;
                lonely = 0;
                Score.NewRound();
                Score.Shuffle();
                next = 0;
                Safe("round start", m => m.OnStart());
                TimeLeft = Current != null ? Current.Minutes * 60 : 0;
            }
            if (Time.time > next)
            {
                next = Time.time + 2;
                Net.Send("mode", Current == null ? Original : Current.Id, active ? Mathf.CeilToInt(TimeLeft) : 0, Current == null ? 0 : Current.PointsToWin);
            }
            if (!active || Current == null) return;
            foreach (var s in Santa.Living())
            {
                if (s.IsPractice || !seen.Add(s.Key)) continue;
                var x = s;
                s.SafeUntil = Time.time + (Current.Respawns ? Current.SafeTime : 0);
                Safe("spawn", m => m.OnSpawn(x));
            }
            if (Current.Respawns) Respawn();
            Safe("round", m => m.OnTick(dt));
            if (Current == null || !GameModeManager.Instance.IsRoundActive()) return;
            if (TimeLeft > 0 && (TimeLeft -= dt) <= 0)
            {
                TimeLeft = 0;
                FinishByPoints();
                return;
            }
            if (Current.PointsToWin > 0) CheckPoints();
            if (!Current.Respawns) CheckLives(dt);
        }

        static void CheckPoints()
        {
            if (Current.Teams > 0)
            {
                for (int i = 1; i <= Current.Teams; i++)
                    if (Score.TeamPoints(i) >= Current.PointsToWin)
                    {
                        FinishByPoints();
                        return;
                    }
                return;
            }
            var l = Score.All;
            if (l.Count > 0 && l[0].Points >= Current.PointsToWin) Finish(l[0]);
        }

        static void CheckLives(float dt)
        {
            var l = Santa.Living().FindAll(s => !s.IsPractice);
            bool over = l.Count <= 1;
            if (Current.Teams > 0 && l.Count > 0) over = l.TrueForAll(s => Score.TeamOf(s) == Score.TeamOf(l[0]));
            lonely = over ? lonely + dt : 0;
            if (lonely < .3f || (Session.Offline && l.Count == 1 && Score.All.Count < 2)) return;
            if (l.Count == 0) Finish("Nobody");
            else if (Current.Teams > 0) FinishTeam(Score.TeamOf(l[0]));
            else Finish(Score.Of(l[0]));
        }

        static void Respawn()
        {
            var alive = new HashSet<string>();
            foreach (var s in Santa.Living())
            {
                var p = Score.Of(s);
                if (p != null) alive.Add(p.Key);
            }
            var all = new List<BoltConnection> { null };
            all.AddRange(BoltNetwork.clients);
            foreach (var c in all)
            {
                string k = Score.KeyOf(c);
                if (alive.Contains(k))
                {
                    gone.Remove(k);
                    continue;
                }
                float at;
                if (!gone.TryGetValue(k, out at)) gone[k] = Time.time + Current.RespawnDelay;
                else if (Time.time > at)
                {
                    gone[k] = Time.time + 5;
                    Expect(k);
                    ServerCharacterManager.Instance.SpawnCharacter(c);
                }
            }
        }

        static string coming;

        /// <summary>The next Santa to appear is this player (a Player.Key), so that they can start near friends. Host only.</summary>
        public static void Expect(string key) { coming = key; }

        // Come back away from trouble. The game takes the next point in its list, so tell it which one that is.
        [HarmonyPatch(typeof(ServerCharacterManager), "spawnSantaEntity")]
        static class SpawnAway
        {
            static void Prefix(List<SpawnPoint> ____spawnPoints, ref int ____spawnPointIndex)
            {
                string key = coming;
                coming = null;
                if (Current == null || !Current.Respawns || !running || ____spawnPoints == null) return;
                var who = key == null ? null : Score.All.Find(p => p.Key == key);
                int team = who == null ? 0 : who.Team;
                float best = -1;
                for (int i = 0; i < ____spawnPoints.Count; i++)
                {
                    if (!____spawnPoints[i]) continue;
                    float near = 60;
                    foreach (var o in Santa.Living())
                        if (team == 0 || Score.TeamOf(o) != team) near = Mathf.Min(near, (o.transform.position - ____spawnPoints[i].transform.position).magnitude);
                    near += UnityEngine.Random.value * 8;
                    if (near <= best) continue;
                    best = near;
                    ____spawnPointIndex = i;
                }
            }
        }

        internal static void Died(Santa v, Santa k, string how)
        {
            if (GameModeManager.Instance.IsRoundActive()) Safe("died", m => m.OnDied(v, k, how));
        }

        /// <summary>The game ends a round when one Santa is left. Modes decide for themselves.</summary>
        internal static bool OwnEnding { get { return Current != null; } }

        internal static void Received(string id, float left, int points)
        {
            if (BoltNetwork.isServer) return;
            Current = Find(id);
            if (Current != null) Current.PointsToWin = points;
            if (Mathf.Abs(left - TimeLeft) > 1.5f || left == 0) TimeLeft = left;
        }

        internal static void Tick(float dt)
        {
            if (!BoltNetwork.isServer && TimeLeft > 0) TimeLeft = Mathf.Max(0, TimeLeft - dt);
            Safe("update", m => m.OnUpdate(dt));
        }

        /// <summary>Where the mode or any mod wants a bot to go. Host only.</summary>
        public static Vector3? BotGoal(Santa bot)
        {
            Vector3? to = null;
            foreach (var m in Mods.Active)
                try { to = to ?? m.Instance.BotGoal(bot); }
            catch (Exception e) { Kit.Log.LogWarning(m.Id + ": " + e.Message); }
            Safe("bots", m => to = to ?? m.BotGoal(bot));
            return to;
        }

        internal static void Draw() { Safe("drawing", m => m.OnGui()); }
    }

    /// <summary>After some rounds, everyone picks what comes next.</summary>
    public static class Vote
    {
        internal class Choice
        {
            public string map, mode;
            public int votes;
        }

        internal static readonly List<Choice> Choices = new List<Choice>();
        static readonly Dictionary<string, int> voted = new Dictionary<string, int>();
        internal static int Mine = -1;
        internal static float Ends;
        static int rounds;
        public static Setting After, Rounds;
        public static bool Open { get { return Choices.Count > 0 && Time.time < Ends; } }

        internal static void Init()
        {
            After = Kit.Settings.Choice("after", "After that", 0, new[] { "Everyone votes", "Surprise us", "Play the same again" });
            Rounds = Kit.Settings.Slider("rounds", "Rounds before the next map", 3, 1, 15);
            Net.ListenHost("vote", (from, v) =>
            {
                int n = Net.ToWhole(v[0]);
                if (!Open || n < 0 || n >= Choices.Count) return;
                voted[from] = n;
                Tell();
            });
            Net.Listen("choice", v =>
            {
                int i = Net.ToWhole(v[0]);
                if (i == 0 && Net.ToWhole(v[4]) == 1)
                {
                    Choices.Clear();
                    Mine = -1;
                }
                while (Choices.Count <= i) Choices.Add(new Choice());
                Choices[i].map = v[1];
                Choices[i].mode = v[2];
                Choices[i].votes = Net.ToWhole(v[3]);
                Ends = Time.time + Net.ToNumber(v[5]);
            }, false);
        }

        internal static void Reset()
        {
            Choices.Clear();
            voted.Clear();
            rounds = 0;
            Ends = 0;
        }

        static void Tell(bool first = false)
        {
            foreach (var c in Choices) c.votes = 0;
            foreach (var v in voted.Values) Choices[v].votes++;
            var l = Choices.ToArray();
            for (int i = 0; i < l.Length; i++) Net.Send("choice", i, l[i].map, l[i].mode, l[i].votes, first ? 1 : 0, Ends - Time.time);
        }

        internal static void RoundOver()
        {
            if (++rounds < Rounds.Index || After.Index == 2 || !GameModeManager.Instance.HasRoundEnded()) return;
            var maps = Maps.All.ConvertAll(m => m.Id);
            maps.Add(Maps.Original);
            var modes = Modes.All.ConvertAll(m => m.Id);
            modes.Add(Modes.Original);
            if (maps.Count * modes.Count < 2) return;
            rounds = 0;
            voted.Clear();
            Choices.Clear();
            for (int tries = 0; tries < 60 && Choices.Count < (After.Index == 1 ? 1 : 3); tries++)
            {
                var c = new Choice { map = maps[UnityEngine.Random.Range(0, maps.Count)], mode = modes[UnityEngine.Random.Range(0, modes.Count)] };
                bool same = c.map == Maps.Wanted && c.mode == Modes.Wanted;
                if (!same && !Choices.Exists(x => x.map == c.map && (x.mode == c.mode || (maps.Count > 2 && tries < 40)))) Choices.Add(c);
            }
            Ends = Time.time + (After.Index == 1 ? .5f : 8);
            Tell(true);
            Combat.Later(Ends - Time.time, Decide);
        }

        static void Decide()
        {
            if (Choices.Count == 0) return;
            foreach (var c in Choices) c.votes = 0;
            foreach (var v in voted.Values) Choices[v].votes++;
            int most = 0;
            foreach (var c in Choices) most = Mathf.Max(most, c.votes);
            var l = Choices.FindAll(c => c.votes == most);
            var win = l[UnityEngine.Random.Range(0, l.Count)];
            Modes.Change(win.mode);
            if (win.map != Maps.Wanted) Maps.Change(win.map);
            Choices.Clear();
        }

        internal static void Keys()
        {
            if (!Open || Chat.Open || Menu.Open || Choices.Count < 2) return;
            for (int i = 0; i < Choices.Count; i++)
                if (Input.GetKeyDown(KeyCode.Alpha1 + i) && Mine != i)
                {
                    Mine = i;
                    Net.Ask("vote", i);
                }
        }
    }
}
