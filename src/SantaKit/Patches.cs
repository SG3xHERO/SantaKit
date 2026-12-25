using System;
using System.Collections.Generic;
using System.Reflection;
using System.Reflection.Emit;
using HarmonyLib;
using UnityEngine;

namespace SantaKit
{
    // Every change SantaKit makes to the game's own code.
    static class Patches
    {
        static Santa Of(SantaCharacterController c) { return Santa.Of(c); }

        static Weapon Held(SantaCharacterController c)
        {
            var s = Santa.Of(c);
            return s ? s.Weapon : null;
        }

        // ---- weapons ----
        // The game only allows weapon numbers 0 to 8, although it sends 4 bits (0 to 15). SantaKit uses 15.
        [HarmonyPatch]
        static class AllowSlot15
        {
            static MethodBase TargetMethod() { return AccessTools.Method(AccessTools.TypeByName("SantaState"), "set_EquippedWeapon"); }

            static IEnumerable<CodeInstruction> Transpiler(IEnumerable<CodeInstruction> code)
            {
                int n = 0;
                foreach (var c in code)
                {
                    if (c.opcode == OpCodes.Ldc_I4_8)
                    {
                        n++;
                        yield return new CodeInstruction(OpCodes.Ldc_I4_S, (sbyte)15) { labels = c.labels };
                    }
                    else yield return c;
                }
                if (n != 1)
                    Kit.Log.LogError("The weapon number patch did not fit this version of the game (" + n + ")");
            }
        }

        [HarmonyPatch(typeof(SantaCharacterController), "OnEquippedWeaponChanged")]
        static class WeaponChanged
        {
            static void Postfix(SantaCharacterController __instance) { Of(__instance).Dirty = true; }
        }

        [HarmonyPatch(typeof(SantaCharacterController), "GetMoveMultiplier")]
        static class MoveSpeed
        {
            static void Postfix(SantaCharacterController __instance, ref float __result)
            {
                var w = Held(__instance);
                if (w != null) __result = w.MoveSpeed;
            }
        }

        [HarmonyPatch(typeof(SantaCharacterController), "getTimeBetweenCurrentWeaponAttacks")]
        static class AttackDelay
        {
            static void Postfix(SantaCharacterController __instance, ref float __result)
            {
                var w = Held(__instance);
                if (w != null) __result = w.Delay;
            }
        }

        [HarmonyPatch(typeof(SantaCharacterController), "ExecuteCommand")]
        static class Movement
        {
            static void Prefix(SantaCharacterController __instance, bool __1)
            {
                if (!__1) Of(__instance).BeforeMove();
            }

            static void Postfix(SantaCharacterController __instance, Bolt.Command __0, bool __1)
            {
                if (!__1 && __instance && !__instance.IsDetached())
                    Of(__instance).AfterMove((PlayerMoveCommand)__0, __0.IsFirstExecution);
            }
        }

        [HarmonyPatch(typeof(SantaCharacterController), "HandleEnvironmentCollision")]
        static class Wheels
        {
            static bool Prefix(SantaCharacterController __instance, Vector3 __0, ref Vector3 __result)
            {
                if (!Santa.OnWheels || Santa.OnWheels != __instance) return true;
                __result = __0;
                return false;
            }
        }

        [HarmonyPatch(typeof(SantaCharacterController), "ExecuteAttackCommands")]
        static class HostAttack
        {
            static void Prefix(SantaCharacterController __instance, out int __state) { __state = __instance.state.ExecutingAttackID; }

            static void Postfix(SantaCharacterController __instance, PlayerMoveCommand __0, int __state)
            {
                if (!BoltNetwork.isServer || __instance.state.ExecutingAttackID == __state) return;
                var s = Of(__instance);
                var w = s.Weapon;
                if (w == null) return;
                Combat.AsSeenBy(__instance, __0.ServerFrame);
                try { w.Attack(s); }
                catch (Exception e) { Mods.Fault(w.Mod.Info, "attack", e); }
                finally { Combat.AsNow(); }
            }
        }

