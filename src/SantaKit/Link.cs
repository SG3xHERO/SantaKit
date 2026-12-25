using System;
using System.Collections;
using System.Collections.Generic;
using System.Net;
using System.Threading;
using ExitGames.Client.Photon;
using ExitGames.Client.Photon.LoadBalancing;
using HarmonyLib;
using UnityEngine;

namespace SantaKit
{
    /// <summary>
    /// The connection itself. The game always meets on servers in the United States, however far away everyone is, and everything two players say to
    /// each other goes through there. SantaKit meets on the servers closest to the host instead.
    /// </summary>
    public static class Link
    {
        // The place in this list is part of a join code. Only ever add to the end.
        static readonly string[] codes = { "eu", "us", "usw", "cae", "asia", "jp", "au", "sa", "in", "ru", "rue", "kr", "za", "tr", "uae", "ussc", "hk" };

        static readonly string[] names = { "Europe", "US East", "US West", "Canada", "Singapore", "Japan", "Australia", "Brazil", "India", "Russia West",
            "Russia East", "Korea", "South Africa", "Turkey", "Dubai", "US South", "Hong Kong" };

        static readonly Dictionary<string, int> pings = new Dictionary<string, int>();
        static bool measuring, measured;
        public static Setting Region { get; private set; }

        /// <summary>Where the next match meets, or null for the game's own choice.</summary>
        internal static string Want;

        internal static void Init()
        {
            var l = new List<string> { "Nearest to me" };
            l.AddRange(names);
            Region = Kit.Settings.Choice("region", "Server region", 0, l.ToArray(), "Where your matches meet when you host. Pick one between you and far-away friends");
        }

        public static string NameOf(string region)
        {
            int i = Array.IndexOf(codes, region);
            return i < 0 ? "" : names[i];
        }

        /// <summary>Milliseconds to a region and back, or -1.</summary>
        public static int PingTo(string region)
        {
            int p;
            return region != null && pings.TryGetValue(region, out p) ? p : -1;
        }

        /// <summary>The region this player would host in.</summary>
        public static string Mine
        {
            get
            {
                if (Region.Index > 0) return codes[Region.Index - 1];
                string best = null;
                foreach (var p in pings)
                    if (p.Value >= 0 && (best == null || p.Value < pings[best])) best = p.Key;
                if (best != null) return best;
                best = Kit.Settings["lastregion"];
                return Array.IndexOf(codes, best) >= 0 ? best : "us";
            }
        }

        internal static int Number(string region) { return Mathf.Max(0, Array.IndexOf(codes, region)); }
        internal static string FromNumber(int n) { return n >= 0 && n < codes.Length ? codes[n] : null; }

        /// <summary>Milliseconds to the host and back. 0 for the host.</summary>
        public static int Ping
        {
            get
            {
                if (!BoltNetwork.isRunning || BoltNetwork.isServer || BoltNetwork.server == null) return 0;
                return Mathf.RoundToInt(BoltNetwork.server.PingNetwork * 1000);
            }
        }

        class Try
        {
            public string region, host, ip;
            public PhotonPing ping;
            public float sent;
            public int best = -1, left = 3;
        }

