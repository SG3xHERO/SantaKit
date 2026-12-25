using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SantaKit
{
    /// <summary>What is inside the presents, and what lies on the ground.</summary>
    public static class Presents
    {
        static WeaponType[] original;
        static readonly FieldInfo pickups = AccessTools.Field(typeof(WeaponDropManager), "_itemPickups");
        static readonly MethodInfo drop = AccessTools.Method(typeof(WeaponDropManager), "DropWeaponAtRandomDropPoint");

        /// <summary>How many tickets each weapon gets in the draw. Mods may replace this, then call Configure.</summary>
        public static Func<Weapon, int> Chance = w => 1;

        public static List<PickupItemController> OnGround
        {
            get
            {
                return WeaponDropManager.Instance ? (List<PickupItemController>)pickups.GetValue(WeaponDropManager.Instance)
                    : new List<PickupItemController>();
            }
        }

        /// <summary>The modded weapon in a pickup, or null for one of the game's own.</summary>
        public static Weapon In(PickupItemController p)
        {
            return p && p.entity && p.entity.isAttached && p.state.Ammo >> 16 > 0 ? Weapons.Get(p.state.Ammo >> 16) : null;
        }

        public static string NameOf(PickupItemController p)
        {
            var w = In(p);
            return w != null ? w.Name : Weapons.GameName((int)p.WeaponType);
        }

        public static void Configure()
        {
            var m = WeaponDropManager.Instance;
            if (!m) return;
            if (original == null) original = m.WeaponDropOptions;
            if (!Session.Modded) return;
            var l = new List<WeaponType>();
            foreach (var w in original)
                if (!l.Contains(w)) l.Add(w);
            foreach (var w in Weapons.All)
                if (w.Drops)
                    for (int i = 0; i < Mathf.Clamp(Chance(w), 0, 20); i++)
                        l.Add((WeaponType)(Weapons.PickupBase + w.Index));
            m.WeaponDropOptions = l.ToArray();
            Rules.Apply();
        }

        internal static void Forget() { original = null; }

        /// <summary>Drop another present somewhere. Host only.</summary>
        public static void DropOne()
        {
            if (BoltNetwork.isServer && WeaponDropManager.Instance) drop.Invoke(WeaponDropManager.Instance, null);
        }

        /// <summary>Put a weapon on the ground. Host only.</summary>
        public static void Place(Weapon w, Vector3 at, int ammo = 0)
        {
            if (!BoltNetwork.isServer) return;
            var e = BoltNetwork.Instantiate(BoltPrefabs.SwordPickup);
            e.transform.position = at;
            var p = e.GetComponent<PickupItemController>();
            p.WeaponType = (WeaponType)Weapons.Slot;
            p.SetAmmo((w.Index << 16) | Mathf.Max(ammo > 0 ? ammo : w.Ammo, 1));
        }

        internal static void RemoveOf(SantaMod m)
        {
            if (BoltNetwork.isServer)
                foreach (var p in OnGround.ToArray())
                {
                    var w = In(p);
                    if (w != null && w.Mod == m) BoltNetwork.Destroy(p.gameObject);
                }
        }

        internal static bool Spawn(Vector3 at, int type, int ammo)
        {
            Weapon w = type == Weapons.Slot ? Weapons.Get(ammo >> 16) : type >= Weapons.PickupBase ? Weapons.Get(type - Weapons.PickupBase) : null;
            if (w == null) return type >= Weapons.Slot;
            Place(w, at, type == Weapons.Slot ? ammo & 0xffff : 0);
            return true;
        }

        internal static void Dress(PickupItemController p)
        {
            var w = In(p);
            if (w == null) return;
            var old = p.transform.Find("SantaKitPickup");
            if (old) return;
            p.WeaponType = (WeaponType)Weapons.Slot;
            foreach (var r in p.GetComponentsInChildren<Renderer>()) r.enabled = false;
            var g = Shapes.Group(p.transform, "SantaKitPickup", 0, w is Ride ? .3f : 1.6f, 0);
            var c = Weapons.ColorOf(w.Rarity);
            int k = (int)w.Rarity;
            Fx.Beacon(p.transform, k == 3 ? 2.2f : 1.5f, new[] { 5f, 8f, 12f, 20f } [k], c);
            Fx.Halo(p.transform, Vector3.up * .9f, k == 3 ? 6.5f : 4.5f, Palette.Alpha(c, .18f));
            var m = Shapes.Group(g, "Model");
            if (w is Ride) m.localScale = Vector3.one * .8f;
            else
            {
                m.localScale = Vector3.one * 1.15f;
                m.localPosition = new Vector3(0, 0, -.7f);
            }
            try { w.Build(m); }
            catch (Exception e) { Mods.Fault(w.Mod.Info, "model", e); }
        }
    }
}
