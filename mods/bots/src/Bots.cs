using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using UnityEngine;
using SantaKit;

// Computer players. The host gives each one a normal player command every step, so they follow the same rules as everyone else.
public class Bots : SantaMod
{
    public const int Max = 10;

    static readonly string[] names = { "BOT Kringle", "BOT Blitzen", "BOT Frosty", "BOT Nutcracker", "BOT Jingles", "BOT Krampus", "BOT Eggnog",
        "BOT Tinsel", "BOT Mistletoe", "BOT Yeti" };

    public static Setting Count, Skill;
    Setting fewer, more;
    float next;
    readonly float[] back = new float[Max];
    bool now;
    static readonly MethodInfo spawn = AccessTools.Method(typeof(ServerCharacterManager), "spawnSantaEntity");

    public override void OnEnable()
    {
        Count = Settings.Slider("count", "How many", 4, 0, Max);
        Skill = Settings.Choice("skill", "How good", 1, new[] { "Easy", "Normal", "Hard" });
        fewer = Settings.Hotkey("fewer", "One bot less", KeyCode.F2);
        more = Settings.Hotkey("more", "One bot more", KeyCode.F3);
        PatchAll();
    }

    public override void OnDisable()
    {
        if (Session.InMatch && BoltNetwork.isServer)
            foreach (var s in Santa.Living())
                if (s.IsBot) BoltNetwork.Destroy(s.gameObject);
    }

    public override void OnUpdate(float dt)
    {
        if (!BoltNetwork.isServer) return;
        int d = (more.Pressed ? 1 : 0) - (fewer.Pressed ? 1 : 0);
        if (d == 0) return;
        Count.Value += d;
        now = d > 0;
        next = 0;
        Kit.Toast(Count.Index == 0 ? "NO BOTS" : Count.Index + (Count.Index == 1 ? " BOT" : " BOTS"), Skill.Shown, 2);
    }

    public override void OnHostTick(float dt)
    {
        if (Time.time < next) return;
        next = Time.time + .35f;
        var g = GameModeManager.Instance;
        var here = new Dictionary<string, Santa>();
        foreach (var s in Santa.Living())
            if (s.IsBot) here[s.BotName] = s;
        // Bots join before a round, and while waiting for a second player. Pressing the key adds one at once.
        for (int i = 0; i < Max; i++)
        {
            Santa s;
            bool alive = here.TryGetValue(names[i], out s);
            if (i >= Count.Index)
            {
                if (alive) BoltNetwork.Destroy(s.gameObject);
            }
            else if (alive) back[i] = Time.time + 4;
            else if (g.IsWaitingForRoundToStart() || (g.IsRoundActive() && (now || (Modes.Current != null && Modes.Current.Respawns && Time.time > back[i]))))
            {
                back[i] = Time.time + 4;
                Modes.Expect(names[i]);
                Spawn(names[i], i);
                return;
            }
        }
        now = false;
    }

    static void Spawn(string name, int i)
    {
        var e = (BoltEntity)spawn.Invoke(ServerCharacterManager.Instance, null);
        var s = Santa.Of(e.GetComponent<SantaCharacterController>());
        s.Body.PlayerCamera.gameObject.SetActive(false);
        s.Body.FallHeightToKillPlayer = Maps.KillHeight;
        s.State.SteamUsername = name;
        s.BotName = name;
        var b = new Bot(s, i);
        s.BotAim = b.Aim;
        s.HostTicking += b.Tick;
        Cosmetics.Dress(s, Cosmetics.Random());
    }
}

[HarmonyPatch(typeof(SantaCharacterController), "TryTakeDamageFromAttack")]
static class BotsWaitForTheRound
{
    static bool Prefix(SantaCharacterController __instance, SantaCharacterController __0)
    {
        return !(BoltNetwork.isServer && __0 && __0 != __instance && Santa.Of(__0).IsBot && !GameModeManager.Instance.IsRoundActive());
    }
}

class Bot
{
    static readonly MethodInfo setFrame = AccessTools.PropertySetter(typeof(Bolt.Command), "ServerFrame");
    readonly Santa me;
    readonly PlayerMoveCommand cmd;
    readonly System.Random rnd;
    float yaw, think, stuckAt, detourUntil, attackUntil, nextAttack, jumpAt = -9, trickAt, pastUntil, emoteAt, strafeAt, strafe = 1, activeSince = -1;
    Vector3 detour, stuckPos, goal;
    Vector3? present;
    Santa foe;
    PickupItemController loot;
    Vector3? errand;
    readonly int number;

    public Bot(Santa s, int i)
    {
        me = s;
        number = i;
        rnd = new System.Random(i * 7919 + Environment.TickCount);
        cmd = (PlayerMoveCommand)Activator.CreateInstance(typeof(PlayerMoveCommand), true);
        AccessTools.Method(typeof(Bolt.Command), "InitNetworkStorage").Invoke(cmd, null);
        yaw = s.transform.eulerAngles.y;
        emoteAt = Time.time + 1 + R(4);
        stuckPos = s.transform.position;
        stuckAt = Time.time;
    }

