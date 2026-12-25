using System;
using HarmonyLib;
using UnityEngine;
using SantaKit;

public class BetterPresents : SantaMod
{
    static readonly int[] tickets = { 3, 4, 4, 3 }; // by rarity
    Setting seconds, atOnce, atStart, most, odds;
    public static Setting Spread;
    float original = -1;
    Func<Weapon, int> chance;

    public override void OnEnable()
    {
        seconds = Settings.Slider("seconds", "Seconds between presents", 12, 3, 40);
        atOnce = Settings.Slider("atonce", "Presents each time", 1, 1, 5);
        atStart = Settings.Slider("atstart", "Extra when a round starts", 2, 0, 12);
        most = Settings.Slider("most", "Most lying around", 12, 3, 40, 1);
        odds = Settings.Toggle("odds", "More of the special weapons", true);
        Spread = Settings.Toggle("spread", "Spread out where they land", true);
        seconds.Changed = odds.Changed = Apply;
        chance = Presents.Chance;
        Presents.Chance = w => odds.On ? tickets[(int)w.Rarity] : 1;
        PatchAll();
    }

    public override void OnDisable()
    {
        Presents.Chance = chance;
        if (WeaponDropManager.Instance && original > 0) WeaponDropManager.Instance.WaitBetweenDrops = original;
        Presents.Configure();
    }

    public override void OnMatchStart()
    {
        original = WeaponDropManager.Instance.WaitBetweenDrops;
        Apply();
    }

    void Apply()
    {
        if (!Session.InMatch) return;
        WeaponDropManager.Instance.WaitBetweenDrops = seconds.Value;
        Presents.Configure();
    }

    public override void OnRoundStart()
    {
        for (int i = 0; i < atStart.Index; i++) Presents.DropOne();
        extra = 0;
    }

    // The game drops one by itself. This adds the others and clears away the oldest.
    float extra, tidy;

    public override void OnHostTick(float dt)
    {
        if (GameModeManager.Instance.IsRoundActive() && atOnce.Index > 1 && (extra += dt) > seconds.Value)
        {
            extra = 0;
            for (int i = 1; i < atOnce.Index; i++) Presents.DropOne();
        }
        if ((tidy -= dt) > 0) return;
        tidy = 1;
        var l = Presents.OnGround;
        l.RemoveAll(x => !x);
        for (int i = 0, n = l.Count - most.Index; i < n; i++) BoltNetwork.Destroy(l[i].gameObject);
    }
}

[HarmonyPatch(typeof(DroppingPresentController), "Initialize")]
static class Landing
{
    static void Postfix(DroppingPresentController __instance) { __instance.FallSpeed *= 1.8f; }

    // Try a few spots nearby, and keep to level open ground.
    static void Prefix(ref Vector3 __0)
    {
        if (!BetterPresents.Spread.On) return;
        int walls = 1 << LayerMask.NameToLayer("Environment");
        for (int i = 0; i < 8; i++)
        {
            var o = UnityEngine.Random.insideUnitCircle * 11;
            RaycastHit h;
            if (Physics.Raycast(__0 + new Vector3(o.x, 12, o.y), Vector3.down, out h, 24, walls) && h.normal.y > .85f
                && Mathf.Abs(h.point.y - __0.y) < 4.5f && !Physics.CheckSphere(h.point + Vector3.up * 2, 1.2f, walls))
            {
                __0 = h.point + Vector3.up * .05f;
                return;
            }
        }
    }
}
