using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;

namespace SantaKit
{
    /// <summary>
    /// The game's own numbers, by name: how fast Santas run, how much a sword hurts and so on. Change them with SetRule, or with rules/*.json.
    /// They go back to normal when the mod is switched off.
    /// </summary>
    public static class Rules
    {
        // name, field in SantaCharacterController, smallest, largest
        static readonly string[,] santa = {
            { "health", "StartHitpoints", "1", "1000" }, { "moveSpeed", "MoveSpeed", "2", "40" }, { "jump", "JumpVelocity", "0", "60" },
            { "sprint", "SprintMoveMultiplier", "1", "4" }, { "stamina", "StartStamina", "1", "1000" },
            { "staminaDrain", "SprintingStaminaDrainedPerSecond", "0", "500" }, { "staminaRegen", "StaminaRegenPerSecond", "0", "500" },
            { "punchDamage", "PunchDamage", "0", "1000" }, { "punchDelay", "TimeBetweenFistAttacks", "0.1", "5" },
            { "swordDamage", "SwordDamage", "0", "1000" }, { "swordDelay", "TimeBetweenSwordAttacks", "0.1", "5" },
            { "swordMoveSpeed", "SwordMovementMultiplier", "0.1", "3" }, { "crossbowDelay", "TimeBetweenCrossbowAttacks", "0.1", "5" },
            { "crossbowMoveSpeed", "CrossbowMovementMultiplier", "0.1", "3" }, { "reindeerDamage", "ReindeerHornDamage", "0", "1000" },
            { "reindeerMoveSpeed", "ReindeerMovementMultiplier", "0.1", "5" }, { "reindeerSprint", "ReindeerSprintMultiplier", "1", "5" },
            { "reindeerStaminaDrain", "ReindeerStaminaDrain", "0", "500" } };

        static readonly string[,] other = { { "crossbowDamage", "0", "1000" }, { "crossbowSpeed", "20", "600" }, { "crossbowAmmo", "1", "999" },
            { "gravity", "-120", "-5" }, { "presentSeconds", "2", "120" } };

        class Change
        {
            public string name;
            public float value;
        }

        static readonly List<Change> changes = new List<Change>();
        static readonly Dictionary<string, float> normal = new Dictionary<string, float>();
        static float gravity = float.NaN, seconds = float.NaN;

        public static List<string> Names
        {
            get
            {
                var l = new List<string>();
                for (int i = 0; i < santa.GetLength(0); i++) l.Add(santa[i, 0]);
                for (int i = 0; i < other.GetLength(0); i++) l.Add(other[i, 0]);
                return l;
            }
        }

        internal static Action Set(string name, float value)
        {
            float min = float.NaN, max = 0;
            for (int i = 0; i < santa.GetLength(0); i++)
                if (santa[i, 0] == name)
                {
                    min = Net.ToNumber(santa[i, 2]);
                    max = Net.ToNumber(santa[i, 3]);
                }
            for (int i = 0; i < other.GetLength(0); i++)
                if (other[i, 0] == name)
                {
                    min = Net.ToNumber(other[i, 1]);
                    max = Net.ToNumber(other[i, 2]);
                }
            if (float.IsNaN(min)) throw new FormatException("there is no rule called \"" + name + "\". There are: " + string.Join(", ", Names.ToArray()));
            if (!(value >= min && value <= max)) throw new FormatException("\"" + name + "\" should be from " + min.ToString(Kit.Inv) + " to " + max.ToString(Kit.Inv));
            var c = new Change { name = name, value = value };
            changes.Add(c);
            Apply();
            return () =>
            {
                changes.Remove(c);
                Apply();
            };
        }

        static bool Get(string name, out float value)
        {
            value = 0;
            if (!Session.Modded) return false;
            var c = changes.FindLast(x => x.name == name);
            if (c != null) value = c.value;
            return c != null;
        }