    float R(float x) { return (float)rnd.NextDouble() * x; }
    static int Skill { get { return Bots.Skill.Index; } }
    static float By(float easy, float normal, float hard) { return Skill == 0 ? easy : Skill == 1 ? normal : hard; }
    static int Walls { get { return 1 << LayerMask.NameToLayer("Environment"); } }

    public Vector3 Aim(Vector3 from)
    {
        var t = foe && foe.Alive ? foe.transform.position + Vector3.up * 2 : from + me.transform.forward * 20;
        var w = me.Weapon as ProjectileWeapon;
        if (w != null)
        {
            float time = Mathf.Min((t - from).magnitude / w.Speed, 1);
            if (foe) t += foe.HostVelocity * time * Skill * .5f;
            t += Vector3.up * (w.Gravity * time * time / 2 - w.Upward * time);
        }
        return ((t - from).normalized + UnityEngine.Random.insideUnitSphere * By(.13f, .06f, .022f)).normalized;
    }

    // ---- finding the way ----
    bool Clear(Vector3 p, Vector3 d)
    {
        if (Physics.Raycast(p + Vector3.up * 2.4f, d, 3.4f, Walls)) return false;
        float a, b;
        if (!Santa.GroundBelow(p + d * 3.2f, out a) || a > 7 || !Santa.GroundBelow(p + d * 5.5f, out b) || b > 9)
            return false;
        return p.y - a > Maps.KillHeight + 3;
    }

    Vector3 Steer(Vector3 want)
    {
        want.y = 0;
        if (want.sqrMagnitude < .01f) return Vector3.zero;
        want.Normalize();
        var p = me.transform.position;
        foreach (var turn in new[] { 0f, 30, -30, 60, -60, 95, -95, 140, -140 })
        {
            var d = Quaternion.Euler(0, turn * strafe, 0) * want;
            if (Clear(p, d)) return d;
        }
        var middle = -p;
        middle.y = 0;
        return middle.normalized;
    }

    void Think()
    {
        var p = me.transform.position;
        foe = null;
        float near = 1e9f;
        foreach (var s in Santa.Living())
        {
            if (s == me || s.Doomed || Score.Friends(s, me)) continue;
            float d = (s.transform.position - p).magnitude * (1 + R(.25f));
            if (d < near)
            {
                near = d;
                foe = s;
            }
        }
        int slot = me.State.EquippedWeapon;
        loot = null;
        if (slot == 0 || (slot == 1 && near > 14))
        {
            float best = 60;
            foreach (var k in Presents.OnGround)
            {
                if (!k || Mathf.Abs(k.transform.position.y - p.y) > 9) continue;
                float d = (k.transform.position - p).magnitude;
                var w = Presents.In(k);
                if (w != null) d *= 1.15f - (int)w.Rarity * .15f;
                if (d < best)
                {
                    best = d;
                    loot = k;
                }
            }
            if (loot && near < 5 && best > 8) loot = null;
        }
        // With empty hands, stand where a present is about to land rather than box in the middle.
        present = null;
        if (slot == 0 && !loot && near > (Time.time - activeSince < 9 ? 3.2f : 6))
        {
            float best = 55;
            foreach (var x in UnityEngine.Object.FindObjectsOfType<DroppingPresentController>())
            {
                if (!x.entity || !x.entity.isAttached || x.state.HasLanded) continue;
                var t = x.state.TargetPosition;
                float d = (t - p).magnitude + Mathf.Repeat(t.x * 7.3f + t.z * 3.1f + number * 5, 17);
                if (Mathf.Abs(t.y - p.y) < 9 && d < best)
                {
                    best = d;
                    present = t;
                }
            }
        }
        errand = Modes.BotGoal(me);
        if (Time.time > strafeAt)
        {
            strafeAt = Time.time + .8f + R(1.6f);
            strafe = R(1) < .5f ? -1 : 1;
        }
    }

    // ---- one step ----
    bool attack, trick, jump, sprint, pick;

    Vector3 move, face;
    float pitch;

