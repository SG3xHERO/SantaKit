using System;
using System.Collections.Generic;
using UnityEngine;
using SantaKit;
using P = SantaKit.Palette;
using S = SantaKit.Shapes;

public class PolarBearMod : SantaMod
{
    public override void OnEnable() { Add(new PolarBear()); }
}

class PolarBear : Ride
{
    public PolarBear()
    {
        Id = "polar-bear";
        Name = "Polar Bear";
        Hint = "Massive leaps.";
        Rarity = Rarity.Epic;
        MoveSpeed = 1.2f;
        JumpSpeed = 30;
        RamDamage = 50;
        RamSpeed = 11;
        RamReach = 3.4f;
        SeatHeight = 2.1f;
    }

    public override void Build(Transform t)
    {
        S.Box(t, 0, 1.5f, -.1f, 1.7f, 1.5f, 3, P.White);
        S.Box(t, 0, 2.1f, 1.7f, 1.2f, 1.1f, 1.1f, P.White);
        S.Box(t, 0, 1.9f, 2.4f, .65f, .5f, .6f, P.White);
        S.Box(t, 0, 2.05f, 2.72f, .3f, .22f, .1f, P.Black);
        S.Box(t, 0, 1.7f, .95f, 1.75f, 1.2f, .25f, P.Red);
        S.Ball(t, 0, 2, -1.7f, .5f, P.White);
        for (int s = -1; s <= 1; s += 2)
        {
            S.Box(t, .45f * s, 2.75f, 1.5f, .32f, .32f, .2f, P.White);
            S.Box(t, .35f * s, 2.3f, 2.27f, .14f, .14f, .05f, P.Black);
            for (int z = -1; z <= 1; z += 2)
            {
                var leg = S.Group(t, s * z > 0 ? "LegA" : "LegB", .55f * s, .95f, z);
                S.Box(leg, 0, -.45f, 0, .55f, 1, .6f, P.White);
                S.Box(leg, 0, -.85f, .2f, .55f, .2f, .7f, P.Ice);
            }
        }
    }

    public override void Pose(Santa s, PoseFrame f)
    {
        f.Seat = new Vector3(0, 2.22f, -.35f);
        f.BodyTurn = new Vector3(Mathf.Min(14, s.Speed), 0, 0);
        f.HandLeft = new Vector3(-.5f, 2.75f, .75f);
        f.HandRight = new Vector3(.5f, 2.75f, .75f);
        f.FootLeft = new Vector3(-1.02f, 1.3f, 0);
        f.FootRight = new Vector3(1.02f, 1.3f, 0);
        f.FootLeftTurn = new Vector3(-12, -12, 0);
        f.FootRightTurn = new Vector3(-12, 12, 0);
    }

    public override void Held(Santa s, Transform model, float dt)
    {
        foreach (Transform leg in model)
            if (leg.name.StartsWith("Leg"))
                leg.localEulerAngles = new Vector3(Mathf.Sin(Time.time * 14) * Mathf.Min(35, s.Speed * 2) * (leg.name == "LegA" ? 1 : -1), 0, 0);
    }
}
