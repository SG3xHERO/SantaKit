using System;
using System.Collections.Generic;
using UnityEngine;

namespace SantaKit
{
    public enum Rarity { Common, Rare, Epic, Legendary }

    /// <summary>
    /// Something a Santa can pick up. Inherit from MeleeWeapon, GunWeapon, ProjectileWeapon or Ride rather than from this, unless you need something new.
    /// There is no limit on how many weapons can exist.
    /// </summary>
    public abstract class Weapon
    {
        /// <summary>Unique, for example "candy-cannon". Mods with one weapon use the mod's id.</summary>
        public string Id;

        public string Name;
        public string Hint = "";
        public Rarity Rarity = Rarity.Common;
        public SantaMod Mod { get; internal set; }

        /// <summary>Seconds between attacks.</summary>
        public float Delay = .5f;

        /// <summary>Walking speed while holding it. 1 is normal.</summary>
        public float MoveSpeed = 1;

        /// <summary>Shots per pickup. 0 means it never runs out.</summary>
        public int Ammo;

        /// <summary>False keeps it out of the presents.</summary>
        public bool Drops = true;

        /// <summary>How close and how far a bot likes to be when using it.</summary>
        public float BotNear = 9, BotFar = 28;

        internal int Index;

        /// <summary>Build the model. Things held in the hand point along +z with the grip at zero. Rides stand on y = 0.</summary>
        public abstract void Build(Transform parent);

        /// <summary>The holder attacked. Runs on the host only.</summary>
        public virtual void Attack(Santa s) { }

        /// <summary>Show the attack: animation, sound, recoil. Runs for everyone.</summary>
        public virtual void ShowAttack(Santa s, int direction) { }

        /// <summary>Picked up or put away. Runs for everyone.</summary>
        public virtual void Equipped(Santa s) { }

        public virtual void PutAway(Santa s) { }

        /// <summary>Every frame while held. Runs for everyone.</summary>
        public virtual void Held(Santa s, Transform model, float dt) { }

        protected static void UseShot(Santa s)
        {
            s.Ammo--;
            if (s.Ammo <= 0) s.Unequip();
        }

        protected static void Swing(Santa s, int direction, float pitch)
        {
            s.Body.UpperAnimator.Play(direction == 3 ? "StrikeLeft_Sword" : direction == 2 ? "StrikeRight_Sword" : "StrikeForward_Sword", 0, 0f);
            AudioManager.Instance.PlayClipAtTransform(AudioLibrary.Instance.SwordSwing, s.transform, 0f, false, pitch);
        }
    }

    /// <summary>Hits everyone in front of you.</summary>
    public abstract class MeleeWeapon : Weapon
    {
        public int Damage = 50;
        public float Reach = 5, Angle = 50, Push = 8, Lift = 6, SwingPitch = 1.2f;

        /// <summary>Seconds between the click and the hit.</summary>
        public float WindUp = .16f;

        public override void Attack(Santa s)
        {
            Combat.Later(WindUp, () =>
            {
                if (!s || !s.Alive || s.Weapon != this) return;
                foreach (var v in Santa.Living())
                {
                    if (v == s || Score.Friends(v, s)) continue;
                    var to = Combat.PlaceOf(v) - s.transform.position;
                    if (Mathf.Abs(to.y) > 3.5f) continue;
                    to.y = 0;
                    if (to.magnitude > Reach || Vector3.Angle(to, s.transform.forward) > Angle) continue;
                    if (Combat.Hurt(v, s, Damage, to, this)) Combat.Push(v, to.normalized * Push + Vector3.up * Lift);
                }
                Swung(s);
            });
        }

        /// <summary>After the hit, on the host. Add extra effects here.</summary>
        protected virtual void Swung(Santa s) { }

        public override void ShowAttack(Santa s, int direction) { Swing(s, direction, SwingPitch); }
    }

