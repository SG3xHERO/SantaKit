# For AI agents

SantaKit is a mod framework for *Long Live Santa!* (Unity 5.6, Mono, .NET 3.5). You can build and test mods here without a person at the screen.

## The loop

```powershell
.\santa.cmd new candy-cannon -Kind weapon     # weapon, map, mode, rules, cosmetic, emote, music or code
.\santa.cmd check candy-cannon                # does it load? exit code 1 if not
.\santa.cmd run candy-cannon -Steps "give candy-cannon;dummy 8;attack 1;shot fired;log" -Json
```

`run` takes about 15 seconds. It prints the report and the paths of the screenshots. **Look at the screenshots.** "OK" only means there were no errors; it does not mean the thing looks or works right. Use `expect` steps for what you can check in numbers.

Games you start open on the second monitor, muted, without taking focus. Do not start more than about five at once, and never close a game you did not start.

## Where things are

| | |
|---|---|
| `mods/<id>/` | one mod: `mod.json`, content folders, `src/` for C# |
| `schemas/` | JSON schemas. The exact list of fields |
| `docs/json.md`, `docs/code.md` | how the formats and the API work |
| `docs/testing.md` | every step `run` knows |
| `src/SantaKit/` | the framework. `SantaMod.cs` is the API's front door, `Patches.cs` is every change to the game |
| `studio/` | the 3D editor, plain HTML and JavaScript. `santa studio` makes `data.js` from schemas, templates and mods |
| `app/` | the Windows app. `santa test` tests it on a made-up game folder |
| `tools/` | the `santa` command |
| `build/`, `dist/`, `mods/*/*.dll` | made by the tool, not in git |

## Rules

- Use JSON unless the idea needs code. `mods/frozen-lake` and `mods/candy-cane-ak` have none.
- C# 5 and .NET 3.5 only: no `$""`, `?.`, `nameof`, `out var`, expression-bodied members, tuples or `async`.
- The host decides damage, movement and rules. Everyone draws. The `///` comment on each method says where it runs. Damage goes through `Combat.Hurt`.
- Players tell the host something with `Ask`, and the host hears it in `ListenHost`. Nothing else can be trusted.
- To show something to everyone, `Send` a message and draw it in `Listen`. The sender gets it too, so do not draw it twice.
- Do not clean up what you added with `Add`, `Listen`, `PatchAll` or `Settings`; that happens by itself. Do clean up objects and events you made yourself, in `OnDisable`.
- `mod.json`'s `id` is the folder's name. Weapon, map and cosmetic ids must stay the same between versions.
- Do not copy anything from the game's files into this repository.
- After a change to `src/SantaKit`, run `check` with no names. After a change to messages or joining, also run a two-player test with `-ClientSteps`.

## Common mistakes

- Rounds: Santas stand still until a round runs. Steps that need one start it themselves, but `OnRoundStart` still waits for the real countdown. Use `wait 16` with two Santas or bots.
- `IsBot`, `IsPractice` and `Data<T>` exist only on the PC where they were set. For bots and practice Santas that is the host.
- Set a mode's numbers in its constructor, or in `OnStart` when they come from settings. Players get only `PointsToWin` and the clock from the host.
- +z is forward and y is up. Rides stand on y = 0. Things in the hand are held at 0, 0, 0.
- A ramp starts low at `at` and rises towards +z, before `yaw` turns it.