    public void Tick(float dt)
    {
        float t = Time.time;
        var p = me.transform.position;
        attack = trick = jump = sprint = pick = false;
        move = Vector3.zero;
        face = me.transform.forward;
        pitch = 0;
        if (!GameModeManager.Instance.IsRoundActive())
        {
            if (t > emoteAt && !me.Emoting && Emotes.All.Count > 0)
            {
                emoteAt = t + 6 + R(6);
                Emotes.Play(me, Emotes.All[rnd.Next(Emotes.All.Count)]);
            }
        }
        else
        {
            if (activeSince < 0) activeSince = t;
            if (me.Emoting) Emotes.Play(me, null);
            if (t > think)
            {
                think = t + By(.4f, .22f, .12f) + R(.08f);
                Think();
            }
            var far = errand.HasValue ? errand.Value - p : Vector3.zero;
            far.y = 0;
            // Somewhere to be: go there, and hit whoever is in the way.
            if (far.magnitude > 3 && !(foe && foe.Alive && (foe.transform.position - p).magnitude < 7))
            {
                move = face = Steer(far);
                sprint = far.magnitude > 9;
            }
            else if (loot)
            {
                var d = loot.transform.position - p;
                d.y = 0;
                move = face = Steer(d);
                sprint = d.magnitude > 8;
                pick = d.magnitude < 3.6f && (int)(t * 8) % 2 == 0;
            }
            else if (present.HasValue)
            {
                var d = present.Value - p;
                d.y = 0;
                if (d.magnitude > 3.5f)
                {
                    move = face = Steer(d);
                    sprint = d.magnitude > 10;
                }
                else if (foe) face = foe.transform.position - p;
            }
            else if (foe && foe.Alive) Fight(p, t);
            else move = Steer(new Vector3(-p.x, 0, -p.z));
            if (t - stuckAt > .75f)
            {
                if (move != Vector3.zero && (p - stuckPos).magnitude < 1 && !attack)
                {
                    detour = Quaternion.Euler(0, 90 + R(180), 0) * me.transform.forward;
                    detourUntil = t + .5f + R(.5f);
                    jump = true;
                }
                stuckAt = t;
                stuckPos = p;
            }
            if (t < detourUntil)
            {
                move = detour;
                if (!attack) face = detour;
            }
        }
        Send(dt);
    }

    void Fight(Vector3 p, float t)
    {
        var d = foe.transform.position - p;
        float up = d.y;
        d.y = 0;
        float dist = d.magnitude;
        face = d;
        pitch = -Mathf.Atan2(up, Mathf.Max(1, dist)) * Mathf.Rad2Deg;
        var w = me.Weapon;
        int slot = me.State.EquippedWeapon;
        if (w is Ride || slot == 4)
        {
            if (dist < 4 && t > pastUntil)
            {
                pastUntil = t + .7f + R(.6f);
                goal = me.transform.forward;
            }
            move = face = Steer(t < pastUntil ? goal : d);
            sprint = dist < 34;
            if (slot == 4) attack = sprint;
            else if (dist > 13 && t > trickAt)
            {
                trickAt = t + 4 + R(5);
                jump = true;
                jumpAt = t;
            }
            trick = t - jumpAt > .12f && t - jumpAt < .22f;
            return;
        }
        if (slot == 2 || (w != null && !(w is MeleeWeapon)))
        {
            float near = w != null ? w.BotNear : 9, far = w != null ? w.BotFar : 28;
            bool see = !Physics.Raycast(p + Vector3.up * 2.6f, (foe.transform.position - p).normalized, Mathf.Max(0, dist - 1.5f), Walls);
            var side = Vector3.Cross(Vector3.up, d.normalized) * strafe;
            move = Steer(dist > far ? d : dist < near ? -d + side * 2 : side + d.normalized * .15f);
            sprint = dist > far + 6;
            if (see && dist < far + 8 && t > nextAttack && Vector3.Angle(me.transform.forward, d) < 14)
            {
                attackUntil = t + (w != null && w.Delay < .2f ? .35f + R(.6f) : .08f);
                nextAttack = attackUntil + By(1.2f, .6f, .25f) + R(.5f);
            }
        }
        else
        {
            var m = w as MeleeWeapon;
            // Not close enough for mittens? Snowballs, if there are any.
            if (slot == 0 && dist > 7 && dist < 24) trick = (int)(t * 2 + number) % 3 == 0;
            float reach = m != null ? m.Reach - .4f : slot == 0 ? 3.3f : 5;
            move = Steer(dist > reach * .75f ? d : Vector3.Cross(Vector3.up, d) * strafe);
            sprint = dist > 9;
            if (dist < reach + .6f && t > nextAttack)
            {
                attackUntil = t + .08f;
                nextAttack = t + By(1, .55f, .3f) * (slot == 0 ? 2.2f : 1) + R(.4f);
            }
            if (dist < 7 && dist > 4 && R(1) < .004f) jump = true;
        }
        attack = t < attackUntil;
    }

    void Send(float dt)
    {
        face.y = 0;
        if (face.sqrMagnitude > .01f)
            yaw = Mathf.MoveTowardsAngle(yaw, Mathf.Atan2(face.x, face.z) * Mathf.Rad2Deg, dt * By(260, 420, 620));
        me.transform.localEulerAngles = new Vector3(0, yaw, 0);
        me.Body.CameraRoot.localEulerAngles = new Vector3(Mathf.Clamp(pitch, -50, 50), 0, 0);
        var l = Quaternion.Euler(0, -yaw, 0) * move;
        var i = cmd.Input;
        i.Forward = l.z > .38f;
        i.Back = l.z < -.38f;
        i.Right = l.x > .38f;
        i.Left = l.x < -.38f;
        i.MouseDeltaX = 0;
        i.MouseDeltaY = 0;
        i.Jump = jump;
        i.Attack1Held = attack;
        i.Attack2Held = trick;
        i.SprintKeyHeld = sprint;
        i.PickupButtonDown = pick;
        i.PutDownButtonDown = false;
        if (setFrame != null) setFrame.Invoke(cmd, new object[] { BoltNetwork.serverFrame });
        me.Body.ExecuteCommand(cmd, false);
    }
}
