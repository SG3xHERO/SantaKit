using System;
using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SantaKit
{
    /// <summary>How a Santa is drawn this frame. Never affects where they really are.</summary>
    public class PoseFrame
    {
        public float Lift;
        public Quaternion Turn = Quaternion.identity;
        public Vector3 Pivot = new Vector3(0, 2.2f, 0);
        public Quaternion? RideTurn;

        // Only used on a ride. Metres from the middle of the ride at ground level: x right, y up, z forward.
        /// <summary>Where the bottom of the body rests.</summary>
        public Vector3 Seat;
        public Vector3 HandLeft, HandRight;
        /// <summary>Under each foot.</summary>
        public Vector3 FootLeft, FootRight;
        /// <summary>In degrees. The head keeps looking ahead whatever the body does.</summary>
        public Vector3 BodyTurn, HeadTurn, FootLeftTurn, FootRightTurn;

        /// <summary>Sitting down with the legs out in front. This is what a ride gets if it doesn't set anything.</summary>
        public void Sit(float height)
        {
            Seat = new Vector3(0, height, 0);
            HandLeft = new Vector3(-.6f, height + .75f, .8f);
            HandRight = new Vector3(.6f, height + .75f, .8f);
            FootLeft = new Vector3(-.35f, height, .75f);
            FootRight = new Vector3(.35f, height, .75f);
            FootLeftTurn = new Vector3(-30, -8, 0);
            FootRightTurn = new Vector3(-30, 8, 0);
        }
    }

    /// <summary>One Santa: a player, a bot or a practice target. Sits next to the game's own SantaCharacterController (Body).</summary>
    public class Santa : MonoBehaviour
    {
        public SantaCharacterController Body;
        public ISantaState State { get { return Body.state; } }

        static readonly FieldInfo velocity = AccessTools.Field(typeof(SantaCharacterController), "_velocity"),
            stamina = AccessTools.Field(typeof(SantaCharacterController), "_stamina");

        internal static readonly FieldInfo LastAttack = AccessTools.Field(typeof(SantaCharacterController), "_lastAttackIDRendered");

        public static Santa Of(SantaCharacterController c)
        {
            if (!c) return null;
            var s = c.GetComponent<Santa>();
            if (!s)
            {
                s = c.gameObject.AddComponent<Santa>();
                s.Body = c;
                s.last = s.hostLast = c.transform.position;
                Cosmetics.SendSoon(1.2f);
            }
            return s;
        }

        /// <summary>Everyone who is alive right now.</summary>
        public static List<Santa> Living()
        {
            var l = new List<Santa>();
            if (CharacterTracker.Instance)
                foreach (var c in CharacterTracker.Instance.GetAllLivingCharacters())
                {
                    var s = Of(c);
                    if (s && s.Alive) l.Add(s);
                }
            return l;
        }

        /// <summary>This player's own Santa, or null while spectating.</summary>
        public static Santa Mine
        {
            get
            {
                var c = CharacterTracker.Instance ? CharacterTracker.Instance.GetSantaWithControl() : null;
                return c && !c.IsDetached() ? Of(c) : null;
            }
        }

        internal static Santa Find(string key)
        {
            foreach (var e in BoltNetwork.entities)
                if (e.isAttached && e.networkId.PackedValue.ToString() == key)
                {
                    var c = e.GetComponent<SantaCharacterController>();
                    return c ? Of(c) : null;
                }
            return null;
        }

        /// <summary>The Santa a message was about, or null.</summary>
        public static Santa FromKey(string key) { return CharacterTracker.Instance ? Find(key) : null; }

        /// <summary>Name for this Santa in messages.</summary>
        public string Key { get { return Body.entity.networkId.PackedValue.ToString(); } }

        public bool Valid { get { return Body && !Body.IsDetached() && Body.entity && Body.entity.isAttached; } }
        public bool Alive { get { return Valid && Body.IsAlive(); } }
        public bool IsMine { get { return Body.HasBeenUnderLocalControl(); } }

        /// <summary>Set by a mod that controls this Santa itself.</summary>
        public string BotName;

        public bool IsBot { get { return BotName != null; } }
        public Func<Vector3, Vector3> BotAim;
        public bool IsPractice;

        public string DisplayName
        {
            get
            {
                var n = Valid ? State.SteamUsername : null;
                return string.IsNullOrEmpty(n) ? "Santa" : Kit.Plain(n, 24);
            }
        }

        public Vector3 Velocity { get { return (Vector3)velocity.GetValue(Body); } set { velocity.SetValue(Body, value); } }
        public float Stamina { get { return (float)stamina.GetValue(Body); } set { stamina.SetValue(Body, value); } }

        /// <summary>Speed over the ground as seen on this PC.</summary>
        public float Speed { get; private set; }

        public Vector3 SeenVelocity { get; private set; }

        /// <summary>Speed as measured by the host.</summary>
        public Vector3 HostVelocity { get; private set; }

        /// <summary>Nobody can hurt them before this time (Time.time, host only).</summary>
        public float SafeUntil;

        /// <summary>The right mouse button is held. Host only. The game uses it for aiming the crossbow, and rides for tricks.</summary>
        public bool AltHeld { get; private set; }

        /// <summary>Already as good as dead (host only). Bots ignore them.</summary>
        public bool Doomed;

        readonly Dictionary<Type, object> notes = new Dictionary<Type, object>();

        /// <summary>A place for a mod to keep its own data about this Santa: s.Data&lt;MyData&gt;().</summary>
        public T Data<T>() where T : class, new ()
        {
            object o;
            if (!notes.TryGetValue(typeof(T), out o)) notes[typeof(T)] = o = new T();
            return (T)o;
        }

        // ---- weapon ----
        // The game sends a 4-bit weapon number and a 32-bit ammo number. Modded weapons all use number 15, and say which one they are in the top half of the ammo.
        public Weapon Weapon
        {
            get { return Valid && State.EquippedWeapon == Weapons.Slot ? Weapons.Get(State.CurrentWeaponAmmo >> 16) : null; }
        }

        public int Ammo
        {
            get { return State.CurrentWeaponAmmo & 0xffff; }
            set { State.CurrentWeaponAmmo = (State.CurrentWeaponAmmo & ~0xffff) | Mathf.Clamp(value, 0, 0xffff); }
        }

        /// <summary>Put a weapon in their hands. Host only.</summary>
        public void Equip(Weapon w)
        {
            if (!BoltNetwork.isServer || !Valid) return;
            if (w == null)
            {
                Unequip();
                return;
            }
            State.CurrentWeaponAmmo = (w.Index << 16) | Mathf.Max(w.Ammo, 1);
            State.EquippedWeapon = Weapons.Slot;
        }

        public void Unequip()
        {
            if (BoltNetwork.isServer && Valid) State.EquippedWeapon = 0;
        }

        internal static void DropWeaponsOf(SantaMod m)
        {
            if (!CharacterTracker.Instance) return;
            foreach (var s in Living())
            {
                if (s.Weapon != null && s.Weapon.Mod == m)
                {
                    if (BoltNetwork.isServer) s.Unequip();
                    s.Show(null, false);
                }
            }
            foreach (var w in Weapons.All.ToArray())
                if (w.Mod == m) Combat.StopAll(w);
            Presents.RemoveOf(m);
        }

        Weapon shown;
        bool first = true;
        internal bool Dirty;
        Transform hold, ride;
        public Transform WeaponModel { get; private set; }
        public float Recoil;

        /// <summary>Where shots come out, for effects.</summary>
        public Vector3 Muzzle { get { return Body.TiltRoot.TransformPoint(new Vector3(1.4f, 1.2f, 3.6f)); } }

        /// <summary>Which way the crosshair points, from the gun. Host only.</summary>
        public Vector3 Aim(out Vector3 from)
        {
            from = Body.TiltRoot.TransformPoint(new Vector3(.5f, .95f, 1.2f));
            if (BotAim != null) return BotAim(from);
            var c = Body.PlayerCamera.transform;
            var o = c.position + c.forward * 10;
            var far = Combat.WallAhead(o, c.forward, 250);
            Vector3 at;
            if (Combat.FirstHit(o, far, 1.25f, this, out at)) far = at;
            var d = far - from;
            if (Vector3.Dot(d, c.forward) < 1f) d = c.forward;
            return d.normalized;
        }

        void CheckWeapon()
        {
            var w = Weapon;
            if (w == shown && !first && !Dirty) return;
            bool same = w == shown && !first;
            Dirty = false;
            Show(w, same);
        }

        void Show(Weapon w, bool quiet)
        {
            if (shown != null) shown.PutAway(this);
            if (EmoteId != null && !first) Emotes.Stop(this);
            first = false;
            shown = w;
            if (WeaponModel) Destroy(WeaponModel.gameObject);
            if (hold) Destroy(hold.gameObject);
            WeaponModel = null;
            hold = null;
            ride = null;
            Recoil = 0;
            int id = Valid ? State.EquippedWeapon : 0;
            bool melee = w is MeleeWeapon, gun = w != null && !melee && !(w is Ride);
            Body.UpperAnimator.SetBool("HasSword", id == 1 || melee);
            Body.UpperAnimator.SetBool("HasCrossbow", id == 2 || gun);
            if (w == null) return;
            if (w is Ride)
            {
                ride = Shapes.Group(transform, "Ride");
                WeaponModel = ride;
            }
            else
            {
                hold = Shapes.Group(melee ? Hand() : Body.TiltRoot, "Held");
                if (melee) AlignToSword();
                else
                {
                    hold.localPosition = gunAt;
                    hold.localScale = Vector3.one * 1.3f;
                }
                WeaponModel = Shapes.Group(hold, "Weapon");
            }
            w.Build(WeaponModel);
            w.Equipped(this);
            if (IsMine && !quiet) Kit.Toast(w.Name, w.Hint, 3.5f);
        }

        static readonly Vector3 gunAt = new Vector3(1.4f, 1.05f, 1.2f);

        Transform Hand()
        {
            foreach (var m in Body.WeaponModels)
                if (m.WeaponType == WeaponType.Sword) return m.transform.parent;
            return Body.TiltRoot;
        }

        void AlignToSword()
        {
            foreach (var m in Body.WeaponModels)
                if (m.WeaponType == WeaponType.Sword)
                {
                    var b = m.GetComponent<MeshFilter>().sharedMesh.bounds;
                    var e = b.extents;
                    var ax = e.x >= e.y && e.x >= e.z ? Vector3.right : e.y >= e.z ? Vector3.up : Vector3.forward;
                    if (Vector3.Dot(b.center, ax) < 0) ax = -ax;
                    hold.localRotation = Quaternion.LookRotation(m.transform.parent.InverseTransformDirection(m.transform.TransformDirection(ax)));
                    hold.localPosition = Vector3.zero;
                }
        }

        // ---- looks ----
        internal Outfit outfit;
        internal int dressedFor;

        internal List<GameObject> worn;
        internal Material plainSkin;
        internal float trailWait;
        internal string EmoteId;
        internal float EmoteTime;
        internal AudioSource EmoteMusic;
        internal Santa lastBy;
        internal string lastHow;
        internal float lastAt;
        internal bool died;
        public bool Emoting { get { return EmoteId != null; } }
        Renderer[] painted;
        Material[][] before;
        Material paint;

        /// <summary>Cover the whole Santa in one material, or null to go back.</summary>
        public void Repaint(Material m)
        {
            if (painted != null)
            {
                for (int i = 0; i < painted.Length; i++)
                    if (painted[i]) painted[i].sharedMaterials = before[i];
                painted = null;
                before = null;
                paint = null;
            }
            if (m == null) return;
            paint = m;
            painted = GetComponentsInChildren<MeshRenderer>(true);
            before = new Material[painted.Length][];
            for (int i = 0; i < painted.Length; i++)
            {
                before[i] = painted[i].sharedMaterials;
                painted[i].sharedMaterial = m;
            }
        }

        public bool Repainted { get { return paint != null; } }

        // ---- drawing ----
        Transform legs;

        Vector3 last, seatCam;
        internal Transform Legs { get { return legs; } }

        void Start()
        {
            legs = Body.LegsRoot ? Body.LegsRoot : transform.Find("Legs");
            StartCoroutine(Unpose());
            if (IsMine)
            {
                Cosmetics.Wear(this, Cosmetics.Mine);
                Cosmetics.SendSoon(.3f);
                Display.ApplyCamera(Body.PlayerCamera);
            }
        }

        void Update()
        {
            if (!Valid) return;
            CheckWeapon();
            float dt = Time.deltaTime;
            if (dt <= 0) return;
            var d = (transform.position - last) / dt;
            last = transform.position;
            SeenVelocity = Vector3.Lerp(SeenVelocity, d.magnitude < 200 ? d : Vector3.zero, dt * 12);
            Speed = new Vector2(SeenVelocity.x, SeenVelocity.z).magnitude;
            if (hold && !(shown is MeleeWeapon))
            {
                Recoil = Mathf.MoveTowards(Recoil, 0, dt * (Recoil * 6 + .5f));
                hold.localPosition = gunAt - Vector3.forward * Recoil;
                hold.localEulerAngles = new Vector3(-Recoil * 25, 0, 0);
            }
            if (shown != null)
                try { shown.Held(this, WeaponModel, dt); }
            catch (Exception e) { Mods.Fault(shown.Mod.Info, "weapon", e); }
            Emotes.Tick(this, dt);
            Cosmetics.Tick(this, dt);
        }

        internal void HoldVisible(bool on)
        {
            if (hold) hold.gameObject.SetActive(on);
        }

        // The pose is put on just before drawing and taken off again right after, so the network never sees it.
        struct Old
        {
            public Transform t;
            public Vector3 p;
            public Quaternion r;
        }

        readonly List<Old> saved = new List<Old>();

        internal void Remember(Transform t)
        {
            foreach (var o in saved)
                if (o.t == t) return;
            saved.Add(new Old { t = t, p = t.localPosition, r = t.localRotation });
        }

        /// <summary>Change how this Santa is posed each frame, for example to spin them.</summary>
        public event Action<PoseFrame> Posing;

        void LateUpdate()
        {
            if (!Valid || saved.Count > 0 || !legs) return;
            var rideW = shown as Ride;
            if (rideW != null && IsMine)
            {
                var c = Body.PlayerCamera.transform;
                c.localPosition = Vector3.Lerp(seatCam == Vector3.zero ? c.localPosition : seatCam,
                    Body.ReindeerCameraPosition.localPosition + Vector3.up * rideW.SeatHeight * .5f, 1 - Mathf.Exp(-6 * Time.deltaTime));
                seatCam = c.localPosition;
            }
            else seatCam = Vector3.zero;
            if (IsMine && Menu.Mirror > 0) Emotes.CameraInFront(this, Menu.Mirror, Menu.MirrorYaw);
            else if (Emoting && IsMine) Emotes.CameraInFront(this, EmoteTime / .7f, 180);
            if (Emoting && rideW == null && Posing == null)
            {
                Emotes.Apply(this);
                return;
            }
            if (rideW == null && Posing == null) return;
            if (rideW != null && !ride) return;
            var f = new PoseFrame();
            if (rideW != null)
            {
                f.Sit(rideW.SeatHeight);
                rideW.Pose(this, f);
            }
            if (Posing != null) Posing(f);
            var u = Body.TiltRoot;
            if (rideW != null)
            {
                Seated(u, f);
                return;
            }
            Vector3 up0 = u.localPosition, lg0 = legs.localPosition;
            Quaternion ur = u.localRotation, lr = legs.localRotation;
            Remember(u);
            Remember(legs);
            var lift = Vector3.up * f.Lift;
            u.localPosition = f.Pivot + f.Turn * (up0 + lift - f.Pivot);
            u.localRotation = f.Turn * ur;
            legs.localPosition = f.Pivot + f.Turn * (lg0 + lift - f.Pivot);
            legs.localRotation = f.Turn * lr;
        }

        Quaternion tilt = Quaternion.identity;

        /// <summary>True while a ride's underside is on the ground, as seen on this PC.</summary>
        public bool RideOnGround { get; private set; }

        // How the ground below a ride slopes, or in the air the way it is flying.
        void Tilt()
        {
            var t = transform;
            RaycastHit h;
            var want = Quaternion.identity;
            var n = Vector3.zero;
            RideOnGround = false;
            for (int i = 0; i < 4; i++)
            {
                var p = t.position + (i < 2 ? t.forward * (i * 1.8f - .9f) : t.right * ((i - 2) * .8f - .4f));
                if (!Physics.Raycast(p + Vector3.up * 1.6f, Vector3.down, out h, 2.4f, Combat.Walls)) continue;
                n += h.normal;
                RideOnGround = true;
            }
            if (RideOnGround) want = Quaternion.FromToRotation(Vector3.up, t.InverseTransformDirection(n.normalized));
            else want = Quaternion.Euler(Mathf.Clamp(-Mathf.Atan2(SeenVelocity.y, Speed + 6) * Mathf.Rad2Deg * .5f, -30, 30), 0, 0);
            tilt = Quaternion.Slerp(tilt, want, 1 - Mathf.Exp(-(RideOnGround ? 16 : 5) * Time.deltaTime));
        }

        // The game would play its running animation in mid-air, so on a ride every part is placed by hand.
        void Seated(Transform u, PoseFrame f)
        {
            if (((Ride)shown).Tilts)
            {
                Tilt();
                if (f.RideTurn.HasValue) f.RideTurn = tilt * f.RideTurn.Value;
            }
            else tilt = Quaternion.identity;
            var at = tilt * (f.Pivot - f.Turn * f.Pivot);
            f.Turn = tilt * f.Turn;
            ride.localRotation = f.RideTurn.HasValue ? f.RideTurn.Value : f.Turn;
            ride.localPosition = at;
            float look = Mathf.DeltaAngle(0, u.localEulerAngles.x) * .5f;
            Place(u, at + f.Turn * Vector3.up * f.Lift, f.Turn);
            Place(legs, at + f.Turn * Vector3.up * f.Lift, f.Turn);
            var body = u.Find("Body");
            var turn = Quaternion.Euler(f.BodyTurn);
            float bump = Mathf.Sin(Time.time * 11) * .035f * Mathf.Clamp01(Speed / 10);
            Place(body, f.Seat + turn * new Vector3(0, .4f + bump, 0), turn);
            Place(body.Find("Head"), new Vector3(0, .92f, .1f), Quaternion.Inverse(turn) * Quaternion.Euler(f.HeadTurn + Vector3.right * look));
            Place(u.Find("HandL"), f.HandLeft, Quaternion.Euler(0, 76, 286));
            Place(u.Find("HandR"), f.HandRight, Quaternion.Euler(0, 268, 63));
            Foot(legs.Find("FootL"), f.FootLeft, Quaternion.Euler(f.FootLeftTurn));
            Foot(legs.Find("FootR"), f.FootRight, Quaternion.Euler(f.FootRightTurn));
        }

        void Foot(Transform t, Vector3 under, Quaternion turn) { Place(t, under + turn * Vector3.up * .4f, turn); }

        void Place(Transform t, Vector3 p, Quaternion r)
        {
            Remember(t);
            t.localPosition = p;
            t.localRotation = r;
        }

        IEnumerator Unpose()
        {
            var w = new WaitForEndOfFrame();
            while (true)
            {
                yield return w;
                foreach (var o in saved)
                    if (o.t)
                    {
                        o.t.localPosition = o.p;
                        o.t.localRotation = o.r;
                    }
                saved.Clear();
            }
        }

        // ---- movement: runs the same for the rider's own prediction and on the host ----
        /// <summary>Distance down to the ground below a point.</summary>
        public static bool GroundBelow(Vector3 p, out float height)
        {
            RaycastHit h;
            if (Physics.Raycast(p + Vector3.up * 10, Vector3.down, out h, 60, Combat.Walls))
            {
                height = p.y - h.point.y;
                return true;
            }
            height = 999;
            return false;
        }

        Vector3 stepFrom, roll;
        float jump;
        bool grounded;

        internal void BeforeMove()
        {
            stepFrom = transform.position;
            jump = Body.JumpVelocity;
            var r = Weapon as Ride;
            if (r != null) Body.JumpVelocity = r.JumpSpeed;
            float d;
            grounded = GroundBelow(stepFrom, out d) && d < .16f;
            roll = Vector3.zero;
            if (r == null || !r.Rolls) return;
            // Rolling speed travels in the sideways part of the velocity, which the game already sends and corrects.
            roll = Flat(Velocity);
            Velocity = Vector3.up * Velocity.y;
            OnWheels = Body;
        }

        /// <summary>The game takes steep ramps for walls. This one is on wheels and looks out for walls by itself.</summary>
        internal static SantaCharacterController OnWheels;

        static Vector3 Flat(Vector3 v) { return new Vector3(v.x, 0, v.z); }

        // Takes the game's own step back and does it again on wheels.
        void Roll(PlayerMoveCommand cmd)
        {
            const float Gravity = 39.8f;
            float dt = BoltNetwork.frameDeltaTime, vy = Velocity.y, ground, behind, below;
            var push = Flat(transform.position - stepFrom) / dt;
            if (push.magnitude > 60) return; // moved by something else
            bool pushing = push.magnitude > .5f, jumped = grounded && vy > 5;
            if (!grounded) roll = Vector3.MoveTowards(roll, pushing ? push : roll, 20 * dt);
            else if (pushing) roll = Vector3.Lerp(roll, push, 1 - Mathf.Exp(-(roll.magnitude > push.magnitude + 1 ? 2f : 5f) * dt));
            else roll *= Mathf.Exp(-.7f * dt);
            var dir = roll.normalized;
            float speed = roll.magnitude, slope = 0;
            if (grounded && speed > .3f && GroundBelow(stepFrom, out ground) && GroundBelow(stepFrom - dir * .6f, out behind))
                slope = Mathf.Clamp((behind - ground) / .6f, -2.5f, 2.5f);
            float cos = 1 / Mathf.Sqrt(1 + slope * slope), sin = slope * cos;
            if (grounded)
            {
                speed = Mathf.Max(0, speed - Gravity * .4f * sin * dt);
                roll = dir * speed;
            }
            var ahead = new Vector3(dir.x * cos, sin, dir.z * cos);
            for (int i = 0; i < 2 && speed > .1f; i++)
            {
                RaycastHit h;
                if (!Physics.Raycast(stepFrom + Vector3.up * (i * 2 + 1.1f), ahead, out h, speed * dt + 1, Combat.Walls) || h.normal.y > .35f)
                    continue;
                var n = Flat(h.normal).normalized;
                roll -= n * Mathf.Min(0, Vector3.Dot(roll, n));
            }
            var step = roll * (grounded ? cos : 1) * dt;
            var to = stepFrom + step;
            to.y = transform.position.y;
            if (grounded && !jumped && GroundBelow(new Vector3(to.x, stepFrom.y, to.z), out below))
            {
                // Follow the ground, unless it falls away faster than the board would.
                float free = speed * sin * dt - Gravity * dt * dt / 2;
                if (below + free > (speed * sin > 3 ? .06f : .3f))
                {
                    to.y = stepFrom.y + Mathf.Max(free, .2f - below);
                    vy = speed * sin;
                    roll *= cos;
                }
                else
                {
                    to.y = stepFrom.y - below;
                    vy = 0;
                }
            }
            else if (jumped && sin > 0)
            {
                vy += speed * sin * .7f;
                roll *= cos;
            }
            transform.position = to;
            Velocity = roll + Vector3.up * vy;
            cmd.Result.Position = transform.localPosition;
            cmd.Result.Velocity = Velocity;
        }

        internal void AfterMove(PlayerMoveCommand cmd, bool firstTime)
        {
            Body.JumpVelocity = jump;
            OnWheels = null;
            AltHeld = cmd.Input.Attack2Held;
            var r = Weapon as Ride;
            if (r == null) return;
            if (r.Rolls) Roll(cmd);
            var p = transform.position;
            float height;
            GroundBelow(p, out height);
            var flat = p - stepFrom;
            flat.y = 0;
            float dt = BoltNetwork.frameDeltaTime;
            var v = Velocity;
            // ramps throw you upwards
            if (grounded && !r.Rolls && flat.magnitude > .02f)
            {
                var dir = flat.normalized;
                float a, b;
                bool ok = GroundBelow(stepFrom, out a) & GroundBelow(stepFrom - dir * .8f, out b);
                float climb = ok ? (b - a) / .8f * (flat.magnitude / dt) : 0;
                bool jumped = v.y > 5f;
                if (climb > 3f && (jumped || height > .45f))
                {
                    v.y = Mathf.Min(jumped ? v.y + climb * .6f : Mathf.Min(climb * 1.5f, 32f), 42f);
                    Velocity = v;
                    cmd.Result.Velocity = v;
                }
            }
            r.Moved(this, cmd, firstTime, height);
        }

        // ---- host ----
        Vector3 hostLast;

        readonly Dictionary<Santa, float> rammed = new Dictionary<Santa, float>();

        /// <summary>Host only, every step.</summary>
        public event Action<float> HostTicking;

        // Where this Santa was over the last moments, one place for every step of the host.
        readonly Vector3[] trail = new Vector3[Combat.Longest + 1];
        int steps;

        internal Vector3 Before(int frames)
        {
            frames = Mathf.Min(frames, steps - 1);
            return frames <= 0 ? transform.position : trail[(steps - 1 - frames) % trail.Length];
        }

        internal void HostTick(float dt)
        {
            if (!Valid) return;
            trail[steps++ % trail.Length] = transform.position;
            Body.FallHeightToKillPlayer = Maps.KillHeight;
            if (!Alive) return;
            if (IsPractice) Fall(dt);
            if (HostTicking != null) HostTicking(dt);
            if (!Alive) return;
            HostVelocity = (transform.position - hostLast) / dt;
            hostLast = transform.position;
            var r = Weapon as Ride;
            if (r == null) return;
            float speed = new Vector2(HostVelocity.x, HostVelocity.z).magnitude;
            if (speed <= r.RamSpeed || speed > 200) return;
            foreach (var v in Living())
            {
                if (v == this) continue;
                var to = v.transform.position - transform.position;
                if (Mathf.Abs(to.y) > 3.8f) continue;
                to.y = 0;
                if (to.magnitude > r.RamReach || Vector3.Dot(to.normalized, HostVelocity.normalized) < .1f) continue;
                float until;
                if (rammed.TryGetValue(v, out until) && Time.time < until) continue;
                rammed[v] = Time.time + .9f;
                var dir = HostVelocity;
                dir.y = 0;
                dir.Normalize();
                Net.Send("ram", v.transform.position + Vector3.up * 2);
                if (Combat.Hurt(v, this, (int)(r.RamDamage * r.RamBonus(this)), dir, r))
                    Combat.Push(v, dir * speed * .8f + Vector3.up * 14f);
            }
        }

        void Fall(float dt)
        {
            var v = Velocity;
            float d;
            bool g = GroundBelow(transform.position, out d);
            if (g && d < .15f && v.y <= 0)
            {
                v = Vector3.zero;
                if (d < 0) transform.position -= Vector3.up * d;
            }
            else
            {
                v.y += PhysicsManager.Instance.Gravity * dt;
                var m = v * dt;
                if (g && m.y < 0) m.y = Mathf.Max(m.y, -d);
                transform.position += m;
                v.x *= .97f;
                v.z *= .97f;
            }
            Velocity = v;
        }

        /// <summary>Add a Santa that just stands there. Host only.</summary>
        public static Santa SpawnPractice(Vector3 at, Quaternion facing)
        {
            var e = BoltNetwork.Instantiate(BoltPrefabs.SantaCharacter, at, facing);
            var s = Of(e.GetComponent<SantaCharacterController>());
            s.IsPractice = true;
            s.State.SteamUsername = "Practice Santa";
            s.Body.PlayerCamera.gameObject.SetActive(false);
            return s;
        }

        void OnDestroy()
        {
            if (shown != null) shown.PutAway(this);
            if (EmoteMusic) Destroy(EmoteMusic.gameObject);
        }
    }
}
