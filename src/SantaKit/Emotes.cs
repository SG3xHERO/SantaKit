using System;
using System.Collections.Generic;
using System.Threading;
using UnityEngine;

namespace SantaKit
{
    /// <summary>Where Santa's floating parts are. Hands and feet are in metres, turns in degrees.</summary>
    public struct EmotePose
    {
        Vector3? handLeft, handRight;
        public Vector3 Root, Turn, Body, BodyTurn, HeadTurn, FootLeft, FootRight;
        static readonly Vector3 restLeft = new Vector3(-1.1f, .4f, .4f), restRight = new Vector3(1.1f, .4f, .4f);
        public Vector3 HandLeft { get { return handLeft.HasValue ? handLeft.Value : restLeft; } set { handLeft = value; } }
        public Vector3 HandRight { get { return handRight.HasValue ? handRight.Value : restRight; } set { handRight = value; } }

        public static EmotePose Lerp(EmotePose a, EmotePose b, float t)
        {
            return new EmotePose { Root = Vector3.Lerp(a.Root, b.Root, t), Turn = Vector3.Lerp(a.Turn, b.Turn, t),
                Body = Vector3.Lerp(a.Body, b.Body, t), BodyTurn = Vector3.Lerp(a.BodyTurn, b.BodyTurn, t),
                HeadTurn = Vector3.Lerp(a.HeadTurn, b.HeadTurn, t), HandLeft = Vector3.Lerp(a.HandLeft, b.HandLeft, t),
                HandRight = Vector3.Lerp(a.HandRight, b.HandRight, t), FootLeft = Vector3.Lerp(a.FootLeft, b.FootLeft, t),
                FootRight = Vector3.Lerp(a.FootRight, b.FootRight, t) };
        }
    }

    /// <summary>A dance with music.</summary>
    public class Emote
    {
        public readonly string Id, Name;
        public readonly float Bpm;

        /// <summary>The pose at a number of beats since the start.</summary>
        public readonly Func<float, EmotePose> Pose;

        /// <summary>A 16-bit .wav. Without one, a tune is made up from TuneSeed.</summary>
        public string MusicFile;

        public int TuneSeed;
        public SantaMod Mod { get; internal set; }
        internal AudioClip clip;
        internal volatile float[] pcm;

        public Emote(string id, string name, float bpm, Func<float, EmotePose> pose)
        {
            Id = id;
            Name = name;
            Bpm = bpm;
            Pose = pose;
        }
    }

    /// <summary>Every emote from every running mod, playing them, and the wheel.</summary>
    public static class Emotes
    {
        public static readonly List<Emote> All = new List<Emote>();

        internal static void Add(Emote e)
        {
            if (Find(e.Id) != null) throw new Exception("there is already an emote called \"" + e.Id + "\"");
            All.Add(e);
            if (e.MusicFile == null)
            {
                var t = new Thread(() =>
                {
                    try { e.pcm = Compose(e.Bpm, e.TuneSeed != 0 ? e.TuneSeed : e.Id.Length * 7 + e.Id[0]); }
                    catch (Exception)
                    { }
                });
                t.IsBackground = true;
                t.Priority = System.Threading.ThreadPriority.BelowNormal;
                t.Start();
            }
        }

        internal static void Remove(Emote e)
        {
            if (Session.InMatch)
                foreach (var s in Santa.Living())
                    if (s.EmoteId == e.Id) Stop(s);
            All.Remove(e);
        }

        public static Emote Find(string id) { return All.Find(e => e.Id == id); }

        /// <summary>Make a Santa dance, for everyone to see. Null stops them. Players can only do this for themselves; the host also for bots.</summary>
        public static void Play(Santa s, Emote e)
        {
            if (!s || !s.Valid) return;
            if (Session.Modded) Net.Send("emote", s.Key, e == null ? "" : e.Id);
            else if (s.IsMine)
            {
                if (e == null) Stop(s);
                else Begin(s, e);
            }
        }

        internal static void Received(string[] v)
        {
            var s = Santa.FromKey(v[0]);
            if (!s) return;
            var e = Find(v[1]);
            if (e == null) Stop(s);
            else Begin(s, e);
        }

        static void Begin(Santa s, Emote e)
        {
            if (s.Weapon is Ride) return;
            Stop(s);
            s.EmoteId = e.Id;
            s.EmoteTime = 0;
            s.HoldVisible(false);
            if (!e.clip)
            {
                if (e.MusicFile != null)
                    try { e.clip = Wav.Load(e.MusicFile); }
                catch (Exception x) { Mods.Fault(e.Mod.Info, "music", x); }
                else if (e.pcm != null)
                {
                    e.clip = AudioClip.Create(e.Id, e.pcm.Length, 1, Rate, false);
                    e.clip.SetData(e.pcm, 0);
                }
            }
            if (!e.clip) return;
            var a = Shapes.Group(s.transform, "EmoteMusic").gameObject.AddComponent<AudioSource>();
            s.EmoteMusic = a;
            a.clip = e.clip;
            a.loop = true;
            a.spatialBlend = 1;
            a.rolloffMode = AudioRolloffMode.Linear;
            a.minDistance = 6;
            a.maxDistance = 45;
            a.volume = .4f * (GameSettingsManger.Instance ? GameSettingsManger.Instance.GetSoundVolume() : 1);
            a.Play();
        }