    /// <summary>Hits instantly where you aim.</summary>
    public abstract class GunWeapon : Weapon
    {
        public int Damage = 20;
        public float Range = 220, Spread = .01f, Recoil = .3f;
        public Color Tracer = Palette.Gold;
        public string Sound = "pop";
        public bool Shake = true;

        public override void Attack(Santa s)
        {
            Vector3 from;
            var dir = s.Aim(out from);
            dir = (dir + UnityEngine.Random.insideUnitSphere * Spread).normalized;
            var end = Combat.WallAhead(from, dir, Range);
            Vector3 at;
            var v = Combat.FirstHit(from, end, 1.15f, s, out at);
            if (v)
            {
                end = at;
                Combat.Hurt(v, s, Damage, dir, this);
            }
            Net.Send("beam", s.Key, Index, end);
            UseShot(s);
        }

        public override void ShowAttack(Santa s, int direction)
        {
            s.Recoil = Recoil;
            if (Recoil > .2f) s.Body.UpperAnimator.Play("Fire_Crossbow", 0, 0f);
        }

        /// <summary>Draw the shot. Runs for everyone.</summary>
        public virtual void ShowShot(Santa s, Vector3 end)
        {
            var a = s.Muzzle;
            Fx.Muzzle(a, (end - a).normalized, Color.Lerp(Tracer, Palette.Gold, .4f), 1f);
            Fx.Spark(end, 8, 9, .14f, .4f, i => Palette.Gold);
            Fx.Beam(a, end, .09f, .09f, Palette.Alpha(Tracer, .7f));
            Fx.Flash(a, .8f, .06f, new Color(1f, .8f, .3f, .6f));
            Fx.Burst(end, 3, 6, .16f, .4f, i => i % 2 == 0 ? Tracer : Palette.White);
            Fx.Play(Sound, a, .55f);
        }
    }

    /// <summary>Fires something that flies, falls, bounces or explodes.</summary>
    public abstract class ProjectileWeapon : Weapon
    {
        public float Speed = 55, Gravity = 0, Upward = 0, Life = 5, HitSize = 1.8f, Recoil = .9f;

        /// <summary>Damage to whoever it hits, and to those near the blast. Radius 0 means no blast.</summary>
        public int Damage = 60, BlastDamage = 80;

        public float BlastRadius = 7, BlastPush = 30;

        /// <summary>Kick the shooter backwards.</summary>
        public float Kick = 0;

        /// <summary>Bounces off walls and people until its time is up, instead of stopping.</summary>
        public bool Bounces;

        public float BounceLoss = .28f;
        public Color Trail = Palette.Gold;
        public string Sound = "boom";

        /// <summary>Build what flies through the air, pointing along +z.</summary>
        public abstract void BuildShot(Transform parent);

        public override void Attack(Santa s)
        {
            Vector3 from;
            var d = s.Aim(out from);
            Combat.Launch(this, s, from + d * 2, d * Speed + Vector3.up * Upward);
            if (Kick > 0) Combat.Push(s, -s.transform.forward * Kick + Vector3.up * Kick * .8f);
            UseShot(s);
        }

        public override void ShowAttack(Santa s, int direction)
        {
            s.Recoil = Recoil;
            s.Body.UpperAnimator.Play("Fire_Crossbow", 0, 0f);
        }

        /// <summary>It hit somebody (victim) or something (victim is null). Host only.</summary>
        public virtual void Hit(Santa by, Santa victim, Vector3 at, Vector3 velocity)
        {
            if (victim) Combat.Hurt(victim, by, Damage, velocity, this);
            if (BlastRadius > 0) Combat.Blast(at, BlastRadius, BlastDamage, by, BlastPush, this);
        }

        public virtual void ShowLaunch(Vector3 at, Vector3 velocity)
        {
            Fx.Play(Sound, at, .7f);
            Fx.Muzzle(at, velocity.normalized, Color.Lerp(Trail, Palette.Orange, .5f), 2.2f);
        }

