using System.Collections.Generic;
using UnityEngine;
using SantaKit;

public class Deathmatch : SantaMod
{
    public static Setting Points, Minutes, Start;

    public override void OnEnable()
    {
        Points = Settings.Slider("points", "Knockouts to win", 20, 5, 60, 5);
        Minutes = Settings.Slider("minutes", "Minutes", 6, 2, 20);
        Start = Settings.Choice("start", "Start with", 1, new[] { "Bare mittens", "A simple weapon", "Anything at all" });
        Add(new DeathmatchMode());
    }
}

public class DeathmatchMode : GameMode
{
    public DeathmatchMode()
    {
        Name = "Deathmatch";
        Description = "Everyone against everyone. Get knocked out and you are back in three seconds.";
    }

    // The settings are the host's, so everyone else learns the numbers from the goal and the clock.
    public override void OnStart()
    {
        PointsToWin = Deathmatch.Points.Index;
        Minutes = Deathmatch.Minutes.Value;
    }

    public override void OnSpawn(Santa s)
    {
        if (Deathmatch.Start.Index == 0) return;
        var l = Weapons.All.FindAll(w => w.Drops && !(w is Ride) && (Deathmatch.Start.Index == 2 || w.Rarity <= Rarity.Rare));
        int i = Random.Range(0, l.Count + 1);
        if (i < l.Count) s.Equip(l[i]);
        else s.State.EquippedWeapon = 1; // the game's own sword
    }
}
