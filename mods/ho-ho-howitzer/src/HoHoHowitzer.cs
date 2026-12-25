using System;
using System.Collections.Generic;
using UnityEngine;
using SantaKit;
using P = SantaKit.Palette;
using S = SantaKit.Shapes;

public class HoHoHowitzer : SantaMod
{
    public override void OnEnable() { Add(new Howitzer()); }
}

class Howitzer : ProjectileWeapon
{
    public Howitzer()
    {
        Id = "ho-ho-howitzer";
        Name = "Ho Ho Howitzer";
        Hint = "Fires entire shopping mall Santas.";
        Rarity = Rarity.Legendary;
        Ammo = 4;
        Delay = 1.8f;
        MoveSpeed = .6f;
        Speed = 62;
        Upward = 6;
        Gravity = 22;
        Damage = 50;
        BlastDamage = 75;
        BlastRadius = 7.5f;
        BlastPush = 38;
        Kick = 9;
        Trail = P.Orange;
        BotNear = 13;
        BotFar = 38;
    }

    public override void Build(Transform t)
    {
        for (int i = 0; i < 6; i++) S.Cylinder(t, 0, .2f, -.4f + i * .5f, 1.25f, .5f, i % 2 == 0 ? P.Green : P.Red, 90);
        S.Cylinder(t, 0, .2f, 2.45f, 1.5f, .28f, P.Gold, 90);
        S.Cylinder(t, 0, .2f, 2.6f, 1.15f, .04f, P.Black, 90);
        S.Box(t, 0, -.65f, .3f, .25f, .7f, .3f, P.Brown);
        S.Ball(t, 0, .2f, -.75f, 1, P.White);
        S.Box(t, 0, 1, .6f, .5f, .3f, .8f, P.Red);
        S.Box(t, 0, 1, 1.02f, .52f, .32f, .08f, P.White);
    }

    public override void BuildShot(Transform t)
    {
        var s = S.Group(t, "MallSanta");
        s.localScale = Vector3.one * 1.15f;
        s.localEulerAngles = new Vector3(80, 0, 0);
        MallSanta(s);
    }

    public override void ShowFlight(Transform shot, Vector3 velocity, float dt)
    {
        shot.GetChild(0).Rotate(0, 500 * dt, 0, Space.Self);
        Fx.Glow(shot.position, Vector3.zero, 1.2f, .3f, new Color(1, .45f, .12f));
    }

    static void MallSanta(Transform t)
    {
        S.Box(t, 0, 0, 0, 1.3f, 1.3f, 1, P.Red);
        S.Box(t, 0, -.35f, 0, 1.35f, .25f, 1.05f, P.Black);
        S.Box(t, 0, -.35f, .53f, .35f, .28f, .05f, P.Gold);
        S.Box(t, 0, 1.05f, 0, 1, .9f, .95f, P.Skin);
        S.Box(t, 0, .8f, .4f, 1.05f, .6f, .35f, P.White);
        S.Box(t, 0, 1.55f, 0, 1.1f, .2f, 1.05f, P.White);
        S.Box(t, 0, 1.85f, -.05f, .9f, .45f, .85f, P.Red);
        S.Box(t, 0, 2.15f, -.35f, .5f, .35f, .6f, P.Red);
        S.Box(t, 0, 2.1f, -.75f, .35f, .35f, .35f, P.White);
        for (int s = -1; s <= 1; s += 2)
        {
            S.Box(t, .22f * s, 1.2f, .49f, .12f, .12f, .05f, P.Black);
            S.Box(t, .95f * s, .35f, 0, .8f, .4f, .4f, P.Red, 0, 0, 25 * s);
            S.Box(t, 1.35f * s, .55f, 0, .35f, .42f, .42f, P.White);
            S.Box(t, .35f * s, -1, 0, .45f, .8f, .5f, P.Black);
        }
    }
}
