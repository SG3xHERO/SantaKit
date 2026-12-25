using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using BepInEx;
using ExitGames.Client.Photon.LoadBalancing;
using HarmonyLib;
using Steamworks;
using UdpKit;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace SantaKit
{
    /// <summary>Hosting, joining, and giving players the host's mods and map while they join.</summary>
    public static class Session
    {
        public enum Who { Friends, InviteOnly, Public, JustMe }
        public static readonly string[] WhoNames = { "Friends", "Invite or code only", "Everyone", "Just me" };

        /// <summary>True in a match that was hosted or joined through SantaKit. The game's own buttons start normal matches.</summary>
        public static bool Modded { get; private set; }

        public static bool Hosting { get; private set; }

        /// <summary>Hosting with "Just me".</summary>
        public static bool Offline { get; private set; }

        public static string Code { get; private set; }

        /// <summary>The level is loaded.</summary>
        public static bool InLevel { get; private set; }

        public static bool InMainMenu { get; private set; }

        /// <summary>The level is loaded and the match is running.</summary>
        public static bool InMatch
        {
            get
            {
                return InLevel && BoltNetwork.isRunning && CharacterTracker.Instance != null && GameModeManager.Instance != null
                    && GameModeManager.Instance.IsGameModeInfoLoaded();
            }
        }

        // What the menu shows while something is going on.
        public static string Status = "", Problem = "";

        public static bool Busy { get; private set; }

        public class Offered
        {
            public string id, name, version, category, hash;
            public int size;
            public bool code, known;
            public byte[] data;
            public ModInfo local;
        }

        internal static List<Offered> Asking;
        internal static int Answer;
        internal static string HostName;
        static string offeredMap;
        internal const byte EventCode = 99;
        internal const int Protocol = 3;
        const int Chunk = 16384, MaxTotal = 60 * 1024 * 1024, MaxMods = 64, Window = 6;
        static List<ModInfo> serving = new List<ModInfo>();
        static string pendingCode;
        static bool stranger;
        static List<Offered> offer;
        static int hostActor, curIndex;
        static byte[] cur;
        static readonly Dictionary<int, bool> got = new Dictionary<int, bool>();
        static CSteamID lobby = CSteamID.Nil;
        static bool lobbyAsked, steam;
        static ulong startLobby;
        static float nextInfo;
        static Callback<GameLobbyJoinRequested_t> cbJoin;
        static Callback<LobbyEnter_t> cbEnter;
        static Callback<LobbyCreated_t> cbCreated;
        public static bool SteamReady { get { return steam; } }
        public static string LastMap { get { return Kit.Settings["map"] ?? ""; } set { Kit.Settings["map"] = value; } }
        public static string LastMode { get { return Kit.Settings["mode"] ?? ""; } set { Kit.Settings["mode"] = value; } }
        static Coroutine Run(IEnumerator e) { return Kit.Me.StartCoroutine(e); }
        static string Cache { get { return Path.Combine(Dev.Fresh ? Dev.Folder : Kit.Dir, "downloads"); } }

        internal static void Init()
        {
            Code = "";
            Directory.CreateDirectory(Cache);
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++)
                if (a[i] == "+connect_lobby") ulong.TryParse(a[i + 1], out startLobby);
        }

        static Dictionary<string, string> launch;
        static bool launchRead;

        /// <summary>What the santa tool asked for, once.</summary>
        internal static Dictionary<string, string> Launch
        {
            get
            {
                if (launchRead) return launch;
                launchRead = true;
                string p = Path.Combine(Kit.Dir, "launch.txt");
                if (!File.Exists(p)) return null;
                try
                {
                    var d = new Dictionary<string, string>();
                    foreach (var l in File.ReadAllLines(p))
                    {
                        int i = l.IndexOf('=');
                        if (i > 0) d[l.Substring(0, i)] = l.Substring(i + 1);
                    }
                    File.Delete(p);
                    long t;
                    if (!d.ContainsKey("action") || !d.ContainsKey("time") || !long.TryParse(d["time"], out t)
                        || Math.Abs((DateTime.UtcNow - new DateTime(t, DateTimeKind.Utc)).TotalMinutes) > 15)
                        return null;
                    return launch = d;
                }
                catch (Exception e)
                {
                    Kit.Log.LogWarning("launch.txt: " + e.Message);
                    return null;
                }
            }
        }

        internal static void SceneLoaded(string scene)
        {
            InMainMenu = scene == "MainMenu";
            InLevel = !InMainMenu && BoltNetwork.isRunning;
            Net.Reset();
            if (InMainMenu)
            {
                leaving = false;
                Hosting = Modded = Offline = false;
                Code = "";
                Maps.Want("");
                LeaveLobby();
                Mods.Sync();
                Run(MenuReady());
            }
            else if (InLevel && !Modded)
            {
                Maps.Want("");
                Mods.OnlyClientMods();
            }
        }

        static IEnumerator MenuReady()
        {
            yield return new WaitForSeconds(.5f);
            SetupSteam();
            if (!Dev.Active) Run(Link.Measure());
            if (startLobby != 0 && steam)
            {
                var id = new CSteamID(startLobby);
                startLobby = 0;
                Status = "Joining your friend...";
                SteamMatchmaking.JoinLobby(id);
            }
            else if (pendingCode != null)
            {
                var c = pendingCode;
                pendingCode = null;
                Join(c, null);
            }
        }

        static void Fail(string s)
        {
            Problem = s;
            Status = "";
            Busy = false;
            Asking = null;
            Kit.Log.LogWarning(s);
        }

        // ---- codes ----
        const string Letters = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789"; // 32 of them, none that look alike

        static string NewCode()
        {
            var b = new byte[12];
            new RNGCryptoServiceProvider().GetBytes(b);
            var s = new StringBuilder("SANTA");
            // The first letter says which region the match meets in.
            for (int i = 0; i < 12; i++)
            {
                if (i % 4 == 0) s.Append('-');
                s.Append(Letters[i == 0 ? Link.Number(Link.Want) : b[i] % 32]);
            }
            return s.ToString();
        }

        public static string CleanCode(string s)
        {
            var b = new StringBuilder();
            foreach (char c in (s ?? "").Trim().ToUpperInvariant())
                if (c != '-' && c != ' ') b.Append(c);
            s = b.ToString();
            if (s.StartsWith("SANTA")) s = s.Substring(5);
            if (s.Length != 12) return null;
            foreach (char c in s)
                if (Letters.IndexOf(c) < 0) return null;
            return "SANTA-" + s.Substring(0, 4) + "-" + s.Substring(4, 4) + "-" + s.Substring(8, 4);
        }

        // ---- Steam ----
        static void SetupSteam()
        {
            if (steam) return;
            try { SteamUser.GetSteamID(); }
            catch
            {
                Kit.Log.LogInfo("Steam is not available. Codes still work.");
                return;
            }
            cbJoin = Callback<GameLobbyJoinRequested_t>.Create(r => SteamMatchmaking.JoinLobby(r.m_steamIDLobby));
            cbCreated = Callback<LobbyCreated_t>.Create(r =>
            {
                if (r.m_eResult != EResult.k_EResultOK)
                {
                    Kit.Toast("NO STEAM INVITES", "Share the code instead", 4);
                    return;
                }
                var id = new CSteamID(r.m_ulSteamIDLobby);
                if (!Hosting)
                {
                    SteamMatchmaking.LeaveLobby(id);
                    return;
                }
                lobby = id;
                SteamMatchmaking.SetLobbyData(id, "santakit", Protocol.ToString());
                SteamMatchmaking.SetLobbyData(id, "code", Code);
                LobbyInfo();
                Kit.Log.LogInfo("Steam lobby ready");
            });
            cbEnter = Callback<LobbyEnter_t>.Create(r =>
            {
                var id = new CSteamID(r.m_ulSteamIDLobby);
                var owner = SteamMatchmaking.GetLobbyOwner(id);
                if (owner == SteamUser.GetSteamID()) return;
                string c = CleanCode(SteamMatchmaking.GetLobbyData(id, "code"));
                if (c == null || SteamMatchmaking.GetLobbyData(id, "santakit") != Protocol.ToString())
                {
                    SteamMatchmaking.LeaveLobby(id);
                    Fail("That server has closed, or uses another version of SantaKit.");
                    return;
                }
                LeaveLobby();
                lobby = id;
                bool friend = SteamFriends.HasFriend(owner, EFriendFlags.k_EFriendFlagImmediate);
                string n = Kit.Plain(SteamFriends.GetFriendPersonaName(owner), 32);
                stranger = !friend;
                if (InMainMenu) Begin(c, n);
                else
                {
                    pendingCode = c;
                    Leave();
                }
            });
            steam = true;
        }

        static void LeaveLobby()
        {
            if (lobby != CSteamID.Nil && steam) SteamMatchmaking.LeaveLobby(lobby);
            lobby = CSteamID.Nil;
            lobbyAsked = false;
        }

        static void LobbyInfo()
        {
            var n = new List<string>();
            foreach (var m in serving) n.Add(m.Name);
            string ms = string.Join(", ", n.ToArray());
            int c = 1;
            if (BoltNetwork.isRunning)
                foreach (var x in BoltNetwork.clients) c++;
            SteamMatchmaking.SetLobbyData(lobby, "name", Kit.Plain(ServerName, 32));
            SteamMatchmaking.SetLobbyData(lobby, "mods", Kit.Plain(ms, 90));
            SteamMatchmaking.SetLobbyData(lobby, "map", Kit.Plain(Maps.NameOf(Maps.Wanted), 40));
            SteamMatchmaking.SetLobbyData(lobby, "mode", Kit.Plain(Modes.NameOf(Modes.Wanted), 40));
            SteamMatchmaking.SetLobbyData(lobby, "players", c.ToString());
            SteamMatchmaking.SetLobbyData(lobby, "region", Link.Want ?? "");
            SteamMatchmaking.SetLobbyData(lobby, "distance", Mathf.Max(0, Link.PingTo(Link.Want)).ToString());
        }

        public static string ServerName
        {
            get { return Kit.Settings["servername"] ?? "Santa's Workshop"; }
            set { Kit.Settings["servername"] = Kit.Plain(value, 32); }
        }

        public static int WhoCanJoin
        {
            get
            {
                int n;
                return int.TryParse(Kit.Settings["who"], out n) ? Mathf.Clamp(n, 0, 3) : 0;
            }
            set { Kit.Settings["who"] = value.ToString(); }
        }

        public static void Invite()
        {
            if (lobby != CSteamID.Nil) SteamFriends.ActivateGameOverlayInviteDialog(lobby);
            else Kit.Toast("NO STEAM INVITES", "Share the code instead: " + Code, 4);
        }

        // ---- hosting ----
        public static void Host(string map) { Host(map, LastMode, WhoCanJoin == (int)Who.JustMe); }

        /// <summary>alone: nobody can join, and no friends are told.</summary>
        public static void Host(string map, string mode, bool alone)
        {
            if (Busy || Hosting || !InMainMenu) return;
            Problem = "";
            Mods.Sync();
            foreach (var m in Mods.All)
                if (m.Enabled && !m.Active)
                {
                    Fail(m.Name + " can't start: " + m.Problem);
                    return;
                }
            if (map != Maps.Original && Maps.Find(map) == null)
            {
                Fail("The map \"" + map + "\" is not there. Is its mod switched on?");
                return;
            }
            Modes.Change(Modes.Find(mode) == null ? Modes.Original : mode);
            Run(HostRoutine(map, alone));
        }

        static IEnumerator HostRoutine(string map, bool alone)
        {
            Busy = true;
            Status = "Starting your server...";
            serving = Mods.Shared();
            long total = 0;
            foreach (var m in serving)
                try
                {
                    m.Forget();
                    total += m.Pack.Length;
                }
            catch (Exception e)
            {
                Fail(m.Name + ": " + e.Message);
                yield break;
            }
            if (total > MaxTotal)
            {
                Fail("These mods are over 60 MB together, which is too much to send to players.");
                yield break;
            }
            Offline = alone || (Dev.Active && !Dev.Online);
            if (!Offline) yield return Run(Link.Measure());
            Link.Want = Link.Mine;
            Code = NewCode();
            Hosting = Modded = true;
            Maps.Want(map);
            var ui = UnityEngine.Object.FindObjectOfType<MainMenuUI>();
            ui.OnHostButtonClicked();
            yield return new WaitForSeconds(.3f);
            float t = Time.realtimeSinceStartup;
            while (!BoltNetwork.isRunning && Time.realtimeSinceStartup - t < 20)
            {
                ui.HostNameInput.text = Code;
                if (ui.HostNameLabel) ui.HostNameLabel.text = Code;
                ui.OnCreateHostedGameClicked();
                yield return new WaitForSeconds(.5f);
            }
            while (!InRoom && Time.realtimeSinceStartup - t < 40) yield return null;
            Status = "";
            Busy = false;
            if (!InRoom)
            {
                Hosting = Modded = Offline = false;
                Fail("Could not reach the game's servers. Check your internet connection and try again.");
                yield break;
            }
            Kit.Log.LogInfo("Hosting " + serving.Count + " mods, map " + Maps.NameOf(map) + ", region " + Link.NameOf(Link.Want));
            if (steam && !lobbyAsked && !Offline && !Dev.Active)
            {
                lobbyAsked = true;
                SteamMatchmaking.CreateLobby(WhoCanJoin == (int)Who.Public ? ELobbyType.k_ELobbyTypePublic : WhoCanJoin == (int)Who.InviteOnly
                    ? ELobbyType.k_ELobbyTypePrivate : ELobbyType.k_ELobbyTypeFriendsOnly, 16);
            }
        }

        static bool leaving;

        /// <summary>The host left or the connection broke. The game has its own window for that; this goes to the menu and says so there.</summary>
        internal static void Dropped()
        {
            if (leaving) return;
            leaving = true;
            Run(ToMenu());
            Problem = "The host left, or the connection was lost.";
        }

        static IEnumerator ToMenu()
        {
            // The network is already closing. Closing it a second time is an error.
            for (float t = Time.realtimeSinceStartup; BoltNetwork.isRunning && Time.realtimeSinceStartup - t < 4;) yield return null;
            yield return new WaitForSecondsRealtime(.3f);
            if (InMainMenu) yield break;
            if (BoltNetwork.isRunning) Leave();
            else UnityEngine.SceneManagement.SceneManager.LoadScene("MainMenu");
        }

        public static void Leave()
        {
            leaving = true;
            var g = UnityEngine.Object.FindObjectOfType<GameplaySceneManager>();
            if (g) g.DisconnectAndExitToMainMenu();
        }

        static LoadBalancingClient Room
        {
            get
            {
                var p = PhotonPoller.Instance;
                return p ? p.LoadBalancerClient : null;
            }
        }

        static bool InRoom
        {
            get
            {
                var l = Room;
                return l != null && l.State == ClientState.Joined;
            }
        }

        // ---- messages while joining ----
        // Q: which mods? M: these. G: give me a piece. D: here it is.
        static void Send(int actor, byte[] b)
        {
            Room.OpRaiseEvent(EventCode, b, true, new RaiseEventOptions { TargetActors = new[] { actor } });
        }

        static byte[] Message(char type, Action<BinaryWriter> f)
        {
            var ms = new MemoryStream();
            var w = new BinaryWriter(ms, Encoding.UTF8);
            w.Write((byte)type);
            f(w);
            w.Flush();
            return ms.ToArray();
        }

        internal static void OnMessage(int from, byte[] b)
        {
            if (b == null || b.Length == 0) return;
            var r = new BinaryReader(new MemoryStream(b), Encoding.UTF8);
            char t = (char)r.ReadByte();
            if (Hosting)
            {
                // a host only ever hands out the mods that are switched on
                if (t == 'Q')
                    Send(from, Message('M', w =>
                    {
                        w.Write(Protocol);
                        w.Write(Maps.Wanted);
                        w.Write(serving.Count);
                        foreach (var m in serving)
                        {
                            w.Write(m.Id);
                            w.Write(m.Name);
                            w.Write(m.Version);
                            w.Write(m.Category);
                            w.Write(m.HasCode);
                            w.Write(m.Pack.Length);
                            w.Write(m.Hash);
                        }
                    }));
                else if (t == 'G')
                {
                    int i = r.ReadInt32(), c = r.ReadInt32();
                    if (i < 0 || i >= serving.Count || c < 0 || (long)c * Chunk >= serving[i].Pack.Length) return;
                    var d = serving[i].Pack;
                    int n = Math.Min(Chunk, d.Length - c * Chunk);
                    Send(from, Message('D', w => { w.Write(i); w.Write(c); w.Write(n); w.Write(d, c * Chunk, n); }));
                }
                return;
            }
            if (!Busy || from != hostActor) return; // only the host of the room we asked for may send anything
            if (t == 'M' && offer == null)
            {
                if (r.ReadInt32() != Protocol)
                {
                    Fail("The host has another version of SantaKit. Both of you need the same one.");
                    return;
                }
                string map = Kit.Plain(r.ReadString(), 80);
                int n = r.ReadInt32();
                if (n < 0 || n > MaxMods) throw new Exception("mod count");
                long total = 0;
                var l = new List<Offered>();
                for (int i = 0; i < n; i++)
                {
                    var m = new Offered { id = r.ReadString(), name = Kit.Plain(r.ReadString(), 40), version = Kit.Plain(r.ReadString(), 16),
                        category = Kit.Plain(r.ReadString(), 16), code = r.ReadBoolean(), size = r.ReadInt32(), hash = r.ReadString() };
                    if (!ModInfo.IdRule.IsMatch(m.id) || m.id.Length > 40 || m.size <= 0 || m.size > ModPack.MaxBytes || (total += m.size) > MaxTotal
                        || !IsHash(m.hash) || l.Exists(x => x.id == m.id))
                        throw new Exception("mod entry");
                    l.Add(m);
                }
                offeredMap = map;
                offer = l;
            }
            else if (t == 'D' && cur != null)
            {
                int i = r.ReadInt32(), c = r.ReadInt32(), n = r.ReadInt32();
                if (i != curIndex || c < 0 || (long)c * Chunk >= cur.Length || n != Math.Min(Chunk, cur.Length - c * Chunk) || got.ContainsKey(c))
                    return;
                var d = r.ReadBytes(n);
                if (d.Length != n) return;
                Buffer.BlockCopy(d, 0, cur, c * Chunk, n);
                got[c] = true;
            }
        }

        static bool IsHash(string s)
        {
            if (s.Length != 64) return false;
            foreach (char c in s)
                if (!(c >= '0' && c <= '9' || c >= 'a' && c <= 'f')) return false;
            return true;
        }

        static string ApprovedFile { get { return Path.Combine(Dev.Active ? Dev.Folder : Kit.Dir, "approved.txt"); } }
        static bool Approved(string hash) { return File.Exists(ApprovedFile) && Array.IndexOf(File.ReadAllLines(ApprovedFile), hash) >= 0; }

        static void Approve(string hash)
        {
            if (!Approved(hash)) File.AppendAllText(ApprovedFile, hash + Environment.NewLine);
        }

        // ---- joining ----
        public static void Join(string code, string host)
        {
            stranger = false;
            Begin(code, host);
        }

        internal static void JoinLobby(CSteamID id, string name)
        {
            Status = "Joining " + name + "...";
            SteamMatchmaking.JoinLobby(id);
        }

        static void Begin(string code, string host)
        {
            if (Busy || !InMainMenu) return;
            code = CleanCode(code);
            if (code == null)
            {
                Fail("That code does not look right. It should be like SANTA-ABCD-EFGH-JKLM.");
                return;
            }
            Link.Want = Link.FromNumber(Letters.IndexOf(code[6]));
            if (Link.Want == null)
            {
                Fail("That code is from a newer version of SantaKit. Update yours to join.");
                return;
            }
            HostName = host;
            Busy = true;
            Problem = "";
            Run(JoinRoutine(code));
        }

        static bool Over(float since, float s) { return Time.realtimeSinceStartup - since > s; }

        static IEnumerator Stop()
        {
            if (BoltNetwork.isRunning) BoltLauncher.Shutdown();
            float t = Time.realtimeSinceStartup;
            while ((BoltNetwork.isRunning || PhotonPoller.Instance) && !Over(t, 8)) yield return null;
            yield return new WaitForSeconds(.3f);
        }

        static IEnumerator GiveUp(string why)
        {
            cur = null;
            Asking = null;
            Status = "Disconnecting...";
            yield return Run(Stop());
            Modded = false;
            Mods.Sync();
            Busy = false;
            Status = "";
            LeaveLobby();
            if (why != null) Fail(why);
        }

        // A copy of the mod that is already here: installed, or downloaded before.
        static ModInfo Local(Offered o)
        {
            var m = Mods.Find(o.id);
            if (m != null && m.Problem == null)
                try
                {
                    if (m.Hash == o.hash) return m;
                }
            catch (Exception)
            { }
            string dir = Path.Combine(Cache, o.hash);
            if (!Directory.Exists(dir)) return null;
            try
            {
                if (ModPack.Hash(ModPack.Build(dir)) == o.hash) return ReadDownload(dir, o);
            }
            catch (Exception e) { Kit.Log.LogWarning("Download " + o.id + ": " + e.Message); }
            return null;
        }

        static ModInfo ReadDownload(string dir, Offered o)
        {
            var m = ModInfo.Read(dir);
            if (m.Problem == null && m.Id != o.id) m.Problem = "its name does not match";
            if (m.Problem == null && m.HasCode != o.code)
                m.Problem = "the host said it " + (o.code ? "has" : "has no") + " program, which is not true";
            if (m.Problem != null) throw new Exception(o.name + ": " + m.Problem);
            m.Downloaded = true;
            return m;
        }

        static IEnumerator JoinRoutine(string code)
        {
            offer = null;
            cur = null;
            Modded = true;
            Status = "Connecting...";
            yield return Run(Stop());
            BoltLauncher.StartClient();
            float t = Time.realtimeSinceStartup;
            while ((Room == null || Room.State != ClientState.JoinedLobby) && !Over(t, 20)) yield return null;
            if (Room == null || Room.State != ClientState.JoinedLobby)
            {
                yield return Run(GiveUp("Could not reach the game's servers. Check your internet connection."));
                yield break;
            }
            Status = "Finding the server...";
            Room.OpJoinRoom(code, null);
            t = Time.realtimeSinceStartup;
            while (!InRoom && !Over(t, 12)) yield return null;
            if (!InRoom)
            {
                yield return Run(GiveUp("No server found for that code. It may have closed, or be full."));
                yield break;
            }
            hostActor = PhotonPoller.Instance.HostPlayerId;
            Status = "Asking which mods it uses...";
            for (int k = 0; k < 5 && offer == null && Busy; k++)
            {
                Send(hostActor, Message('Q', w => w.Write(Protocol)));
                t = Time.realtimeSinceStartup;
                while (offer == null && Busy && !Over(t, 3)) yield return null;
            }
            if (!Busy)
            {
                string why = Problem;
                yield return Run(GiveUp(why));
                yield break;
            }
            if (offer == null)
            {
                yield return Run(GiveUp("The host did not answer."));
                yield break;
            }
            bool ask = false;
            foreach (var o in offer)
            {
                o.local = Local(o);
                o.known = o.local != null && (!o.local.Downloaded || !o.code || Approved(o.hash));
                if (!o.known) ask = true;
                if (o.local == null && o.code && stranger)
                {
                    yield return Run(GiveUp("This server uses \"" + o.name
                        + "\", which contains a program and is different from what you have. For your safety, programs are only downloaded from friends and with a code. Install that mod yourself to join."));
                    yield break;
                }
            }
            if (ask)
            {
                Answer = 0;
                Asking = offer;
                Status = "";
                while (Answer == 0 && InRoom) yield return null;
                Asking = null;
                if (!InRoom)
                {
                    yield return Run(GiveUp("The server closed."));
                    yield break;
                }
                if (Answer < 0)
                {
                    yield return Run(GiveUp(null));
                    yield break;
                }
            }
            var mods = new List<ModInfo>();
            for (int i = 0; i < offer.Count; i++)
            {
                var o = offer[i];
                if (o.local == null)
                {
                    got.Clear();
                    curIndex = i;
                    cur = new byte[o.size];
                    int chunks = (o.size + Chunk - 1) / Chunk, tries = 0;
                    var asked = new Dictionary<int, float>();
                    t = Time.realtimeSinceStartup;
                    while (got.Count < chunks)
                    {
                        int open = 0;
                        for (int c = 0; c < chunks && open < Window; c++)
                        {
                            if (got.ContainsKey(c)) continue;
                            open++;
                            float at;
                            if (asked.TryGetValue(c, out at))
                            {
                                if (!Over(at, 5)) continue;
                                tries++;
                            }
                            asked[c] = Time.realtimeSinceStartup;
                            int cc = c, ii = i;
                            Send(hostActor, Message('G', w => { w.Write(ii); w.Write(cc); }));
                        }
                        Status = "Downloading " + o.name + "   " + got.Count * 100 / chunks + "%   (" + (i + 1) + " of " + offer.Count + ")";
                        yield return null;
                        if (!InRoom || tries > 20)
                        {
                            yield return Run(GiveUp("The download was interrupted. Try joining again."));
                            yield break;
                        }
                    }
                    string bad = null;
                    try
                    {
                        if (ModPack.Hash(cur) != o.hash) throw new Exception("the download was damaged");
                        if (ModPack.ContainsCode(cur) && !o.code)
                            throw new Exception("the host said it has no program, which is not true");
                        string dir = Path.Combine(Cache, o.hash);
                        if (Directory.Exists(dir)) Directory.Delete(dir, true);
                        ModPack.Extract(cur, dir);
                        o.local = ReadDownload(dir, o);
                        Kit.Log.LogInfo("Downloaded " + o.name + ", " + o.size + " bytes in "
                            + (Time.realtimeSinceStartup - t).ToString("0.0") + " s");
                    }
                    catch (Exception e) { bad = e.Message; }
                    cur = null;
                    if (bad != null)
                    {
                        yield return Run(GiveUp(o.name + " was refused: " + bad));
                        yield break;
                    }
                }
                if (o.code) Approve(o.hash);
                mods.Add(o.local);
            }
            string failed = null;
            try
            {
                Mods.UseForMatch(mods);
                Maps.Want(offeredMap);
            }
            catch (Exception e) { failed = e.Message; }
            if (failed != null)
            {
                yield return Run(GiveUp("Could not start the host's mods. " + failed));
                yield break;
            }
            Status = "Joining the match...";
            yield return null;
            AccessTools.Method(typeof(PhotonPoller), "ChangeState").Invoke(PhotonPoller.Instance,
                new[] { Enum.Parse(AccessTools.Inner(typeof(PhotonPoller), "ConnectState"), "RelayPending") });
            BoltNetwork.Connect(new UdpEndPoint(new UdpIPv4Address((uint)hostActor), 0));
            t = Time.realtimeSinceStartup;
            while (!BoltNetwork.isConnected && !Over(t, 20) && InRoom) yield return null;
            if (!BoltNetwork.isConnected)
            {
                yield return Run(GiveUp("The server did not let us in. It may be full."));
                yield break;
            }
            Status = "";
            Busy = false;
            Kit.Log.LogInfo("Joined with " + mods.Count + " mods, map " + Maps.NameOf(offeredMap));
        }

        internal static void Tick()
        {
            if (Hosting && lobby != CSteamID.Nil && Time.realtimeSinceStartup > nextInfo)
            {
                nextInfo = Time.realtimeSinceStartup + 5;
                LobbyInfo();
            }
        }
    }

    /// <summary>Finds servers through Steam: friends' first, then public ones.</summary>
    static class Servers
    {
        public class Entry
        {
            public CSteamID id;
            public string name, players, mods, map, mode;
            public bool friend;

            /// <summary>What the ping would be: both ways to the region, for the host and for you. -1 when unknown.</summary>
            public int ping = -1;
        }

        public static readonly List<Entry> List = new List<Entry>();
        public static string State = "";
        static float next;
        static CallResult<LobbyMatchList_t> found;
        static Callback<LobbyDataUpdate_t> data;
        static readonly HashSet<ulong> asked = new HashSet<ulong>();

        public static void Tick()
        {
            if (Time.realtimeSinceStartup > next) Refresh();
        }

        public static void Refresh()
        {
            next = Time.realtimeSinceStartup + 15;
            if (!Session.SteamReady)
            {
                next = Time.realtimeSinceStartup + 1;
                State = "Steam is not running, so servers can't be listed. Codes still work.";
                return;
            }
            State = "Looking for servers...";
            if (found == null)
            {
                found = CallResult<LobbyMatchList_t>.Create((r, fail) =>
                {
                    List.RemoveAll(x => !x.friend);
                    if (!fail)
                        for (int i = 0; i < r.m_nLobbiesMatching; i++) Add(SteamMatchmaking.GetLobbyByIndex(i), false);
                    State = "";
                });
                data = Callback<LobbyDataUpdate_t>.Create(r =>
                {
                    if (r.m_bSuccess != 0 && r.m_ulSteamIDLobby == r.m_ulSteamIDMember && asked.Contains(r.m_ulSteamIDLobby))
                        Add(new CSteamID(r.m_ulSteamIDLobby), true);
                });
            }
            SteamMatchmaking.AddRequestLobbyListStringFilter("santakit", Session.Protocol.ToString(), ELobbyComparison.k_ELobbyComparisonEqual);
            SteamMatchmaking.AddRequestLobbyListDistanceFilter(ELobbyDistanceFilter.k_ELobbyDistanceFilterWorldwide);
            SteamMatchmaking.AddRequestLobbyListResultCountFilter(50);
            found.Set(SteamMatchmaking.RequestLobbyList());
            List.RemoveAll(x => x.friend);
            asked.Clear();
            int n = SteamFriends.GetFriendCount(EFriendFlags.k_EFriendFlagImmediate);
            for (int i = 0; i < n; i++)
            {
                FriendGameInfo_t g;
                var f = SteamFriends.GetFriendByIndex(i, EFriendFlags.k_EFriendFlagImmediate);
                if (SteamFriends.GetFriendGamePlayed(f, out g) && g.m_steamIDLobby.IsValid() && g.m_gameID.AppID() == SteamUtils.GetAppID()
                    && asked.Add(g.m_steamIDLobby.m_SteamID))
                    SteamMatchmaking.RequestLobbyData(g.m_steamIDLobby);
            }
        }

        static void Add(CSteamID id, bool friend)
        {
            if (SteamMatchmaking.GetLobbyData(id, "santakit") != Session.Protocol.ToString() || Session.CleanCode(SteamMatchmaking.GetLobbyData(id, "code")) == null)
                return;
            Func<string, int, string> get = (k, max) => Kit.Plain(SteamMatchmaking.GetLobbyData(id, k), max);
            List.RemoveAll(x => x.id == id);
            var e = new Entry { id = id, friend = friend, name = get("name", 32), players = get("players", 3), mods = get("mods", 90),
                map = get("map", 40), mode = get("mode", 40) };
            if (e.name == "") e.name = "Santa server";
            int far, near = Link.PingTo(get("region", 8));
            if (near > 0 && int.TryParse(get("distance", 5), out far) && far > 0 && far < 2000) e.ping = near + far;
            if (friend) List.Insert(0, e);
            else List.Add(e);
        }
    }
}
