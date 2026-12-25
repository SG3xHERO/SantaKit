# Code

Start with `santa new my-mod -Kind code`. All `.cs` files in `src/` are built into the `.dll` named by `entry`.

```csharp
using SantaKit;
using UnityEngine;

public class MyMod : SantaMod
{
    Setting power;

    public override void OnEnable()
    {
        power = Settings.Slider("power", "Power", 5, 1, 10);
        Listen("bang", v => Fx.Boom(Net.ToVector(v[0]), 4, false));
    }

    public override void OnDied(Santa victim, Santa killer, string how)
    {
        Send("bang", victim.transform.position);
    }
}
```

One public class inherits from `SantaMod`. Every method you can override is in [SantaMod.cs](../src/SantaKit/SantaMod.cs).

The compiler knows C# 5 and the game has .NET 3.5: no `$"..."`, `?.` or expression-bodied members.

## Host and players

One player hosts. The host's game decides what happens, everyone's game shows it.

| Runs on the host | Runs for everyone |
|---|---|
| `OnHostTick`, `OnRoundStart`, `OnRoundEnd`, `OnHurt`, `OnDied`, `BotGoal` | `OnEnable`, `OnMatchStart`, `OnUpdate`, `OnGui` |
| `Weapon.Attack`, `ProjectileWeapon.Hit` | `Weapon.ShowAttack`, `Held`, `ShowHit` and other `Show...` |

The host tells everyone with `Send`, and everyone hears it in `Listen`, the host too. A message holds about 100 letters. Position, health, weapon and ammo are sent by the game already.

Players tell the host something with `Ask`. The host hears it in `ListenHost`, together with the key of the player who asked, which cannot be faked. It works while they are out, too.

Players cannot use `Send`, unless the host's `Listen` says `allowPlayers: true`. The first value then has to be their own `Santa.Mine.Key`; anything else is thrown away.

## Weapons and rides

Inherit from `MeleeWeapon`, `GunWeapon`, `ProjectileWeapon` or `Ride`, set the numbers in the constructor, build the model in `Build`, and `Add` it in `OnEnable`. Good examples, from short to long:

- [Rocket Sleigh](../mods/rocket-sleigh/src/RocketSleigh.cs): a ride with flames
- [Ho Ho Howitzer](../mods/ho-ho-howitzer/src/HoHoHowitzer.cs): a projectile
- [Jingle Thunder Gun](../mods/jingle-thunder-gun/src/JingleThunderGun.cs): its own attack
- [Skateboard](../mods/skateboard/src/Skateboard.cs): tricks, poses and messages

Riders sit at `SeatHeight` with their legs in front. Override `Pose` to change that. Everything is in metres from the middle of your ride, at ground level:

```csharp
public override void Pose(Santa s, PoseFrame f)
{
    f.Seat = new Vector3(0, 2.2f, -.3f);          // the bottom of the body
    f.HandLeft = new Vector3(-.5f, 2.7f, .7f);
    f.HandRight = new Vector3(.5f, 2.7f, .7f);
    f.FootLeft = new Vector3(-1, 1.3f, 0);        // under the foot
    f.FootRight = new Vector3(1, 1.3f, 0);
}
```

## Game modes

Start with `santa new my-mode -Kind mode`. Inherit from `GameMode`, set the fields, and `Add` it. SantaKit does the respawning, the teams and their suits, the clock, the scores on screen, the end of the round and the vote.

```csharp
public class Tag : GameMode
{
    public Tag()
    {
        Name = "Snow Tag";
        Goal = "First to 10";
        PointsToWin = 10;
        Minutes = 5;
    }

    public override void OnSpawn(Santa s) { s.Equip(Weapons.Find("candy-cane-stake")); }
}
```

Give points with `Score.Add(santa, 1)`, end a round with `Modes.Finish(...)`, and send bots somewhere with `BotGoal`. Every field is explained in [Modes.cs](../src/SantaKit/Modes.cs). From short to long: [Deathmatch](../mods/deathmatch/src/Deathmatch.cs), [Advent Calendar](../mods/advent-calendar/src/AdventCalendar.cs), [King of the Chimney](../mods/king-of-the-chimney/src/KingOfTheChimney.cs).

To change the game's own numbers, use `SetRule("moveSpeed", 14)` or a [rules file](json.md).

## The classes you will use

| | |
|---|---|
| `Santa` | a player, bot or practice Santa: `Mine`, `Living()`, `Equip`, `Velocity`, `Data<T>()` for your own notes, `Posing` to move their body |
| `Combat` | host: `Hurt`, `Heal`, `Push`, `Blast`, `Launch`, `Later`, `WallAhead`, `FirstHit` |
| `Fx` | sounds, sparks, fire, trails, lights, camera shake |
| `Shapes`, `Palette` | building models from boxes and balls |
| `Map`, `MapBuilder`, `Maps` | maps made with code, see the [skatepark](../mods/north-pole-skatepark/src/NorthPoleSkatepark.cs) |
| `GameMode`, `Modes`, `Score`, `Chat` | ways to play, points and teams, messages |
| `Presents` | what drops and how often |
| `Sky` | sky, light, fog, snow |
| `Cosmetic`, `Emote` | outfits and dances |
| `Settings` | toggles, sliders, choices and keys on your mod's page |
| `Ui` | drawing in `OnGui`, sized to fit every screen |
| `Kit` | `Kit.Toast` for big words, `Kit.Log` |

The game's own classes (`SantaCharacterController`, `GameModeManager` and so on) are there too. `Santa.Body` and `Santa.State` lead to them.

## Changing the game

Write [Harmony](https://harmony.pardeike.net/) patches and call `PatchAll()` in `OnEnable`. [Better Presents](../mods/better-presents/src/BetterPresents.cs) has short ones.

## Switching off

Mods can be switched off while the game runs. Everything from `Add`, `Listen`, `PatchAll`, `Settings` and `Undo` is taken away for you. Remove objects and event handlers you made yourself in `OnDisable`, and test it with the `disable` step.
