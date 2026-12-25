using System;
using System.Collections.Generic;
using UnityEngine;
using SantaKit;
using P = SantaKit.Palette;
using S = SantaKit.Shapes;

public class RainbowReindeer : SantaMod
{
    public const float DanceTime = 2.2f;

    public override void OnEnable()
    {
        Add(new ReindeerLauncher());
        Listen("dance", v =>
        {
            var s = Santa.FromKey(v[0]);
            if (s) s.gameObject.AddComponent<RainbowDance>();
        });
        Listen("bang", v => Fx.Boom(Net.ToVector(v[0]), 8, true));
    }

    public override void OnDisable()
    {
        foreach (var d in UnityEngine.Object.FindObjectsOfType<RainbowDance>()) UnityEngine.Object.DestroyImmediate(d);
    }
}

class ReindeerLauncher : ProjectileWeapon
{
    public ReindeerLauncher()
    {
        Id = "rainbow-reindeer";
        Name = "Rainbow Reindeer";
        Hint = "Fabulous, then explosive.";
        Rarity = Rarity.Legendary;
        Ammo = 2;
        Delay = 2.5f;
        MoveSpeed = .6f;
        Speed = 52;
        HitSize = 2.1f;
        BlastRadius = 6;
        BlastDamage = 60;
        BlastPush = 25;
        Trail = P.Pink;
        BotNear = 9;
        BotFar = 30;
    }

    public override void Build(Transform t)
    {
        var d = S.Group(t, "Deer", 0, .35f, 1.2f);
        d.localScale = Vector3.one * .62f;
        Deer(d);
        for (int i = 0; i < 6; i++) S.Box(t, 0, -.2f, -.5f + i * .35f, .45f, .3f, .35f, P.Hue(i / 6f));
        S.Box(t, 0, -.55f, 0, .22f, .6f, .3f, P.White);
    }

    public override void BuildShot(Transform t)
    {
        var d = S.Group(t, "Deer");
        d.localScale = Vector3.one * 1.3f;
        Deer(d);
    }

    static void Deer(Transform t)
    {
        for (int i = 0; i < 6; i++) S.Box(t, 0, 0, -1 + i * .4f, 1, .95f, .4f, P.Hue(i / 6f));
        S.Box(t, 0, .7f, 1.2f, .55f, .9f, .55f, P.Pink);
        S.Box(t, 0, 1.2f, 1.5f, .65f, .6f, 1, P.Pink);
        S.Ball(t, 0, 1.2f, 2.1f, .35f, P.Red);
        for (int s = -1; s <= 1; s += 2)
        {
            S.Box(t, .33f * s, 1.35f, 1.6f, .05f, .15f, .15f, P.Black);
            S.Box(t, .4f * s, 1.9f, 1.25f, .12f, 1, .12f, P.Gold, 0, 0, -25 * s);
            S.Box(t, .75f * s, 2.1f, 1.25f, .6f, .12f, .12f, P.Gold, 0, 0, 20 * s);
            S.Box(t, .35f * s, -.85f, .9f, .25f, .9f, .25f, P.Hue(.55f));
            S.Box(t, .35f * s, -.85f, -.8f, .25f, .9f, .25f, P.Hue(.8f));
        }
    }

    public override void ShowTrail(Transform t)
    {
        for (int i = 0; i < 6; i++)
        {
            var c = P.Alpha(P.Hue(i / 6f), .9f);
            Fx.Trail(t, Vector3.up * (i * .28f - .7f), .34f, .75f, c, c);
        }
    }

    public override void ShowLaunch(Vector3 at, Vector3 v)
    {
        base.ShowLaunch(at, v);
        Fx.Play("sparkle", at, .8f);
    }

    public override void ShowFlight(Transform t, Vector3 v, float dt)
    {
        Fx.Spark(t.position, 3, 6, .25f, .7f, i => P.Hue(UnityEngine.Random.value));
        Fx.Burst(t.position - v * .02f, 1, 3, .5f, .7f, i => P.Hue(UnityEngine.Random.value));
    }

    public override void Hit(Santa by, Santa victim, Vector3 at, Vector3 velocity)
    {
        if (!victim)
        {
            base.Hit(by, null, at, velocity);
            return;
        }
        if (victim.Doomed) return;
        victim.Doomed = true;
        Mod.Send("dance", victim.Key);
        Combat.Later(RainbowReindeer.DanceTime, () =>
        {
            if (!victim || !victim.Alive) return;
            var p = victim.transform.position;
            Mod.Send("bang", p + Vector3.up * 2);
            Combat.Hurt(victim, by, 9999, Vector3.up, this);
            Combat.Blast(p, 8, 110, by, 30, this);
        });
    }

    public override void ShowHit(Vector3 at) { Fx.Boom(at, 3, true); }
}

class RainbowDance : MonoBehaviour
{
    Santa santa;
    Material paint;
    float puff, until;

    void Start()
    {
        santa = GetComponent<Santa>();
        until = Time.time + RainbowReindeer.DanceTime + .1f;
        paint = new Material(S.Paint(P.White));
        santa.Repaint(paint);
        santa.Posing += Pose;
        Fx.Play("sparkle", transform.position, 1);
        if (santa.IsMine) Kit.Toast("FABULOUS!", "Enjoy it. You have about two seconds.", 2.4f);
    }

    void Pose(PoseFrame f)
    {
        f.Turn = Quaternion.Euler(0, Time.time * 720, Mathf.Sin(Time.time * 12) * 15);
        f.Lift += Mathf.Abs(Mathf.Sin(Time.time * 9)) * 1.2f;
    }

    void Update()
    {
        if (Time.time > until)
        {
            Destroy(this);
            return;
        }
        paint.color = P.Hue(Time.time * 1.8f);
        if (Time.time > puff)
        {
            puff = Time.time + .04f;
            Fx.Burst(transform.position + Vector3.up * 2, 2, 9, .35f, .8f, i => P.Hue(UnityEngine.Random.value));
        }
    }

    void OnDestroy()
    {
        if (santa)
        {
            santa.Posing -= Pose;
            santa.Repaint(null);
        }
        Destroy(paint);
    }
}
