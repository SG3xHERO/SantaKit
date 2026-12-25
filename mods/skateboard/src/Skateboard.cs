using System;
using System.Collections.Generic;
using UnityEngine;
using SantaKit;
using P = SantaKit.Palette;
using S = SantaKit.Shapes;

public class SkateboardMod : SantaMod
{
    public static Setting Lean;

    public override void OnEnable()
    {
        Lean = Settings.Toggle("lean", "Lean into turns", true);
        Add(new Skateboard());
        Listen("trick", v =>
        {
            var s = Santa.FromKey(v[0]);
            if (s && !s.IsMine) s.Data<Tricks>().Begin(Net.ToWhole(v[1]));
        });
        Listen("landed", v =>
        {
            var s = Santa.FromKey(v[0]);
            if (!s) return;
            if (s.IsMine) Kit.Toast(v[1], v[2], 2.2f);
            var p = s.transform.position;
            Fx.Burst(p, 10, 8, .3f, .8f, i => i % 2 == 0 ? P.White : P.Ice);
            Fx.Play("land", p, .9f);
        });
    }
}

// Kept for every Santa on a board.
class Tricks
{
    public const float Time_ = .72f;
    public int Shown;
    public float StartedAt = -9;
    public bool Spinning { get { return Time.time - StartedAt < Time_; } }

    public void Begin(int trick)
    {
        Shown = trick;
        StartedAt = Time.time;
    }

    public float Turned { get { return Mathf.SmoothStep(0, 1, (Time.time - StartedAt) / Time_) * 360; } }

    // Leaning and kicking, only for show.
    public float Lean, Kick;

    public Vector3 Was;

    // Host only.
    public int Doing, Points, Combo;

    public float DoingSince, BoostUntil, Puff;
    public string Names = "";
}

class Skateboard : Ride
{
    static readonly string[] names = { "", "BACKFLIP", "FRONTFLIP", "360 KICKFLIP", "360 KICKFLIP" };

    public Skateboard()
    {
        Id = "skateboard";
        Name = "Skateboard";
        Hint = "SPACE, then RIGHT CLICK: backflip   (+S frontflip, +A/D 360)";
        Rarity = Rarity.Rare;
        MoveSpeed = 1.5f;
        JumpSpeed = 23;
        RamDamage = 35;
        RamSpeed = 14;
        SeatHeight = .45f;
        Rolls = true;
    }

    public override void Build(Transform t)
    {
        S.Box(t, 0, .36f, 0, .95f, .1f, 2.3f, P.Black);
        S.Box(t, 0, .3f, 0, .97f, .06f, 2.3f, P.Red);
        S.Box(t, 0, .45f, 1.35f, .95f, .1f, .6f, P.Black, -22);
        S.Box(t, 0, .45f, -1.35f, .95f, .1f, .6f, P.Black, 22);
        for (int z = -1; z <= 1; z += 2)
        {
            S.Box(t, 0, .22f, .8f * z, .7f, .1f, .16f, P.Grey);
            for (int x = -1; x <= 1; x += 2) S.Cylinder(t, .4f * x, .14f, .8f * z, .28f, .18f, P.White, 0, 0, 90);
        }
        S.Box(t, 0, .42f, 0, .5f, .02f, .5f, P.Green);
    }

    public override void Equipped(Santa s)
    {
        var t = s.WeaponModel;
        Fx.Trail(t, new Vector3(-.4f, .12f, -1.2f), .22f, .55f, new Color(0, .9f, 1, .8f), new Color(1, .1f, .9f));
        Fx.Trail(t, new Vector3(.4f, .12f, -1.2f), .22f, .55f, new Color(1, .2f, .8f, .8f), new Color(.2f, .3f, 1));
    }

    public override float RamBonus(Santa s) { return Time.time < s.Data<Tricks>().BoostUntil ? 2 : 1; }

    public override void Held(Santa s, Transform model, float dt)
    {
        var k = s.Data<Tricks>();
        if (s.Speed > 6 && UnityEngine.Random.value < .3f)
            Fx.Jet(s.transform.position + Vector3.up * .1f - s.transform.forward * 1.2f, -s.transform.forward * 7 + Vector3.up * 3, 1, .1f, .4f,
                P.Ice);
        // Lean into the turn: towards wherever the board is being pulled.
        float pull = Vector3.Dot((s.SeenVelocity - k.Was) / Mathf.Max(dt, .001f), s.transform.right);
        k.Was = s.SeenVelocity;
        k.Lean = Mathf.Lerp(k.Lean, Mathf.Clamp(-pull * .45f, -28, 28), 1 - Mathf.Exp(-7 * dt));
        k.Kick = s.State.IsMoving && s.RideOnGround && s.Speed > 2 && !s.State.IsSprinting && !k.Spinning ? k.Kick + dt / 1.5f : 0;
        if (k.Spinning && Time.time > k.Puff)
        {
            k.Puff = Time.time + .05f;
            Fx.Burst(s.transform.position + Vector3.up, 1, 4, .22f, .6f, i => P.Hue(Time.time));
        }
    }