        [HarmonyPatch(typeof(SantaCharacterController), "tryRenderAttackID")]
        static class ShowAttack
        {
            static bool Prefix(SantaCharacterController __instance, int __0, CharacterDirection __1)
            {
                var w = Held(__instance);
                if (w == null) return true;
                if ((int)Santa.LastAttack.GetValue(__instance) >= __0) return false;
                Santa.LastAttack.SetValue(__instance, __0);
                try { w.ShowAttack(Of(__instance), (int)__1); }
                catch (Exception e) { Mods.Fault(w.Mod.Info, "attack", e); }
                return false;
            }
        }

        [HarmonyPatch(typeof(WeaponDropManager), "SpawnPickup")]
        static class SpawnPickup
        {
            static bool Prefix(Vector3 __0, WeaponType __1, int __2) { return !Presents.Spawn(__0, (int)__1, __2); }
        }

        [HarmonyPatch(typeof(PickupItemController), "Update")]
        static class ShowPickup
        {
            static void Postfix(PickupItemController __instance) { Presents.Dress(__instance); }
        }

        // The game looks for a free landing spot forever once all of them have been used.
        [HarmonyPatch(typeof(WeaponDropManager), "DropWeaponAtRandomDropPoint")]
        static class ReuseSpots
        {
            static bool Prefix(List<WeaponDropPoint> ____dropPoints)
            {
                if (Modes.Current != null && !Modes.Current.Presents) return false;
                if (____dropPoints == null) return true;
                foreach (var p in ____dropPoints)
                    if (!p.HasDroppedHere) return true;
                foreach (var p in ____dropPoints) p.HasDroppedHere = false;
                return true;
            }
        }

        [HarmonyPatch(typeof(WeaponDropManager), "DropWeaponInCenterOfArena")]
        static class NoCentre
        {
            static bool Prefix() { return Modes.Current == null || Modes.Current.Presents; }
        }

        [HarmonyPatch(typeof(CrossbowProjectile), "Start")]
        static class ArrowRange
        {
            static void Postfix(CrossbowProjectile __instance)
            {
                __instance.DistanceFromCenterToDestroySelf = Mathf.Max(__instance.DistanceFromCenterToDestroySelf, 600);
            }
        }

        // ---- who hurt whom ----
        [HarmonyPatch(typeof(SantaCharacterController), "TryTakeDamageFromAttack")]
        static class Damage
        {
            static bool Prefix(SantaCharacterController __instance, SantaCharacterController __0, WeaponType __4, out int __state)
            {
                __state = 0;
                if (!BoltNetwork.isServer || __instance.IsDetached()) return true;
                if (Session.Modded && __0 && __0 != __instance && !__0.IsDetached()
                    && (Time.time < Of(__instance).SafeUntil || Score.Friends(Of(__instance), Of(__0))))
                    return false;
                __state = Mathf.Max(0, __instance.state.HitPoints);
                if (!__0 || __0 == __instance || __0.IsDetached()) return true;
                Of(__0).SafeUntil = 0; // no shooting from safety
                var v = Of(__instance);
                v.lastBy = Of(__0);
                v.lastAt = Time.time;
                v.lastHow = Combat.CauseName ?? (Combat.Cause != null ? Combat.Cause.Name : __4 == WeaponType.Crossbow ? "Crossbow"
                    : __4 == WeaponType.Reindeer ? "Reindeer" : Weapons.NameOf(Of(__0)));
                return true;
            }

            static void Postfix(SantaCharacterController __instance, SantaCharacterController __0, int __state)
            {
                if (__state <= 0) return;
                int now = __instance.IsDetached() ? 0 : Mathf.Max(0, __instance.state.HitPoints);
                if (now < __state)
                {
                    var v = Of(__instance);
                    var by = __0 ? Of(__0) : null;
                    if (Session.Modded && by && by != v && by.Valid && !by.IsBot && !by.IsPractice)
                        Net.Send("hit", by.Key, __state - now, v.Alive ? 0 : 1);
                    Mods.Each("hurt", m => m.OnHurt(v, by, __state - now, v.lastHow));
                }
            }
        }

