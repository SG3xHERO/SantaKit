using SantaKit;
using UnityEngine;

public class __class__ : SantaMod
{
    public override void OnEnable() { Add(new __class__Mode()); }
}

// The host runs OnStart, OnTick, OnSpawn, OnDied and OnEnd. Everyone runs OnUpdate and OnGui.
public class __class__Mode : GameMode
{
    public __class__Mode()
    {
        Name = "__name__";
        Description = "One or two sentences for the menu.";
        Goal = "One short line, shown when a round starts";
        Respawns = true;     // false: one life each
        Teams = 0;           // 2: Naughty against Nice
        PointsToWin = 10;    // 0: only the clock decides
        Minutes = 5;         // 0: no clock
    }

    // Everyone starts with the game's own sword. For a modded weapon: s.Equip(Weapons.Find("candy-cane-ak"));
    public override void OnSpawn(Santa s) { s.State.EquippedWeapon = 1; }

    // Without this method a knockout is one point.
    public override void OnDied(Santa victim, Santa killer, string how)
    {
        if (killer && killer != victim) Score.Add(killer, killer.State.EquippedWeapon == 0 ? 2 : 1);
    }
}