        internal static void Stop(Santa s)
        {
            if (s.EmoteId == null) return;
            s.EmoteId = null;
            s.HoldVisible(true);
            if (s.EmoteMusic) UnityEngine.Object.Destroy(s.EmoteMusic.gameObject);
            s.EmoteMusic = null;
        }

        internal static void Tick(Santa s, float dt)
        {
            if (!s.Emoting) return;
            var e = Find(s.EmoteId);
            if (e == null)
            {
                Stop(s);
                return;
            }
            float before = s.EmoteTime * e.Bpm / 60;
            s.EmoteTime += dt;
            int n = Mathf.FloorToInt(before);
            if (n != Mathf.FloorToInt(s.EmoteTime * e.Bpm / 60))
            {
                Fx.Pulse(s.transform.position + Vector3.up * 3.5f, Palette.Hue(n * .21f), 12, 1.1f, .42f);
                Fx.Spark(s.transform.position + Vector3.up * 2, 10, 9, .22f, .9f, i => Palette.Hue(n * .21f + i * .03f));
            }
            if (s.EmoteTime > .35f && (s.Speed > 3 || s.State.IsMoving || s.Weapon is Ride)) Stop(s);
        }

        static float Ease(float x) { return Mathf.SmoothStep(0, 1, Mathf.Clamp01(x)); }

        internal static void Apply(Santa s)
        {
            var e = Find(s.EmoteId);
            if (e == null) return;
            EmotePose p;
            try { p = e.Pose(s.EmoteTime * e.Bpm / 60); }
            catch (Exception x)
            {
                Mods.Fault(e.Mod.Info, "emote", x);
                Stop(s);
                return;
            }
            var u = s.Body.TiltRoot;
            var l = s.Legs;
            var body = u.Find("Body");
            var head = body.Find("Head");
            var hl = u.Find("HandL");
            var hr = u.Find("HandR");
            var fl = l.Find("FootL");
            var fr = l.Find("FootR");
            float w = Ease(s.EmoteTime / .22f);
            foreach (var x in new[] { u, l, body, head, hl, hr, fl, fr }) s.Remember(x);
            var q = Quaternion.Euler(0, p.Turn.y, 0) * Quaternion.Euler(p.Turn.x, 0, p.Turn.z);
            u.localPosition = Vector3.Lerp(u.localPosition, p.Root + q * new Vector3(0, .96f, 0), w);
            u.localRotation = Quaternion.Slerp(u.localRotation, q, w);
            l.localPosition = Vector3.Lerp(l.localPosition, p.Root + q * new Vector3(0, .55f, 0), w);
            l.localRotation = Quaternion.Slerp(l.localRotation, q, w);
            body.localPosition = Vector3.Lerp(body.localPosition, new Vector3(0, .06f, 0) + p.Body, w);
            body.localRotation = Quaternion.Slerp(body.localRotation, Quaternion.Euler(p.BodyTurn), w);
            head.localRotation = Quaternion.Slerp(head.localRotation, Quaternion.Euler(p.HeadTurn), w);
            hl.localPosition = Vector3.Lerp(hl.localPosition, p.HandLeft, w);
            hr.localPosition = Vector3.Lerp(hr.localPosition, p.HandRight, w);
            fl.localPosition += p.FootLeft * w;
            fr.localPosition += p.FootRight * w;
        }

        internal static void CameraInFront(Santa s, float k, float yaw)
        {
            var c = s.Body.PlayerCamera.transform;
            s.Remember(c);
            var pos = s.transform.position + s.transform.rotation * Quaternion.Euler(0, Mathf.Lerp(0, yaw, Ease(k)), 0) * new Vector3(0, 4.6f, -8.5f);
            var target = s.transform.position + Vector3.up * 2.4f;
            RaycastHit h;
            var d = pos - target;
            if (Physics.Raycast(target, d.normalized, out h, d.magnitude, Combat.Walls))
                pos = h.point - d.normalized * .4f;
            float w = Ease(k * 2);
            c.position = Vector3.Lerp(c.position, pos, w);
            c.rotation = Quaternion.Slerp(c.rotation, Quaternion.LookRotation(target - c.position), w);
        }

        // Hold the key, move the mouse, let go. The mouse wheel turns the page.
        internal static bool WheelOpen;

        static Vector2 aim;
        static int hot = -1, last, page;
        static float openedAt;
        const int PerPage = 8;

