using System;
using UnityEngine;

namespace SantaKit
{
    /// <summary>What this player has done so far. Kept on this PC only, and just for fun: the level is shown to others but changes nothing.</summary>
    public static class Stats
    {
        static readonly string[] titles = { "Stocking Filler", "Elf on Trial", "Gift Wrapper", "Chimney Climber", "Sleigh Mechanic", "Reindeer Handler",
            "Naughty Lister", "Workshop Foreman", "Sack Commander", "Father Christmas" };

        public static int Kills { get { return Get("kills"); } }
        public static int Deaths { get { return Get("deaths"); } }
        public static int Wins { get { return Get("wins"); } }
        public static int Rounds { get { return Get("rounds"); } }
        public static int Points { get { return Get("xp"); } }
        public static int BestStreak { get { return Get("streak"); } }

        // Level 2 needs 100, level 3 needs 400, level 4 needs 900...
        public static int Level { get { return Mathf.Min(99, 1 + (int)Mathf.Sqrt(Points / 100f)); } }
        public static float Progress { get { return Mathf.InverseLerp((Level - 1) * (Level - 1) * 100, Level * Level * 100, Points); } }
        public static string Title { get { return titles[Mathf.Min(titles.Length - 1, (Level - 1) / 3)]; } }

        static int Get(string k)
        {
            int n;
            return int.TryParse(Kit.Settings["stat." + k], out n) ? Mathf.Max(0, n) : 0;
        }

        static void Add(string k, int n) { Kit.Settings["stat." + k] = (Get(k) + n).ToString(); }
        static bool wasActive;
        static int winsBefore;
        static float tell;

        static void Earn(int xp)
        {
            int l = Level;
            Add("xp", xp);
            if (Level > l) Kit.Toast("LEVEL " + Level, Title, 3);
            tell = 0;
        }

        internal static void Init()
        {
            Net.ListenHost("level", (from, v) =>
            {
                var p = Score.Find(from);
                if (p != null) p.Level = Mathf.Clamp(Net.ToWhole(v[0]), 1, 99);
            });
        }

        internal static void Death(string killer, string victim, int streak)
        {
            var me = Score.Mine;
            if (me == null || Session.Offline && !GameModeManager.Instance.IsRoundActive()) return;
            if (killer == me.Key)
            {
                Add("kills", 1);
                if (streak > BestStreak) Kit.Settings["stat.streak"] = streak.ToString();
                Earn(20 + Mathf.Min(streak, 5) * 5);
            }
            if (victim == me.Key) Add("deaths", 1);
        }

        internal static void Tick()
        {
            if (!Session.Modded) return;
            var me = Score.Mine;
            if (me == null) return;
            bool a = GameModeManager.Instance.IsRoundActive();
            if (a && !wasActive) winsBefore = me.Wins;
            if (!a && wasActive) endedAt = Time.time;
            wasActive = a;
            // The new number of wins may arrive a moment after the round is over.
            if (endedAt > 0 && Time.time - endedAt > 3)
            {
                endedAt = -1;
                if (Score.All.Count > 1)
                {
                    Add("rounds", 1);
                    if (me.Wins > winsBefore) Add("wins", 1);
                    Earn(me.Wins > winsBefore ? 120 : 25);
                }
            }
            if (Time.time > tell)
            {
                tell = Time.time + 20;
                Net.Ask("level", Level);
            }
        }

        static float endedAt = -1;

        internal static void Reset()
        {
            wasActive = false;
            endedAt = -1;
            tell = 0;
        }
    }
}
