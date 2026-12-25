using System;
using System.Collections.Generic;
using UnityEngine;

namespace SantaKit
{
    /// <summary>Damage, pushes, blasts and projectiles. Only the host may call these; everyone sees the result.</summary>
    public static class Combat
    {
        class Shot
        {
            public int id;
            public ProjectileWeapon w;
            public Vector3 p, v;
            public float life;
            public Santa by;
            public HashSet<Santa> hit = new HashSet<Santa>();
        }

        class Wait
        {
            public float at;
            public int behind;
            public Action go;
        }

        static readonly List<Shot> shots = new List<Shot>();
        static readonly List<Wait> waits = new List<Wait>();
        static int nextShot = 1, nextAttack = 1000000;
        internal static Weapon Cause;
        internal static string CauseName;
        internal static int Walls { get { return 1 << LayerMask.NameToLayer("Environment"); } }

        internal static void Reset()
        {
            shots.Clear();
            waits.Clear();
            Flying.Clear();
        }

        /// <summary>Hurt somebody. Returns true when they are still alive, so you can push them.</summary>
        public static bool Hurt(Santa victim, Santa by, int damage, Vector3 direction, Weapon with, string cause = null)
        {
            if (!victim || !victim.Alive || !BoltNetwork.isServer) return false;
            if (!by || !by.Valid) by = victim;
            direction.y = 0;
            if (direction.sqrMagnitude < .01f) direction = victim.transform.forward;
            Cause = with;
            CauseName = cause;
            try
            {
                victim.Body.TryTakeDamageFromAttack(by.Body, damage, direction.normalized, nextAttack++, WeaponType.Sword,
                    victim.transform.position + Vector3.up * 2);
            }
            finally
            {
                Cause = null;
                CauseName = null;
            }
            return victim && victim.Alive;
        }

        /// <summary>Give health back, up to what they started with. Returns how much it helped.</summary>
        public static int Heal(Santa s, int amount)
        {
            if (!s || !s.Alive || !BoltNetwork.isServer) return 0;
            int was = s.State.HitPoints, now = Mathf.Clamp(was + amount, 1, s.Body.StartHitpoints);
            if (now > was) s.State.HitPoints = now;
            return Mathf.Max(0, now - was);
        }

        public static void Push(Santa s, Vector3 velocity)
        {
            if (!s || !s.Valid) return;
            s.transform.position += Vector3.up * .35f;
            s.Velocity = velocity;
        }

        /// <summary>Hurt and push everyone near a point. The thrower takes less.</summary>
        public static void Blast(Vector3 at, float radius, int damage, Santa by, float push, Weapon with, Santa except = null)
        {
            foreach (var v in Santa.Living())
            {
                if (v == except) continue;
                var to = v.transform.position + Vector3.up * 1.5f - at;
                if (to.magnitude > radius) continue;
                float k = 1 - .55f * to.magnitude / radius;
                if (v == by) k *= .4f;
                to.y = 0;
                to = to.sqrMagnitude < .01f ? UnityEngine.Random.onUnitSphere : to.normalized;
                to.y = 0;
                if (Hurt(v, by, (int)(damage * k), to, with)) Push(v, to * push * k + Vector3.up * push * .6f * k);
            }
        }

        // What a player sees is a moment old by the time their click reaches the host. While their attack is being decided, everyone else counts as
        // being where that player saw them. This many frames ago:
        static int behind;

        internal const int Longest = 24; // 0.4 seconds

        internal static void AsSeenBy(SantaCharacterController shooter, int frame)
        {
            behind = shooter.HasBeenUnderLocalControl() || shooter.entity.controller == null ? 0
                : Mathf.Clamp(BoltNetwork.serverFrame - frame, 0, Longest);
        }

        internal static void AsNow() { behind = 0; }

        /// <summary>Where somebody is, for whoever is attacking right now. Use it in Weapon.Attack to be fair to players far away.</summary>
        public static Vector3 PlaceOf(Santa s) { return behind == 0 ? s.transform.position : s.Before(behind); }

        /// <summary>Do something after a few seconds, if the match is still going.</summary>
        public static void Later(float seconds, Action go) { waits.Add(new Wait { at = Time.time + seconds, go = go, behind = behind }); }

        public static void Launch(ProjectileWeapon w, Santa by, Vector3 from, Vector3 velocity)
        {
            var s = new Shot { id = nextShot++, w = w, p = from, v = velocity, life = w.Life, by = by };
            shots.Add(s);
            Net.Send("shot", s.id, w.Index, from, velocity);
        }

        /// <summary>The point where something flying straight would hit a wall, or the end of its range.</summary>
        public static Vector3 WallAhead(Vector3 from, Vector3 direction, float range)
        {
            RaycastHit h;
            return Physics.Raycast(from, direction, out h, range, Walls) ? h.point : from + direction * range;
        }

        /// <summary>The first Santa between two points. size is how generous the hit is.</summary>
        public static Santa FirstHit(Vector3 a, Vector3 b, float size, Santa except, out Vector3 at)
        {
            Santa best = null;
            float bd = 1e9f;
            at = b;
            foreach (var v in Santa.Living())
            {
                if (v == except) continue;
                Vector3 q;
                if (Touches(a, b, v, size, out q) && (q - a).sqrMagnitude < bd)
                {
                    bd = (q - a).sqrMagnitude;
                    best = v;
                    at = q;
                }
            }
            return best;
        }

