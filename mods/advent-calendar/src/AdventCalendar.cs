using System.Collections.Generic;
using UnityEngine;
using SantaKit;

public class AdventCalendar : SantaMod
{
    public override void OnEnable() { Add(new AdventMode()); }
}

public class AdventMode : GameMode
{
    const int Most = 12;

    struct Door
    {
        public Weapon weapon;
        public int slot; // the game's own: 0 mittens, 1 sword, 2 crossbow
    }

    readonly List<Door> doors = new List<Door>();

    public AdventMode()
    {
        Name = "Advent Calendar";
        Description = "Each knockout gives you the next weapon. The last one is with your bare mittens.";
        Goal = "Every knockout opens the next door";
        PointsToWin = 12;
        Minutes = 10;
        RespawnDelay = 2;
        Presents = false;
    }

    // From the best weapon to none at all, with the game's own ones on the way.
    public override void OnStart()
    {
        doors.Clear();
        var l = Weapons.All.FindAll(w => w.Drops && !(w is Ride));
        l.Sort((a, b) => a.Rarity != b.Rarity ? b.Rarity.CompareTo(a.Rarity) : string.CompareOrdinal(a.Id, b.Id));
        while (l.Count > Most - 3) l.RemoveAt(Random.Range(0, l.Count));
        foreach (var w in l) doors.Add(new Door { weapon = w });
        doors.Add(new Door { slot = 2 });
        doors.Add(new Door { slot = 1 });
        doors.Add(new Door { slot = 0 });
        for (int i = 0; doors.Count < 6; i += 2) doors.Insert(i, doors[i]);
        PointsToWin = doors.Count;
    }

    public override void OnTick(float dt)
    {
        foreach (var s in Santa.Living())
        {
            var p = Score.Of(s);
            if (p == null || p.Points >= doors.Count) continue;
            var d = doors[p.Points];
            if (d.weapon != null)
            {
                if (s.Weapon != d.weapon) s.Equip(d.weapon);
                else if (d.weapon.Ammo > 0 && s.Ammo < 2) s.Ammo = d.weapon.Ammo;
            }
            else
            {
                if (s.State.EquippedWeapon != d.slot) s.State.EquippedWeapon = d.slot;
                if (d.slot == 2 && s.State.CurrentWeaponAmmo < 2) s.State.CurrentWeaponAmmo = 15;
            }
        }
    }
}
