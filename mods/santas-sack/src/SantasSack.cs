using System;
using System.Collections.Generic;
using UnityEngine;
using SantaKit;
using P = SantaKit.Palette;
using S = SantaKit.Shapes;

public class SantasSack : SantaMod
{
    public override void OnEnable()
    {
        var ball = new SackBall();
        Add(ball);
        Add(new Sack { Ball = ball });
    }
}

class Sack : MeleeWeapon
{
    public SackBall Ball;

    public Sack()
    {
        Id = "santas-sack";
        Name = "Santa's Sack";
        Hint = "Swing it. The balls come out too.";
        Rarity = Rarity.Rare;
        Delay = 1;
        MoveSpeed = .75f;
        Damage = 45;
        Reach = 5.2f;
        Angle = 75;
        Push = 34;
        Lift = 20;
        SwingPitch = .7f;
    }

    public override void Build(Transform t)
    {
        S.Ball(t, 0, 0, 1.5f, 1.7f, P.Red);
        S.Ball(t, 0, -.1f, 1.9f, 1.45f, P.Red);
        S.Box(t, 0, 0, .6f, .5f, .5f, .3f, P.Gold);
        S.Box(t, 0, 0, .3f, .75f, .75f, .4f, P.White);
        S.Ball(t, -.38f, -.95f, 1.5f, .75f, P.Gold);
        S.Ball(t, .38f, -1.05f, 1.55f, .8f, P.Gold);
        S.Box(t, -.38f, -.55f, 1.5f, .12f, .2f, .12f, P.Grey);
        S.Box(t, .38f, -.6f, 1.55f, .12f, .2f, .12f, P.Grey);
    }

    protected override void Swung(Santa s)
    {
        var f = s.transform.forward;
        for (int side = -1; side <= 1; side += 2)
            Combat.Launch(Ball, s, s.transform.position + Vector3.up * 2.4f + f * 2 + s.transform.right * side * .6f,
                Quaternion.Euler(0, side * 7, 0) * f * 30 + Vector3.up * 9);
    }
}

// Never held by anyone. It only exists so the sack has something to throw.
class SackBall : ProjectileWeapon
{
    public SackBall()
    {
        Id = "santas-sack-ball";
        Name = "Santa's Sack";
        Drops = false;
        Gravity = 38;
        Life = 2.6f;
        Bounces = true;
        Damage = 15;
        BlastRadius = 0;
        Trail = P.Gold;
        Sound = "pop";
    }

    public override void Build(Transform t) { BuildShot(t); }
    public override void BuildShot(Transform t) { S.Ball(t, 0, 0, 0, 1, P.Gold); }

    public override void Hit(Santa by, Santa victim, Vector3 at, Vector3 velocity)
    {
        if (Combat.Hurt(victim, by, Damage, velocity, this)) Combat.Push(victim, velocity * .5f + Vector3.up * 8);
    }
}