        [HarmonyPatch(typeof(SantaCharacterController), "destroyThisAndCreateRagdoll")]
        static class Death
        {
            static void Prefix(SantaCharacterController __instance)
            {
                if (!BoltNetwork.isServer) return;
                var v = Of(__instance);
                if (!v || v.died) return;
                v.died = true;
                bool known = v.lastHow != null && Time.time - v.lastAt < 7;
                var by = known && v.lastBy ? v.lastBy : null;
                string how = known ? v.lastHow : v.transform.position.y < Maps.KillHeight + 3 ? "fell off" : "wiped out";
                if (Session.Modded)
                {
                    Score.Died(v, by, how);
                    Modes.Died(v, by, how);
                }
                Mods.Each("died", m => m.OnDied(v, by, how));
            }
        }

        // Bots and practice Santas have no player behind them to respawn or count.
        [HarmonyPatch(typeof(ServerCharacterManager), "OnPlayerKilled")]
        static class NoRespawn
        {
            static bool Prefix(SantaCharacterController __0)
            {
                var s = Of(__0);
                return !(s.IsPractice || s.IsBot);
            }
        }

        [HarmonyPatch(typeof(GameModeManager), "EntityDetached")]
        static class DoNotCount
        {
            static bool Prefix(BoltEntity __0)
            {
                var s = __0 ? __0.GetComponent<Santa>() : null;
                return (!s || !s.IsPractice) && !Modes.OwnEnding;
            }
        }

        [HarmonyPatch(typeof(GameModeManager), "IsRoundActive")]
        static class DevRound
        {
            static void Postfix(ref bool __result)
            {
                if (__result) Dev.Playing = false;
                else if (Dev.Playing) __result = true;
            }
        }

        // ---- messages ----
        [HarmonyPatch(typeof(NetworkCallbacks), "OnEvent", new Type[] { typeof(LogEvent) })]
        static class Message
        {
            static bool Prefix(LogEvent __0)
            {
                var s = __0.message;
                if (s == null || !s.StartsWith(Net.Prefix)) return true;
                if (Session.Modded) Net.Receive(s);
                return false;
            }
        }

        [HarmonyPatch]
        static class Filter
        {
            static MethodBase TargetMethod() { return AccessTools.Method(AccessTools.TypeByName("Bolt.EventDispatcher"), "Received"); }
            static bool Prefix(Bolt.Event __0) { return Net.Allowed(__0); }
        }

        // ---- menus ----
        [HarmonyPatch(typeof(EscMenu), "Show")]
        static class PauseMenu
        {
            static bool Prefix()
            {
                if (!Chat.JustClosed && !Chat.Open) Menu.Toggle();
                return false;
            }
        }

        [HarmonyPatch(typeof(DisconnectedPanel), "Show")]
        static class LostHost
        {
            static bool Prefix()
            {
                Session.Dropped();
                return false;
            }
        }

        [HarmonyPatch(typeof(SantaCharacterController), "PollKeys")]
        static class Keys
        {
            // What was pressed since the last step, before the game looks at its own fixed keys.
            static void Prefix(bool ____jump, bool ____pickupButtonDown, bool ____putDownButtonDown, float ____mouseDeltaX, float ____mouseDeltaY,
                out float[] __state)
            {
                __state = new[] { ____jump ? 1 : 0, ____pickupButtonDown ? 1 : 0, ____putDownButtonDown ? 1 : 0, ____mouseDeltaX, ____mouseDeltaY };
            }

