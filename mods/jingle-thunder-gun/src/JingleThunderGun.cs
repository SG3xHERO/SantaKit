using System;
using System.Collections.Generic;
using UnityEngine;
using SantaKit;
using P = SantaKit.Palette;
using S = SantaKit.Shapes;

public class JingleThunderGun : SantaMod
{
    public override void OnEnable()
    {
        Add(new ThunderGun());
        Listen("blast", v => ThunderGun.ShowBlast(Net.ToVector(v[0]), Net.ToVector(v[1])));
        Listen("gone", v =>
        {
            var a = Net.ToVector(v[0]);
            var d = Net.ToVector(v[1]);
            Fx.Beam(a + Vector3.up * 2, a + d * 900 + Vector3.up * 30, 1.2f, .9f, new Color(.6f, .9f, 1, .6f));
            Fx.Ring(a + Vector3.up * 2, 14, .5f, new Color(.6f, .9f, 1, .7f), Quaternion.LookRotation(d));
        });
    }
}

class ThunderGun : Weapon
{
    const float MillionMilesAnHour = 447040, Range = 26, Cone = 30;

    public ThunderGun()
    {
        Id = "jingle-thunder-gun";
        Name = "Jingle Thunder Gun";
        Hint = "Short range. Very long result.";
        Rarity = Rarity.Legendary;
        Ammo = 3;
        Delay = 2;
        MoveSpeed = .6f;
        BotNear = 6;
        BotFar = 18;
    }

    public override void Build(Transform t)
    {
        S.Box(t, 0, .1f, .2f, .75f, .75f, 1.3f, P.Grey);
        S.Box(t, 0, .1f, .2f, .8f, .25f, 1.35f, P.Gold);
        for (int i = 0; i < 4; i++)
            S.Cylinder(t, 0, .1f, .95f + i * .3f, .9f + i * .22f, .2f, i % 2 == 0 ? P.Ice : P.Grey, 90);
        S.Cylinder(t, 0, .1f, 1.98f, 1.35f, .04f, new Color(.2f, .7f, 1), 90);
        for (int s = -1; s <= 1; s += 2)
        {
            S.Box(t, .45f * s, .5f, .1f, .2f, .5f, .2f, P.Red);
            S.Ball(t, .45f * s, .85f, .1f, .32f, P.Gold);
        }
        S.Box(t, 0, -.5f, -.1f, .24f, .6f, .3f, P.Black);
    }

    public override void ShowAttack(Santa s, int direction)
    {
        s.Recoil = .9f;
        s.Body.UpperAnimator.Play("Fire_Crossbow", 0, 0);
    }

    public override void Attack(Santa s)
    {
        Vector3 from;
        var dir = s.Aim(out from);
        Mod.Send("blast", from, dir);
        foreach (var v in Santa.Living())
        {
            if (v == s || v.Doomed) continue;
            var to = Combat.PlaceOf(v) + Vector3.up * 2 - from;
            if (to.magnitude > Range || (to.magnitude > 3 && Vector3.Angle(to, dir) > Cone)) continue;
            var wall = Combat.WallAhead(from, to.normalized, to.magnitude);
            if ((wall - from).magnitude < to.magnitude - 1.2f) continue;
            var away = to;
            away.y = 0;
            Launch(v, s, away.normalized);
        }
        UseShot(s);
    }

    void Launch(Santa v, Santa by, Vector3 away)
    {
        v.Doomed = true;
        var start = v.transform.position;
        Mod.Send("gone", start, away);
        v.transform.position += Vector3.up * 1.2f;
        v.Velocity = away * MillionMilesAnHour + Vector3.up * 30;
        // Bring them back within sight before they die, or the camera is left alone in space.
        Combat.Later(1.1f, () =>
        {
            if (!v || !v.Alive) return;
            v.transform.position = start + away * 120 + Vector3.up * 40;
            Combat.Hurt(v, by, 9999, away, this);
        });
    }

    public static void ShowBlast(Vector3 a, Vector3 d)
    {
        for (int i = 0; i < 7; i++)
            Fx.Flash(a + d * (i * 3.4f), 2.5f + i * 1.9f, .25f + i * .05f, new Color(.35f, .75f, 1, .28f));
        for (int i = 0; i < 5; i++)
            Fx.Ring(a + d * (2 + i * 4.5f), 4 + i * 3.2f, .35f + i * .06f, new Color(.4f, .8f, 1, .55f), Quaternion.LookRotation(d));
        Fx.Jet(a, d * 60, 70, .3f, .6f, P.Ice);
        Fx.Pulse(a + d * 3, new Color(.4f, .75f, 1), 30, 5, .35f);
        Fx.Shake(a, 1);
        Fx.Burst(a + d * 4, 24, 30, .35f, .8f, i => i % 2 == 0 ? P.Ice : P.White);
        Fx.Play("wind", a, 1);
        Fx.Play("boom", a, .8f);
    }
}