        internal static void Keys(Santa me)
        {
            if (!me || !me.Valid || Menu.Open || All.Count == 0)
            {
                WheelOpen = false;
                return;
            }
            var key = Kit.EmoteKey.KeyCode;
            if (Kit.EmoteKey.Pressed)
            {
                if (me.Emoting)
                {
                    Play(me, null);
                    return;
                }
                WheelOpen = true;
                aim = Vector2.zero;
                hot = -1;
                openedAt = Time.time;
            }
            if (WheelOpen)
            {
                int pages = (All.Count + PerPage - 1) / PerPage;
                float w = Input.GetAxis("Mouse ScrollWheel");
                if (w != 0) page += w < 0 ? 1 : -1;
                page = (page % pages + pages) % pages;
                aim = Vector2.ClampMagnitude(aim + new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y")), 3);
                if (aim.magnitude > .7f)
                    hot = Mathf.RoundToInt(Mathf.Repeat(Mathf.Atan2(aim.x, aim.y) * Mathf.Rad2Deg, 360) / 45) % 8;
                if (Input.GetKey(key)) return;
                WheelOpen = false;
                int pick = hot < 0 ? (Time.time - openedAt < .3f ? last : -1) : page * PerPage + hot;
                if (pick >= 0 && pick < All.Count)
                {
                    last = pick;
                    Play(me, All[pick]);
                }
            }
            else if (me.Emoting && me.EmoteTime > .3f && (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.S)
                || Input.GetKey(KeyCode.D) || Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0)))
                Play(me, null);
        }

        internal static void DrawWheel()
        {
            if (!WheelOpen) return;
            float u = Ui.U, R = u * 12;
            var c = new Vector2(Screen.width / 2f, Screen.height / 2f);
            for (int i = 0; i < PerPage; i++)
            {
                int n = page * PerPage + i;
                if (n >= All.Count) break;
                float a = i * Mathf.PI / 4, s = u * (i == hot ? 8.6f : 7.4f);
                var p = c + new Vector2(Mathf.Sin(a), -Mathf.Cos(a)) * R;
                var r = new Rect(p.x - s / 2, p.y - s / 2, s, s);
                Ui.Disc(r, i == hot ? Ui.Accent : new Color(.05f, .07f, .14f, .88f));
                Ui.Text(new Rect(r.x + s * .08f, r.y, s * .84f, s), All[n].Name, 1, Color.white, TextAnchor.MiddleCenter, true);
            }
            if (All.Count > PerPage)
                Ui.Text(new Rect(c.x - u * 10, c.y - u, u * 20, u * 2), "Scroll for more", .8f, Ui.Dim, TextAnchor.MiddleCenter);
        }

        // A small tune: kick, hat, snare, bass and melody over 16 beats. The same seed always gives the same tune.
        const int Rate = 22050;

        static float[] Compose(float bpm, int seed)
        {
            var r = new System.Random(seed * 977 + 5);
            double spb = 60.0 / bpm;
            int n = (int)(16 * spb * Rate);
            var o = new float[n];
            int[] scale = { 0, 3, 5, 7, 10, 12, 15, 17 };
            int[][] prog = { new[] { 0, -4, 3, -2 }, new[] { 0, 5, -4, -2 }, new[] { 0, 0, -5, -2 }, new[] { 0, -2, -4, -5 } };
            var pr = prog[Math.Abs(seed) % 4];
            double root = 110 * Math.Pow(2, ((Math.Abs(seed) * 5) % 7) / 12.0);
            Action<double, double, Func<double, double>> put = (at, len, f) =>
            {
                int s = (int)(at * spb * Rate), c = (int)(len * Rate);
                for (int i = 0; i < c; i++) o[(s + i) % n] += (float)f(i / (double)Rate);
            };
            for (int b = 0; b < 16; b++)
            {
                put(b, .28, t => Math.Sin(2 * Math.PI * (48 * t + 9 * (1 - Math.Exp(-t * 28)))) * Math.Exp(-t * 11) * .85);
                put(b + .5, .06, t => (r.NextDouble() * 2 - 1) * Math.Exp(-t * 70) * .22);
                if (b % 2 == 1)
                    put(b, .18, t => ((r.NextDouble() * 2 - 1) * .45 + Math.Sin(2 * Math.PI * 190 * t) * .3) * Math.Exp(-t * 20));
            }
            for (int i = 0; i < 32; i++)
            {
                double f = root * Math.Pow(2, pr[i / 8] / 12.0) * (i % 4 == 3 ? 2 : 1) * .5;
                if (i % 2 == 0 || r.NextDouble() < .6)
                    put(i * .5, spb * .45, t => ((f * t % 1 < .5 ? 1 : -1) * .5 + Math.Sin(2 * Math.PI * f * t)) * .22 * Math.Exp(-t * 4));
            }
            var tune = new int[16];
            for (int i = 0; i < 16; i++) tune[i] = r.NextDouble() < .72 ? r.Next(8) : -1;
            for (int i = 0; i < 64; i++)
            {
                int k = tune[i % 16];
                if (k < 0) continue;
                if (i >= 48 && i % 2 == 1) k = (k + 2) % 8;
                double f = root * 4 * Math.Pow(2, scale[k] / 12.0);
                put(i * .25, .2, t => (Math.Sin(2 * Math.PI * f * t) + .35 * Math.Sin(4 * Math.PI * f * t) + .2 * Math.Sign(Math.Sin(2 * Math.PI * f * t))) * .13 * Math.Exp(-t * 9));
            }
            for (int i = 0; i < n; i++) o[i] = (float)Math.Tanh(o[i] * .95);
            return o;
        }
    }
}
