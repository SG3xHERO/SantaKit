using System;
using System.Collections.Generic;
using UnityEngine;
using SantaKit;
using P = SantaKit.Palette;
using S = SantaKit.Shapes;

public class GiantSnowball : SantaMod
{
    public override void OnEnable() { Add(new Snowball()); }
}

class Snowball : Ride
{
    const float Radius = 1.45f;

    public Snowball()
    {
        Id = "giant-snowball";
        Name = "Giant Snowball";
        Hint = "Only squashes people at a full SHIFT roll.";
        Rarity = Rarity.Epic;
        MoveSpeed = 1.3f;
        JumpSpeed = 17;
        RamDamage = 75;
        RamSpeed = 20;
        RamReach = 3.4f;
        SeatHeight = 2.9f;
        Tilts = false;
    }

    public override void Build(Transform t)
    {
        var ball = S.Group(t, "Roll", 0, Radius, 0);
        S.Ball(ball, 0, 0, 0, Radius * 2, P.White);
        for (int i = 0; i < 14; i++)
        {
            var d = Quaternion.Euler(i * 77, i * 131, 0) * Vector3.forward;
            var bit = S.Box(ball, d.x * 1.38f, d.y * 1.38f, d.z * 1.38f, .35f, .35f, .2f, i % 3 == 0 ? P.Ice : i % 3 == 1 ? P.Brown : P.Green);
            bit.transform.localRotation = Quaternion.LookRotation(d);
        }
    }

    class Steps
    {
        public float Walked;
    }

    public override void Held(Santa s, Transform model, float dt)
    {
        float v = Vector3.Dot(s.SeenVelocity, s.transform.forward);
        s.Data<Steps>().Walked += Mathf.Clamp(v / 1.5f, -3.5f, 3.5f) * dt;
        var ball = model.Find("Roll");
        if (ball)
            ball.Rotate(s.transform.right, v * dt / Radius * Mathf.Rad2Deg, Space.World);
    }

    // The top of the ball moves forward, so the foot that is down goes with it and the other one steps back.
    static Vector3 Step(float side, float t, out Vector3 turn)
    {
        t = Mathf.Repeat(t, 1);
        bool down = t < .5f;
        float z = down ? Mathf.Lerp(-.4f, .4f, t * 2) : Mathf.Lerp(.4f, -.4f, t * 2 - 1);
        float x = .34f * side;
        turn = new Vector3(Mathf.Asin(z / Radius) * Mathf.Rad2Deg, 12 * side, 0);
        return new Vector3(x, Radius + Mathf.Sqrt(Radius * Radius - x * x - z * z) + (down ? 0 : Mathf.Sin((t * 2 - 1) * Mathf.PI) * .35f), z);
    }

    public override void Pose(Santa s, PoseFrame f)
    {
        float t = s.Data<Steps>().Walked, sway = Mathf.Sin(t * Mathf.PI * 2);
        f.FootLeft = Step(-1, t, out f.FootLeftTurn);
        f.FootRight = Step(1, t + .5f, out f.FootRightTurn);
        f.Seat = new Vector3(sway * .06f, Radius * 2 + .5f, -.05f);
        f.BodyTurn = new Vector3(6, 0, sway * 5);
        f.HandLeft = new Vector3(-1.35f, 4.2f + sway * .25f, .15f);
        f.HandRight = new Vector3(1.35f, 4.2f - sway * .25f, .15f);
        f.RideTurn = Quaternion.identity;
    }
}