            static void Postfix(float[] __state, ref bool ____forward, ref bool ____backward, ref bool ____left, ref bool ____right, ref bool ____jump,
                ref bool ____attack1Held, ref bool ____attack2Held, ref bool ____sprintKeyHeld, ref bool ____pickupButtonDown,
                ref bool ____putDownButtonDown, ref float ____mouseDeltaX, ref float ____mouseDeltaY)
            {
                if (!FocusManager.Instance || FocusManager.Instance.HasFocus())
                {
                    ____forward = Controls.Held(Controls.Forward);
                    ____backward = Controls.Held(Controls.Back);
                    ____left = Controls.Held(Controls.Left);
                    ____right = Controls.Held(Controls.Right);
                    ____sprintKeyHeld = Controls.Held(Controls.Sprint);
                    ____jump = __state[0] > 0 || Controls.Down(Controls.Jump);
                    ____pickupButtonDown = __state[1] > 0 || Controls.Down(Controls.PickUp);
                    ____putDownButtonDown = __state[2] > 0 || Controls.Down(Controls.PutDown);
                    ____mouseDeltaX = __state[3] + (____mouseDeltaX - __state[3]) * Controls.Sensitivity.Value;
                    ____mouseDeltaY = __state[4] + (____mouseDeltaY - __state[4]) * Controls.Sensitivity.Value * (Controls.Invert.On ? -1 : 1);
                }
                if (Emotes.WheelOpen || Menu.Open || Chat.Open || Dev.Active)
                {
                    ____mouseDeltaX = 0;
                    ____mouseDeltaY = 0;
                    ____attack1Held = false;
                    ____attack2Held = false;
                }
                if (Menu.Open || Chat.Open || Dev.Active)
                    ____forward = ____backward = ____left = ____right = ____jump = ____sprintKeyHeld = ____pickupButtonDown = ____putDownButtonDown = false;
                if (Dev.Active)
                {
                    ____attack1Held = Dev.Hold("attack");
                    ____attack2Held = Dev.Hold("trick");
                    ____forward = Dev.Hold("walk") || Dev.Hold("run");
                    ____sprintKeyHeld = Dev.Hold("run");
                    ____jump = Dev.Hold("jump");
                }
            }
        }

        static bool freed;

        [HarmonyPatch(typeof(FocusManager), "Update")]
        static class Mouse
        {
            static bool Prefix()
            {
                if (Dev.Active)
                {
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = !Dev.MouseHidden;
                    AudioListener.volume = 0;
                    return false;
                }
                if (Menu.Open)
                {
                    freed = true;
                    Cursor.lockState = CursorLockMode.None;
                    Cursor.visible = true;
                    return false;
                }
                if (freed)
                {
                    freed = false;
                    Cursor.lockState = CursorLockMode.Locked;
                    Cursor.visible = false;
                }
                return true;
            }
        }

        // ---- being a good guest ----
        // Problems in mods must not freeze the game, or be sent to the people who made it.
        [HarmonyPatch(typeof(ErrorManager), "HandleLog")]
        static class NoFreeze
        {
            static bool Prefix() { return false; }
        }

        [HarmonyPatch(typeof(ErrorManager), "sendExceptionDetailsToLoggly")]
        static class NoReports
        {
            static bool Prefix() { return false; }
        }

        // Modded matches count as another version, so nobody without SantaKit can end up in one.
        [HarmonyPatch(typeof(VersionNumberManager), "GetVersionString")]
        static class OwnVersion
        {
            static void Postfix(ref string __result)
            {
                if (Session.Modded) __result = "0.0.1.101";
            }
        }

        [HarmonyPatch(typeof(ExitGames.Client.Photon.LoadBalancing.LoadBalancingClient), "OpCreateRoom")]
        static class HiddenRoom
        {
            static void Prefix(ref string __0, ExitGames.Client.Photon.LoadBalancing.RoomOptions __1)
            {
                if (!Session.Hosting) return;
                __0 = Session.Code;
                __1.IsVisible = false;
                if (Session.Offline) __1.IsOpen = false;
            }
        }

        [HarmonyPatch(typeof(PhotonPoller), "OnEventAction")]
        static class Transfer
        {
            static void Postfix(ExitGames.Client.Photon.EventData __0)
            {
                if (__0.Code == Session.EventCode)
                    try { Session.OnMessage((int)__0.Parameters[254], __0.Parameters[245] as byte[]); }
                catch (Exception e) { Kit.Log.LogWarning("Ignored a bad message: " + e.Message); }
            }
        }
    }
}
