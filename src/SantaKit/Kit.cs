using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SantaKit
{
    /// <summary>The BepInEx plugin that starts everything. Mods use it for on-screen messages and logging.</summary>
    [BepInPlugin("santakit", "SantaKit", Version)]
    public class Kit : BaseUnityPlugin
    {
        public const string Version = "1.0.0";

        /// <summary>Goes up when mods written for this version would not run on older ones.</summary>
        public const int ApiVersion = 2;

        public static Kit Me { get; private set; }
        public static ManualLogSource Log { get; private set; }
        public static readonly CultureInfo Inv = CultureInfo.InvariantCulture;
        public static ModSettings Settings { get; private set; }
        public static Setting EmoteKey, MenuKey, OpenAtStart, HotReload;

        /// <summary>BepInEx/SantaKit: settings, downloads and the list of mods that are on.</summary>
        public static string Dir { get { return Path.Combine(Paths.BepInExRootPath, "SantaKit"); } }

        static string title = "", sub = "";
        static float toastUntil;
        public static string LastToast { get; private set; }

        /// <summary>Big words near the top of the screen for a few seconds.</summary>
        public static void Toast(string big, string small = "", float seconds = 2.5f)
        {
            title = big;
            sub = small;
            toastUntil = Time.realtimeSinceStartup + seconds;
            LastToast = big;
        }

        internal static void NoToast() { toastUntil = 0; }

        /// <summary>Text from other players, made safe to show and send.</summary>
        public static string Plain(string s, int max)
        {
            var b = new StringBuilder();
            foreach (char c in s ?? "")
                if (!char.IsControl(c) && c != '|') b.Append(c);
            s = b.ToString().Trim();
            return s.Length > max ? s.Substring(0, max) : s;
        }

        void Awake()
        {
            Me = this;
            Log = Logger;
            Directory.CreateDirectory(Dir);
            AppDomain.CurrentDomain.AssemblyResolve += Mods.Resolve;
            Settings = new ModSettings("santakit");
            MenuKey = Settings.Hotkey("menukey", "Menu", KeyCode.F1);
            EmoteKey = Settings.Hotkey("emotekey", "Emote wheel (hold)", KeyCode.B);
            OpenAtStart = Settings.Toggle("openatstart", "Open this menu when the game starts", true);
            HotReload = Settings.Toggle("hotreload", "Reload mods when their files change", false,
                "For people who make mods. Works offline and in matches you host alone");
            Display.Init();
            Link.Init();
            Controls.Init();
            Hud.Init();
            Chat.Init();
            Vote.Init();
            Stats.Init();
            new Harmony("santakit").PatchAll(typeof(Kit).Assembly);
            SceneManager.sceneLoaded += OnScene;
            Net.Listen("map", v => Maps.Received(v[0], v.Length > 1 && v[1] == "1"), false);
            Net.Listen("mode", v => Modes.Received(v[0], Net.ToNumber(v[1]), Net.ToWhole(v[2])), false);
            Net.Listen("row", Score.ReadRow, false);
            Net.Listen("outfit", Cosmetics.Received, true);
            Net.Listen("emote", Emotes.Received, true);
            Net.Listen("shot", v => Flying.Start(Net.ToWhole(v[0]), Net.ToWhole(v[1]), Net.ToVector(v[2]), Net.ToVector(v[3])), false);
            Net.Listen("end", v => Flying.End(Net.ToWhole(v[0]), v[1] == "1", Net.ToVector(v[2])), false);
            Net.Listen("beam", v =>
            {
                var s = Santa.FromKey(v[0]);
                var g = Weapons.Get(Net.ToWhole(v[1])) as GunWeapon;
                if (s && g != null) g.ShowShot(s, Net.ToVector(v[2]));
            }, false);
            Net.Listen("ram", v =>
            {
                var a = Net.ToVector(v[0]);
                Fx.Spark(a, 40, 20, .22f, .7f, i => i % 2 == 0 ? Palette.Gold : Color.white);
                Fx.Ring(a, 7, .3f, new Color(1f, .9f, .6f, .6f), Fx.Flat);
                Fx.Shake(a, .6f);
                Fx.Burst(a, 18, 16, .3f, .8f, i => i % 2 == 0 ? Palette.White : Palette.Ice);
                Fx.Play("pop", a, .9f);
            }, false);
            Dev.Read();
            Session.Init();
            Mods.Scan();
            if (Dev.Only != null)
                foreach (var m in Mods.All) m.Enabled = Dev.Only.Contains(m.Id);
            Mods.Sync();
            StartupWindow.TurnOff();
            Log.LogInfo("SantaKit " + Version + " ready, " + Mods.All.Count + " mods found");
        }

        void Start()
        {
            Display.Apply();
            if (!Dev.Active) Invoke("FirstWindow", .6f);
            StartCoroutine(Updates.Look());
        }

        void FirstWindow() { Display.ApplyWindow(); }

        void OnScene(Scene s, LoadSceneMode m)
        {
            Combat.Reset();
            Maps.Forget();
            Sky.Forget();
            Presents.Forget();
            Fx.Reset();
            Score.Reset();
            Modes.Reset();
            Vote.Reset();
            Chat.Reset();
            Stats.Reset();
            Hud.Reset();
            Rules.Forget();
            started = false;
            roundActive = false;
            Session.SceneLoaded(s.name);
            Presents.Configure();
            if (Session.InLevel) Maps.Apply();
            Display.Apply();
        }

        bool started, roundActive;
        float mapWait, changeWait;
        long stamp;

        void FixedUpdate()
        {
            if (!Session.InMatch || !BoltNetwork.isServer) return;
            float dt = Time.fixedDeltaTime;
            var g = GameModeManager.Instance;
            foreach (var s in Santa.Living()) s.HostTick(dt);
            Combat.HostTick(dt);
            if (!Session.Modded) return;
            bool act = g.IsRoundActive();
            if (act != roundActive)
            {
                roundActive = act;
                if (act) Mods.Each("round start", m => m.OnRoundStart());
                else Mods.Each("round end", m => m.OnRoundEnd());
            }
            Score.HostTick();
            Modes.HostTick(dt, act);
            Mods.Each("host tick", m => m.OnHostTick(dt));
            if ((mapWait -= dt) < 0)
            {
                mapWait = 5;
                Net.Send("map", Maps.Wanted, 0);
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            Session.Tick();
            Display.Tick();
            Menu.Tick();
            Fx.Tick(dt);
            if (HotReload.On && (changeWait -= Time.unscaledDeltaTime) < 0)
            {
                changeWait = 1;
                long n = Newest();
                if (stamp != 0 && n != stamp)
                {
                    if (!Session.InMatch || Session.Offline) Mods.Reload();
                }
                stamp = n;
            }
            if (!Session.InMatch)
            {
                Emotes.WheelOpen = false;
                return;
            }
            if (!started)
            {
                started = true;
                Rules.Apply();
                Alone();
                Mods.Each("match start", m => m.OnMatchStart());
            }
            Flying.Tick(dt);
            Sky.Tick();
            Maps.Tick(dt);
            Cosmetics.Tick();
            Emotes.Keys(Santa.Mine);
            Hud.Tick(dt);
            Chat.Tick();
            Vote.Keys();
            Stats.Tick();
            Modes.Tick(dt);
            Mods.Each("update", m => m.OnUpdate(dt));
        }

        // The game waits for a second player before anyone may move. When nobody else can come, that would be forever.
        static void Alone()
        {
            if (!Session.Offline || !BoltNetwork.isServer) return;
            var g = FindObjectOfType<GameInfoController>();
            if (!g) return;
            g.MinPlayersToStartGame = 1;
            g.SecondsBeforeStartingGame = Mathf.Min(g.SecondsBeforeStartingGame, 6);
        }

        static long Newest()
        {
            long n = 1;
            foreach (var m in Mods.All)
                foreach (var f in Directory.GetFiles(m.Folder, "*", SearchOption.AllDirectories))
                    if (f.IndexOf(Path.DirectorySeparatorChar + "src" + Path.DirectorySeparatorChar) < 0)
                        n = unchecked(n * 31 + File.GetLastWriteTimeUtc(f).Ticks);
            return n;
        }

        void OnGUI()
        {
            GUI.depth = -50;
            if (Session.InMatch && !Menu.Open)
            {
                Modes.Draw();
                Mods.Each("drawing", m => m.OnGui());
                Hud.Draw();
                Emotes.DrawWheel();
            }
            Menu.Draw();
            float left = toastUntil - Time.realtimeSinceStartup;
            if (left > 0 && !Menu.Open && !Hud.TableOpen)
            {
                float a = Mathf.Clamp01(left * 2), u = Ui.U;
                float y = Session.InMatch ? Screen.height * .69f : u * 10;
                Ui.Big(new Rect(0, y, Screen.width, u * 2.4f), title, 1.7f, Palette.Alpha(Ui.Gold, a), TextAnchor.MiddleCenter);
                Ui.Text(new Rect(0, y + u * 2.2f, Screen.width, u * 1.6f), sub, 1, new Color(1, 1, 1, a), TextAnchor.MiddleCenter);
            }
        }

        /// <summary>Set by a mod that draws its own crosshair.</summary>
        public static bool HideCrosshair;
    }
}
