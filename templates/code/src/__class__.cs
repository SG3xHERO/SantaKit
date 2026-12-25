using SantaKit;
using UnityEngine;

public class __class__ : SantaMod
{
    Setting amount;

    public override void OnEnable()
    {
        amount = Settings.Slider("amount", "Health back per kill", 25, 0, 100, 5);
        Listen("healed", v => Fx.Glow(Net.ToVector(v[0]), Vector3.up * 2, 1.5f, .8f, Palette.Green));
    }

    // Runs on the host only. Players see the result because health is part of the game's own state.
    public override void OnDied(Santa victim, Santa killer, string how)
    {
        if (!killer || !killer.Alive || killer == victim) return;
        killer.State.HitPoints = Mathf.Min(killer.Body.StartHitpoints, killer.State.HitPoints + amount.Index);
        Send("healed", killer.transform.position + Vector3.up * 2);
    }
}
