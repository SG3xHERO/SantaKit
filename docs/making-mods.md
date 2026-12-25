# Making mods

The quickest start is the [3D Studio](https://santakit.projectnetworks.co.uk/studio/): build a weapon, ride, outfit, map or dance and save it. This page is for making the same files by hand, and for code. `.\santa studio` opens the Studio from this repository.

You need Windows, the game, and this repository. Open PowerShell in its folder.

## Your first mod

```powershell
.\santa new candy-cannon -Kind weapon
```

This makes `mods/candy-cannon`:

```
mod.json                      what the mod is called and what kind it is
weapons/candy-cannon.json     the weapon
```

Change some numbers and colours, then try it:

```powershell
.\santa run candy-cannon -Steps "give candy-cannon;dummy 8;attack 1;shot"
```

The game opens by itself, gives you the weapon, puts a practice Santa in front of you, attacks for a second and takes a picture. The path of the picture is in the output.

To play with it yourself, put it in your game:

```powershell
.\santa install candy-cannon
```

Then start the game. New mods are on by default. With **Reload mods when their files change** (Settings, SantaKit) you can keep the game open and see your changes when you copy files into the game's `Mods` folder.

Other kinds: `-Kind map`, `mode`, `rules`, `cosmetic`, `emote`, `music` and `code`.

## mod.json

```json
{
  "id": "candy-cannon",
  "name": "Candy Cannon",
  "version": "1.0.0",
  "author": "You",
  "category": "Weapons",
  "description": "What it does, in a sentence or two."
}
```

| | |
|---|---|
| `id` | the folder's name. Lower-case words with dashes. Never change it after sharing the mod |
| `category` | Weapons, Rides, Maps, Modes, Cosmetics, Gameplay, Visuals, Music, Utility or Libraries |
| `entry` | the `.dll` your code is built into. Leave it out if there is no code |
| `clientOnly` | `true` if the mod changes nothing for other players. It then also works on normal servers and is not sent to others |
| `requires` | ids of mods it needs, like `["better-presents"]` |

One mod can hold any number of weapons, maps, outfits and dances.

## Editors

Every JSON file made by `santa new` points at a schema, so VS Code completes names and underlines mistakes. SantaKit tells you about misspelled names too. `//` comments are fine everywhere except in `mod.json`.

## Models

Simple parts (box, ball, cylinder, capsule) are how the game itself looks, and they cost nothing to download. For anything else, export an `.obj` from Blender or Blockbench, put it and its `.mtl` in the mod's folder, and use `"model": { "obj": "models/cannon.obj" }`.

## Sharing

```powershell
.\santa pack candy-cannon
```

makes a zip in `dist/`. Others unpack it into the game's `Mods` folder. People who join your server get it automatically, up to 20 MB for one mod and 60 MB together.