        /// <summary>Asks how far away every region is. Takes about two seconds, and only happens once.</summary>
        internal static IEnumerator Measure()
        {
            if (measured) yield break;
            if (measuring)
            {
                while (measuring) yield return null;
                yield break;
            }
            measuring = true;
            var c = new LoadBalancingClient(ConnectionProtocol.Udp) { AppId = BoltRuntimeSettings.instance.photonAppId, AppVersion = "1.0" };
            float t = Time.realtimeSinceStartup;
            bool asked = false;
            c.ConnectToNameServer();
            while (c.AvailableRegions == null && Time.realtimeSinceStartup - t < 6)
            {
                c.Service();
                if (!asked && c.State == ClientState.ConnectedToNameServer) asked = c.OpGetRegions();
                yield return null;
            }
            var all = new List<Try>();
            if (c.AvailableRegions != null)
                for (int i = 0; i < c.AvailableRegions.Length; i++)
                    if (Array.IndexOf(codes, c.AvailableRegions[i]) >= 0)
                        all.Add(new Try { region = c.AvailableRegions[i], host = Host(c.AvailableRegionsServers[i]) });
            c.Disconnect();
            foreach (var x in all)
            {
                var y = x;
                ThreadPool.QueueUserWorkItem(o =>
                {
                    try { y.ip = Dns.GetHostAddresses(y.host)[0].ToString(); }
                    catch { y.left = 0; }
                });
            }
            t = Time.realtimeSinceStartup;
            while (all.Count > 0 && Time.realtimeSinceStartup - t < 4)
            {
                bool busy = false;
                foreach (var x in all) busy |= Step(x);
                if (!busy) break;
                yield return null;
            }
            foreach (var x in all)
            {
                if (x.ping != null) x.ping.Dispose();
                if (x.best >= 0) pings[x.region] = x.best;
            }
            measuring = false;
            measured = pings.Count > 0;
            if (!measured)
            {
                Kit.Log.LogInfo("Could not measure the regions, using " + NameOf(Mine));
                yield break;
            }
            string near = null;
            foreach (var p in pings)
                if (near == null || p.Value < pings[near]) near = p.Key;
            if (Kit.Settings["lastregion"] != near) Kit.Settings["lastregion"] = near;
            Kit.Log.LogInfo("Nearest region: " + NameOf(near) + ", " + pings[near] + " ms. The game's own: " + PingTo("us") + " ms");
        }

        // One step of pinging one region. False when it is finished.
        static bool Step(Try x)
        {
            if (x.ping != null)
            {
                float took = Time.realtimeSinceStartup - x.sent;
                bool done;
                try { done = x.ping.Done(); }
                catch { done = true; took = 9; }
                if (!done && took < .9f) return true;
                if (done && took < .9f)
                {
                    int ms = Mathf.Max(1, Mathf.RoundToInt(took * 1000));
                    if (x.best < 0 || ms < x.best) x.best = ms;
                }
                x.ping.Dispose();
                x.ping = null;
                x.left--;
            }
            if (x.left <= 0) return false;
            if (x.ip == null) return true;
            try
            {
                x.ping = new PingMono();
                x.sent = Time.realtimeSinceStartup;
                x.ping.StartPing(x.ip);
            }
            catch { x.left = 0; }
            return x.left > 0;
        }

        static string Host(string address)
        {
            int i = address.IndexOf("://", StringComparison.Ordinal);
            if (i >= 0) address = address.Substring(i + 3);
            i = address.IndexOf(':');
            return i > 0 ? address.Substring(0, i) : address;
        }

        [HarmonyPatch(typeof(LoadBalancingClient), "ConnectToRegionMaster")]
        static class Where
        {
            static void Prefix(ref string __0)
            {
                if (Session.Modded && Want != null) __0 = Want;
            }
        }

        // The game sends 20 updates a second and waits 6 frames, sometimes 9, before showing them. This is 30 a second, and 4 frames.
        [HarmonyPatch(typeof(BoltRuntimeSettings), "GetConfigCopy")]
        static class Timing
        {
            static void Postfix(BoltConfig __result)
            {
                if (!Session.Modded || __result == null) return;
                __result.clientSendRate = __result.serverSendRate = 2;
                __result.clientDejitterDelay = __result.serverDejitterDelay = 4;
                __result.clientDejitterDelayMin = __result.serverDejitterDelayMin = 2;
                __result.clientDejitterDelayMax = __result.serverDejitterDelayMax = 8;
                __result.useNetworkSimulation = false;
            }
        }

        // The game lets go of one packet a frame, so with many players they queue up on the host.
        [HarmonyPatch(typeof(PhotonPoller), "PollOut")]
        static class SendEverything
        {
            static void Postfix(LoadBalancingClient ____lbClient)
            {
                if (____lbClient == null) return;
                for (int i = 0; i < 20 && ____lbClient.loadBalancingPeer.SendOutgoingCommands(); i++) { }
            }
        }
    }
}