        // A Santa counts as an upright capsule.
        static bool Touches(Vector3 a, Vector3 b, Santa s, float r, out Vector3 at)
        {
            var c = PlaceOf(s);
            var n = b - a;
            at = a;
            int steps = Mathf.Clamp(Mathf.CeilToInt(n.magnitude / .4f), 1, 600);
            for (int i = 0; i <= steps; i++)
            {
                var q = a + n * (i / (float)steps);
                float y = Mathf.Clamp(q.y, c.y + .6f, c.y + 3.9f);
                if ((new Vector3(c.x, y, c.z) - q).sqrMagnitude < r * r)
                {
                    at = q;
                    return true;
                }
            }
            return false;
        }

        internal static bool Move(ProjectileWeapon w, ref Vector3 p, ref Vector3 v, float dt)
        {
            v.y -= w.Gravity * dt;
            var d = v * dt;
            RaycastHit h;
            if (d.sqrMagnitude > 0 && Physics.Raycast(p, d.normalized, out h, d.magnitude + .3f, Walls))
            {
                p = h.point + h.normal * .35f;
                if (w.Bounces) v = Vector3.Reflect(v, h.normal) * (1 - w.BounceLoss);
                return true;
            }
            p += d;
            return false;
        }

        internal static void HostTick(float dt)
        {
            for (int i = waits.Count - 1; i >= 0; i--)
                if (Time.time >= waits[i].at)
                {
                    var a = waits[i].go;
                    behind = waits[i].behind;
                    waits.RemoveAt(i);
                    Safe(a);
                    behind = 0;
                }
            for (int i = shots.Count - 1; i >= 0; i--)
            {
                var s = shots[i];
                var a = s.p;
                s.life -= dt;
                bool wall = Move(s.w, ref s.p, ref s.v, dt);
                Vector3 at;
                var v = FirstHit(a, s.p, s.w.HitSize, s.by, out at);
                if (v && s.hit.Contains(v)) v = null;
                if (s.w.Bounces)
                {
                    if (v)
                    {
                        s.hit.Add(v);
                        var vel = s.v;
                        Safe(() => s.w.Hit(s.by, v, at, vel));
                        s.v = -s.v * .4f;
                    }
                    if (s.life < 0)
                    {
                        shots.RemoveAt(i);
                        Net.Send("end", s.id, 0, s.p);
                    }
                    continue;
                }
                if (!v && !wall && s.life > 0) continue;
                shots.RemoveAt(i);
                var p = v ? at : s.p;
                Net.Send("end", s.id, 1, p);
                Safe(() => s.w.Hit(s.by, v, p, s.v));
            }
        }

        static void Safe(Action a)
        {
            try { a(); }
            catch (Exception e) { Kit.Log.LogError("Combat: " + e); }
        }

        internal static void StopAll(Weapon w)
        {
            shots.RemoveAll(s => s.w == w);
            Flying.Remove(w);
        }
    }

    // What everyone sees of the projectiles. Moves by the same rules as on the host.
    static class Flying
    {
        class Seen
        {
            public int id;
            public ProjectileWeapon w;
            public Transform t;
            public Vector3 v;
            public float life;
        }

        static readonly List<Seen> all = new List<Seen>();
        public static int Count { get { return all.Count; } }

        public static void Clear()
        {
            foreach (var s in all)
                if (s.t) UnityEngine.Object.Destroy(s.t.gameObject);
            all.Clear();
        }

        public static void Remove(Weapon w)
        {
            for (int i = all.Count - 1; i >= 0; i--)
                if (all[i].w == w)
                {
                    if (all[i].t) UnityEngine.Object.Destroy(all[i].t.gameObject);
                    all.RemoveAt(i);
                }
        }

        public static void Start(int id, int index, Vector3 p, Vector3 v)
        {
            var w = Weapons.Get(index) as ProjectileWeapon;
            if (w == null) return;
            var t = new GameObject("Shot").transform;
            t.position = p;
            if (v.sqrMagnitude > .01f) t.rotation = Quaternion.LookRotation(v);
            all.Add(new Seen { id = id, w = w, t = t, v = v, life = w.Life + 1 });
            w.BuildShot(t);
            w.ShowTrail(t);
            w.ShowLaunch(p, v);
        }

        public static void End(int id, bool hit, Vector3 at)
        {
            for (int i = all.Count - 1; i >= 0; i--)
                if (all[i].id == id)
                {
                    var s = all[i];
                    all.RemoveAt(i);
                    if (s.t) UnityEngine.Object.Destroy(s.t.gameObject);
                    if (hit) s.w.ShowHit(at);
                }
        }

        public static void Tick(float dt)
        {
            for (int i = all.Count - 1; i >= 0; i--)
            {
                var s = all[i];
                s.life -= dt;
                if (s.life < 0 || !s.t)
                {
                    if (s.t) UnityEngine.Object.Destroy(s.t.gameObject);
                    all.RemoveAt(i);
                    continue;
                }
                var p = s.t.position;
                Combat.Move(s.w, ref p, ref s.v, dt);
                s.t.position = p;
                if (s.v.sqrMagnitude > .1f) s.t.rotation = Quaternion.LookRotation(s.v);
                s.w.ShowFlight(s.t, s.v, dt);
            }
        }
    }
}
