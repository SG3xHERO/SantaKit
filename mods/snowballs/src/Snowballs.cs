using UnityEngine;
using SantaKit;

public class Snowballs : SantaMod
{
    class Hand { public float ready; }

    Setting delay;
    Snowball ball;

    public override void OnEnable()
    {
        delay = Settings.Slider("delay", "Seconds between throws", .55f, .2f, 3, .05f);
        Add(ball = new Snowball());
        Listen("throw", v =>
        {
            var s = Santa.FromKey(v[0]);
            if (s) s.Body.UpperAnimator.Play("StrikeRight", 0, 0f);
        });
    }

    public override void OnHostTick(float dt)
    {
        if (!GameModeManager.Instance.IsRoundActive()) return;
        foreach (var s in Santa.Living())
        {
            if (!s.AltHeld || s.State.EquippedWeapon != 0) continue;
            var h = s.Data<Hand>();
            if (Time.time < h.ready) continue;
            h.ready = Time.time + delay.Value;
            Vector3 from;
            var d = s.Aim(out from);
            Combat.Launch(ball, s, from + d, d * ball.Speed + Vector3.up * ball.Upward);
            Send("throw", s.Key);
        }
    }
}

public class Snowball : ProjectileWeapon
{
    public Snowball()
    {
        Id = "snowball";
        Name = "Snowball";
        Drops = false; // it is made of what lies around anyway
        Speed = 52;
        Gravity = 26;
        Upward = 3;
        Life = 3;
        HitSize = 1.5f;
        Damage = 9;
        BlastRadius = 0;
        Trail = Palette.White;
    }

    public override void Build(Transform p) { Shapes.Ball(p, 0, .2f, .5f, .7f, Palette.White); }
    public override void BuildShot(Transform p) { Shapes.Ball(p, 0, 0, 0, .75f, Palette.White); }
    public override void ShowTrail(Transform shot) { Fx.Trail(shot, Vector3.zero, .4f, .2f, new Color(1, 1, 1, .5f), Palette.White); }
    public override void ShowLaunch(Vector3 at, Vector3 velocity) { Fx.Play("pop", at, .25f); }

    public override void Hit(Santa by, Santa victim, Vector3 at, Vector3 velocity)
    {
        if (!victim) return;
        velocity.y = 0;
        if (Combat.Hurt(victim, by, Damage, velocity, this)) Combat.Push(victim, velocity.normalized * 13 + Vector3.up * 7);
    }

    public override void ShowHit(Vector3 at)
    {
        Fx.Burst(at, 12, 7, .22f, .6f, i => i % 3 == 0 ? Palette.Ice : Palette.White);
        Fx.Play("pop", at, .35f);
    }
}