        /// <summary>Everything that is different right now.</summary>
        internal static void Apply()
        {
            var p = PhysicsManager.Instance;
            if (p)
            {
                if (float.IsNaN(gravity)) gravity = p.Gravity;
                float v;
                p.Gravity = Get("gravity", out v) ? v : gravity;
            }
            if (!Session.InMatch) return;
            var w = WeaponDropManager.Instance;
            if (w)
            {
                float v;
                if (Get("presentSeconds", out v))
                {
                    if (float.IsNaN(seconds)) seconds = w.WaitBetweenDrops;
                    w.WaitBetweenDrops = v;
                }
                else if (!float.IsNaN(seconds))
                {
                    w.WaitBetweenDrops = seconds;
                    seconds = float.NaN;
                }
            }
            foreach (var c in CharacterTracker.Instance.GetAllLivingCharacters()) Apply(c);
        }

        internal static void Forget() { seconds = float.NaN; }

        static void Apply(SantaCharacterController c)
        {
            for (int i = 0; i < santa.GetLength(0); i++)
            {
                string n = santa[i, 0];
                var f = Field(santa[i, 1]);
                float v;
                if (!normal.ContainsKey(n)) normal[n] = Convert.ToSingle(f.GetValue(c));
                if (!Get(n, out v)) v = normal[n];
                f.SetValue(c, f.FieldType == typeof(int) ? (object)Mathf.RoundToInt(v) : v);
            }
        }

        static readonly Dictionary<string, FieldInfo> fields = new Dictionary<string, FieldInfo>();

        static FieldInfo Field(string n)
        {
            FieldInfo f;
            if (!fields.TryGetValue(n, out f)) fields[n] = f = AccessTools.Field(typeof(SantaCharacterController), n);
            return f;
        }

        [HarmonyPatch(typeof(SantaCharacterController), "Attached")]
        static class NewSanta
        {
            static void Prefix(SantaCharacterController __instance) { Apply(__instance); }
        }

        [HarmonyPatch(typeof(CrossbowProjectile), "Attached")]
        static class NewBolt
        {
            static void Postfix(CrossbowProjectile __instance)
            {
                float v;
                if (Get("crossbowDamage", out v)) __instance.Damage = Mathf.RoundToInt(v);
                if (Get("crossbowSpeed", out v)) __instance.FlySpeed = v;
            }
        }

        [HarmonyPatch(typeof(PickupItemController), "Attached")]
        static class NewPickup
        {
            static void Postfix(PickupItemController __instance)
            {
                float v;
                if (BoltNetwork.isServer && __instance.WeaponType == WeaponType.Crossbow && Get("crossbowAmmo", out v)) __instance.SetAmmo(Mathf.RoundToInt(v));
            }
        }
    }

    /// <summary>The player's own keys and mouse.</summary>
    public static class Controls
    {
        public static Setting Sensitivity, Invert, Forward, Back, Left, Right, Jump, Sprint, PickUp, PutDown;

        internal static void Init()
        {
            var s = Kit.Settings;
            Sensitivity = s.Slider("sensitivity", "Mouse speed", 1, .1f, 3, .05f);
            Invert = s.Toggle("invert", "Turn mouse up and down around", false);
            Forward = s.Hotkey("key.forward", "Forward", KeyCode.W);
            Back = s.Hotkey("key.back", "Back", KeyCode.S);
            Left = s.Hotkey("key.left", "Left", KeyCode.A);
            Right = s.Hotkey("key.right", "Right", KeyCode.D);
            Jump = s.Hotkey("key.jump", "Jump", KeyCode.Space);
            Sprint = s.Hotkey("key.sprint", "Sprint", KeyCode.LeftShift);
            PickUp = s.Hotkey("key.pickup", "Pick up", KeyCode.F);
            PutDown = s.Hotkey("key.putdown", "Put down", KeyCode.R);
        }

        public static Setting[] Keys { get { return new[] { Forward, Back, Left, Right, Jump, Sprint, PickUp, PutDown }; } }
        internal static bool Held(Setting s) { return s.Index > 0 && Input.GetKey(s.KeyCode); }
        internal static bool Down(Setting s) { return s.Index > 0 && Input.GetKeyDown(s.KeyCode); }
    }
}
