using System;
using System.Collections.Generic;
using UnityEngine;
using SantaKit;
using P = SantaKit.Palette;
using S = SantaKit.Shapes;

public class RocketSleigh : SantaMod
{
    public override void OnEnable() { Add(new Sleigh()); }
}

class Sleigh : Ride
{
    public Sleigh()
    {
        Id = "rocket-sleigh";
        Name = "Rocket Sleigh";
        Hint = "SHIFT for rockets. Ram everybody.";
        Rarity = Rarity.Epic;
        MoveSpeed = 1.65f;
        JumpSpeed = 14;
        RamDamage = 55;
        RamSpeed = 18;
        RamReach = 3.6f;
        SeatHeight = .9f;
    }

    public override void Build(Transform t)
    {
        S.Box(t, 0, .75f, 0, 2, .3f, 3.4f, P.Red);
        S.Box(t, -.95f, 1.2f, -.2f, .15f, .8f, 2.8f, P.Red);
        S.Box(t, .95f, 1.2f, -.2f, .15f, .8f, 2.8f, P.Red);
        S.Box(t, 0, 1.5f, -1.6f, 2, 1.5f, .2f, P.Red);
        S.Box(t, 0, 2.3f, -1.6f, 2.1f, .15f, .3f, P.Gold);
        S.Box(t, 0, 1.15f, 1.7f, 2, .9f, .2f, P.Red, -25);
        S.Box(t, 0, 1.6f, 1.92f, 2.1f, .15f, .25f, P.Gold);
        S.Box(t, 0, 1.08f, -.85f, 1.7f, .4f, 1.3f, P.Brown);
        S.Box(t, 0, 1.85f, .75f, 1.5f, .12f, .12f, P.Gold);
        S.Box(t, 0, 1.68f, 1.3f, .12f, .12f, 1.15f, P.Gold, 17);
        for (int s = -1; s <= 1; s += 2)
        {
            S.Box(t, .85f * s, .12f, .1f, .15f, .15f, 4.2f, P.Gold);
            S.Box(t, .85f * s, .4f, 2.35f, .15f, .15f, .9f, P.Gold, -45);
            S.Box(t, .85f * s, .4f, 1, .12f, .5f, .12f, P.Gold);
            S.Box(t, .85f * s, .4f, -1, .12f, .5f, .12f, P.Gold);
            S.Cylinder(t, 1.35f * s, 1, -1, .55f, 1.8f, P.White, 90);
            S.Cylinder(t, 1.35f * s, 1, -1.95f, .7f, .24f, P.Black, 90);
            S.Ball(t, 1.35f * s, 1, -.1f, .55f, P.Red);
        }
    }

    public override void Equipped(Santa s)
    {
        for (int side = -1; side <= 1; side += 2)
            Fx.Trail(s.WeaponModel, new Vector3(1.35f * side, 1, -2), .5f, .45f, new Color(1, .6f, .1f, .8f), new Color(1, .1f, .05f));
    }

    public override void Pose(Santa s, PoseFrame f)
    {
        bool fast = s.State.IsSprinting;
        f.Seat = new Vector3(0, 1.28f, -.8f);
        f.BodyTurn = new Vector3(fast ? -14 : -4, 0, 0);
        f.HandLeft = new Vector3(-.55f, 1.9f, .65f);
        f.HandRight = new Vector3(.55f, 1.9f, .65f);
        f.FootLeft = new Vector3(-.4f, .95f, .35f);
        f.FootRight = new Vector3(.4f, .95f, .35f);
    }

    class Smoke
    {
        public float Next;
    }

    public override void Held(Santa s, Transform model, float dt)
    {
        var k = s.Data<Smoke>();
        if (!s.State.IsSprinting || Time.time < k.Next) return;
        k.Next = Time.time + .03f;
        for (int side = -1; side <= 1; side += 2)
        {
            var p = model.TransformPoint(new Vector3(1.35f * side, 1, -2.1f));
            Fx.Jet(p, -model.forward * 13, 2, .2f, .35f, P.Gold);
            Fx.Glow(p, -model.forward * 8, 1.3f, .22f, new Color(1, .5f, .12f));
        }
    }
}
