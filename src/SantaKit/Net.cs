using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace SantaKit
{
    /// <summary>Small text messages between everyone in a match. Mods normally use Send and Listen on SantaMod.</summary>
    public static class Net
    {
        class Channel
        {
            public Action<string[]> handler;
            public bool players;
        }

        static readonly Dictionary<string, Channel> channels = new Dictionary<string, Channel>();
        internal const string Prefix = "SKIT|";
        const int MaxPlayerMessage = 110;

        internal static void Listen(string name, Action<string[]> h, bool players)
        {
            channels[name] = new Channel { handler = h, players = players };
        }

        internal static void Forget(string name) { channels.Remove(name); }

        internal static void Send(string channel, params object[] values)
        {
            if (!BoltNetwork.isRunning || !Session.Modded) return;
            var s = Prefix + channel;
            foreach (var o in values) s += "|" + Text(o);
            var e = LogEvent.Create(Bolt.GlobalTargets.Everyone, Bolt.ReliabilityModes.ReliableOrdered);
            e.message = s;
            e.Send();
        }

        // Questions to the host. They work without a living Santa, and the host knows for certain who asked.
        static readonly Dictionary<string, Action<string, string[]>> asks = new Dictionary<string, Action<string, string[]>>();

        internal static void ListenHost(string name, Action<string, string[]> h) { asks[name] = h; }
        internal static void ForgetHost(string name) { asks.Remove(name); }

        internal static void Ask(string channel, params object[] values)
        {
            if (!BoltNetwork.isRunning || !Session.Modded) return;
            var v = new string[values.Length];
            for (int i = 0; i < v.Length; i++) v[i] = Text(values[i]);
            if (BoltNetwork.isServer)
            {
                Answer("host", channel, v);
                return;
            }
            var e = LogEvent.Create(Bolt.GlobalTargets.OnlyServer, Bolt.ReliabilityModes.ReliableOrdered);
            e.message = Prefix + "?" + channel + "|" + string.Join("|", v);
            e.Send();
        }

        static void Answer(string from, string channel, string[] v)
        {
            Action<string, string[]> h;
            if (!asks.TryGetValue(channel, out h)) return;
            try { h(from, v); }
            catch (Exception e) { Kit.Log.LogWarning("Message " + channel + ": " + e.Message); }
        }

        static string Text(object o)
        {
            if (o is Vector3) return Vec((Vector3)o);
            if (o is float) return ((float)o).ToString("0.###", Kit.Inv);
            return Convert.ToString(o, CultureInfo.InvariantCulture).Replace('|', '/');
        }

        static string Vec(Vector3 v)
        {
            return v.x.ToString("0.###", Kit.Inv) + "," + v.y.ToString("0.###", Kit.Inv) + "," + v.z.ToString("0.###", Kit.Inv);
        }

        /// <summary>Read back a Vector3 that was sent.</summary>
        public static Vector3 ToVector(string s)
        {
            var p = s.Split(',');
            return new Vector3(ToNumber(p[0]), ToNumber(p[1]), ToNumber(p[2]));
        }

        public static float ToNumber(string s) { return float.Parse(s, Kit.Inv); }
        public static int ToWhole(string s) { return int.Parse(s, Kit.Inv); }

        internal static void Receive(string message)
        {
            var p = message.Split('|');
            if (p.Length < 2) return;
            Channel c;
            if (!channels.TryGetValue(p[1], out c)) return;
            var v = new string[p.Length - 2];
            Array.Copy(p, 2, v, 0, v.Length);
            try { c.handler(v); }
            catch (Exception e) { Kit.Log.LogWarning("Message " + p[1] + ": " + e.Message); }
        }

        // The host decides everything. A player may only speak for their own Santa, on channels that allow it, and not too often.
        static readonly Dictionary<BoltConnection, Vector2> rate = new Dictionary<BoltConnection, Vector2>();

        internal static int Refused;

        internal static void Reset()
        {
            rate.Clear();
            Refused = 0;
        }

        internal static bool Allowed(Bolt.Event ev)
        {
            if (!BoltNetwork.isServer) return true;
            var l = ev as LogEvent;
            if (l == null || l.message == null || !l.message.StartsWith(Prefix)) return true;
            if (!Permit(ev.RaisedBy, l.message))
            {
                Refused++;
                return false;
            }
            return true;
        }

        static bool Permit(BoltConnection from, string m)
        {
            if (from == null || m.Length > MaxPlayerMessage) return false;
            var p = m.Split('|');
            Vector2 v;
            rate.TryGetValue(from, out v);
            if (Time.time - v.y > 1) v = new Vector2(0, Time.time);
            if (++v.x > 12) return false;
            rate[from] = v;
            if (p.Length > 2 && p[1].StartsWith("?"))
            {
                var a = new string[p.Length - 2];
                Array.Copy(p, 2, a, 0, a.Length);
                Answer(Score.KeyOf(from), p[1].Substring(1), a);
                Refused--; // it has been dealt with, so nobody else gets to see it
                return false;
            }
            Channel c;
            if (p.Length < 3 || !channels.TryGetValue(p[1], out c) || !c.players) return false;
            var s = CharacterTracker.Instance ? CharacterTracker.Instance.GetCharacterWithConnection(from) : null;
            return s && s.entity && s.entity.isAttached && s.entity.networkId.PackedValue.ToString() == p[2];
        }
    }
}