        public virtual void ShowTrail(Transform shot) { Fx.Trail(shot, Vector3.zero, .9f, .4f, Palette.Alpha(Trail, .7f), Trail); }
        public virtual void ShowFlight(Transform shot, Vector3 velocity, float dt) { }
        public virtual void ShowHit(Vector3 at) { Fx.Boom(at, Mathf.Max(1.5f, BlastRadius * .85f), false); }
    }

    /// <summary>Something to ride. Speed plus contact hurts people.</summary>
    public abstract class Ride : Weapon
    {
        public float JumpSpeed = 18, RamDamage = 50, RamSpeed = 12, RamReach = 2.9f;

        /// <summary>How high the Santa sits.</summary>
        public float SeatHeight = 1;

        /// <summary>Moves on wheels: picks up speed, keeps rolling, goes faster downhill and leaves a ramp the way it points.</summary>
        public bool Rolls;

        /// <summary>Tilts with the ground below it. Only for show.</summary>
        public bool Tilts = true;

        /// <summary>Multiplies ram damage, for example after a trick. Host only.</summary>
        public virtual float RamBonus(Santa s) { return 1; }

        /// <summary>Place, lean or spin the rider. They sit at SeatHeight unless you say otherwise. Runs for everyone.</summary>
        public virtual void Pose(Santa s, PoseFrame p) { }

        /// <summary>After each movement step, on the host and for the rider. height is the distance to the ground.</summary>
        public virtual void Moved(Santa s, PlayerMoveCommand cmd, bool first, float height) { }
    }

    /// <summary>Every weapon from every running mod.</summary>
    public static class Weapons
    {
        public const int Slot = 15, PickupBase = 100;
        public static readonly List<Weapon> All = new List<Weapon>();
        static readonly Dictionary<int, Weapon> byIndex = new Dictionary<int, Weapon>();

        // The number sent over the network comes from the id, so host and players agree without having to compare lists.
        internal static void Add(Weapon w)
        {
            if (string.IsNullOrEmpty(w.Id)) w.Id = w.Mod.Info.Id;
            if (string.IsNullOrEmpty(w.Name)) w.Name = w.Id;
            uint h = 2166136261;
            foreach (char c in w.Id) h = unchecked((h ^ c) * 16777619);
            w.Index = (int)((h ^ (h >> 15)) & 0x7fff);
            if (w.Index == 0) w.Index = 1;
            Weapon o;
            if (byIndex.TryGetValue(w.Index, out o))
                throw new Exception("the weapon id \"" + w.Id + "\" clashes with \"" + o.Id + "\". Pick another id");
            if (w.Delay < .02f) w.Delay = .02f;
            byIndex[w.Index] = w;
            All.Add(w);
            All.Sort((a, b) => string.CompareOrdinal(a.Id, b.Id));
            Presents.Configure();
        }

        internal static void Remove(Weapon w)
        {
            All.Remove(w);
            byIndex.Remove(w.Index);
            Presents.Configure();
        }

        public static Weapon Get(int index)
        {
            Weapon w;
            return byIndex.TryGetValue(index, out w) ? w : null;
        }

        public static Weapon Find(string id) { return All.Find(w => w.Id == id); }
        static readonly Color[] colors = { new Color(.78f, .86f, 1f), new Color(.3f, .7f, 1f), new Color(.78f, .4f, 1f), new Color(1f, .76f, .2f) };
        public static Color ColorOf(Rarity r) { return colors[(int)r]; }

        /// <summary>Name of whatever is in the slot, the game's own weapons included.</summary>
        public static string NameOf(Santa s)
        {
            var w = s.Weapon;
            return w != null ? w.Name : GameName(s.Valid ? s.State.EquippedWeapon : 0);
        }

        public static string GameName(int id)
        {
            return id == 1 ? "Sword" : id == 2 ? "Crossbow" : id == 3 ? "Rifle" : id == 4 ? "Reindeer" : "Bare mittens";
        }
    }
}