    public override void Pose(Santa s, PoseFrame f)
    {
        var k = s.Data<Tricks>();
        bool air = !s.RideOnGround;
        // Side on, one foot over each pair of wheels, knees bent more in the air.
        f.Seat = new Vector3(-.05f, air || k.Spinning ? .88f : 1.05f, 0);
        f.BodyTurn = new Vector3(10, 60, 0);
        f.FootLeft = new Vector3(-.05f, .41f, .62f);
        f.FootRight = new Vector3(-.05f, .41f, -.68f);
        f.FootLeftTurn = new Vector3(0, 65, 0);
        f.FootRightTurn = new Vector3(0, 85, 0);
        f.HandLeft = new Vector3(.25f, air ? 1.9f : 1.55f, 1.15f);
        f.HandRight = new Vector3(.1f, air ? 1.8f : 1.45f, -1.15f);
        // Now and then the back foot steps off and pushes.
        float kick = Mathf.Repeat(k.Kick, 1) / .55f;
        if (k.Kick > 0 && kick < 1)
        {
            float off = Mathf.Sin(kick * Mathf.PI);
            f.FootRight = Vector3.Lerp(f.FootRight, new Vector3(.62f, .02f, Mathf.Lerp(.7f, -1.3f, kick)), Mathf.Clamp01(off * 1.8f));
            f.FootRightTurn = new Vector3(kick > .6f ? 30 * off : 0, Mathf.Lerp(85, 5, Mathf.Clamp01(off * 1.8f)), 0);
            f.BodyTurn = new Vector3(10 + 8 * off, 60 - 35 * off, 0);
            f.Seat.y -= .1f * off;
        }
        if (k.Spinning)
        {
            f.HandLeft = new Vector3(.75f, .8f, .4f);
            if (k.Shown > 2) f.Lift = .7f;
        }
        if (k.Spinning)
        {
            float a = k.Turned;
            f.Turn = k.Shown == 1 ? Quaternion.Euler(-a, 0, 0) : k.Shown == 2 ? Quaternion.Euler(a, 0, 0)
                : Quaternion.Euler(0, k.Shown == 3 ? -a : a, 0);
            if (k.Shown > 2) f.RideTurn = f.Turn * Quaternion.Euler(0, 0, a);
        }
        else if (SkateboardMod.Lean.On)
        {
            f.Turn = Quaternion.Euler(0, 0, k.Lean);
            f.Pivot = Vector3.zero;
        }
    }

    public override void Moved(Santa s, PlayerMoveCommand cmd, bool first, float height)
    {
        var k = s.Data<Tricks>();
        bool host = BoltNetwork.isServer;
        if (first && cmd.Input.Attack2Held && height > .9f && !k.Spinning && GameModeManager.Instance.IsRoundActive())
        {
            int trick = cmd.Input.Back ? 2 : cmd.Input.Left ? 3 : cmd.Input.Right ? 4 : 1;
            k.Begin(trick);
            if (host)
            {
                k.Doing = trick;
                k.DoingSince = Time.time;
                Mod.Send("trick", s.Key, trick);
            }
        }
        if (!host) return;
        bool down = height < .16f;
        if (k.Doing > 0)
        {
            if (Time.time - k.DoingSince >= Tricks.Time_)
            {
                k.Combo++;
                k.Points += k.Doing < 3 ? 500 : 300;
                k.Names += (k.Names == "" ? "" : " + ") + names[k.Doing];
                k.Doing = 0;
            }
            else if (down)
            {
                k.Doing = k.Combo = k.Points = 0;
                k.Names = "";
                Mod.Send("landed", s.Key, "BAIL!", "Finish the trick before you land");
                Combat.Hurt(s, s, 15, -s.transform.forward, this, "a bad landing");
                if (s.Alive) s.Body.SendMessage("dropCurrentWeapon");
                return;
            }
        }
        if (k.Points > 0 && down)
        {
            Mod.Send("landed", s.Key, k.Names.Length > 40 ? k.Combo + " TRICKS" : k.Names,
                "+" + k.Points * k.Combo + (k.Combo > 1 ? "  x" + k.Combo : "") + "  ram damage doubled!");
            s.Stamina = s.Body.StartStamina;
            cmd.Result.Stamina = s.Stamina;
            k.BoostUntil = Time.time + 4;
            k.Points = k.Combo = 0;
            k.Names = "";
        }
    }
}
