# SantaKit

SantaKit is a free add-on for [Long Live Santa!](https://store.steampowered.com/app/763410/). It bolts onto the game you own on Steam, makes it bigger, and lets anyone add to it.

![Backflips, the Ho Ho Howitzer, the Rocket Sleigh and dancing Santas](docs/images/santakit.gif)

You get four new maps, five new modes, seven weapons, four rides, bots, outfits, dances, new songs, a new menu and a new HUD. Every one of those is a mod, so you can switch it off, change it, or make your own.

## Install

1. Get **SantaKit-Setup.exe** from **[santakit.projectnetworks.co.uk](https://santakit.projectnetworks.co.uk)** or from [Releases](../../releases/latest).
2. Run it and press **Install SantaKit**. It finds the game in your Steam library.
3. Press **Play**.

![The SantaKit app](docs/images/app.jpg)

The app keeps SantaKit, itself and the 3D Studio up to date, adds mods from the website with one click, and can switch SantaKit off or take it out again.

Windows shows a small settings window the first time you play. Press **Play!** there. After that, graphics settings are in the game's menu.

<details><summary>Install without the app</summary>

1. Download `SantaKit-1.0.0.zip` from [Releases](../../releases/latest).
2. In Steam, right-click Long Live Santa! and choose **Manage > Browse local files**.
3. Unpack the zip there, next to `Long Live Santa.exe`, and start the game from Steam.

To play without SantaKit, delete `winhttp.dll` from that folder.

</details>

## Play with friends

Everyone needs SantaKit. One person hosts:

1. **Play > Host a match**, then pick a map and a mode.
2. Under **Mods in this match**, switch off whatever you don't want tonight. The host's choice counts for everybody.
3. Press **START**. Friends join from their Steam friends list, or with the code in the menu.

![Picking the mods for a match](docs/images/menu-mods.png)

If the host has a mod you don't have, the game shows you what it is, asks, and downloads it.

Want to try things alone first? **PLAY NOW** starts a match against bots.

| Key | |
|---|---|
| F1 | menu |
| T | chat |
| B (hold) | dances |
| Tab (hold) | scores |
| Right click | throw a snowball with empty hands, do a trick on the skateboard |
| F2 / F3 | one bot less / one bot more, for the host |

## What's in it

| | |
|---|---|
| **Modes** | Deathmatch, Naughty vs Nice, Last Team Standing, King of the Chimney, Advent Calendar |
| **Maps** | Rooftops, Toy Factory, North Pole Skatepark, Frozen Lake |
| **Weapons** | Candy Cane AK-47, Candy Cane Stake, Gingerbread Glock, Santa's Sack, Ho Ho Howitzer, Jingle Thunder Gun, Rainbow Reindeer |
| **Rides** | Skateboard, Rocket Sleigh, Polar Bear, Giant Snowball |
| **Gameplay** | Bots, Snowballs, Cookies and Milk, Blizzard, Better Presents, Fair Fight (new balance for the original weapons) |
| **Looks** | Santa's Wardrobe, Jolly Dances, North Pole Nights |
| **Music** | SantaKit Songs: Black Ice, Naughty List and Sleigh Bass |

| | |
|---|---|
| ![Rooftops](docs/images/rooftops.png) | ![Toy Factory](docs/images/toy-factory.png) |
| ![North Pole Skatepark](docs/images/skatepark.png) | ![Frozen Lake](docs/images/frozen-lake.png) |

SantaKit itself brings the menu, the HUD, chat, map votes, levels, changeable keys and graphics settings. It also cuts lag: the original game sends every match through a server in America, and SantaKit uses the one nearest to the host.

## Make a mod

### In the 3D Studio

![Building a sleigh in the Studio](docs/images/studio.jpg)

[Open the Studio in your browser](https://santakit.projectnetworks.co.uk/studio/), or from the SantaKit app to save straight into your game. Build weapons, rides, hats and maps out of blocks, seat Santa on your ride, and pose dances. It saves the same files this repository uses, so you can carry on by hand. Press **Put it on the website** to share.

### By hand

A weapon is one small file:

```json
{
  "type": "gun",
  "name": "Candy Cane AK-47",
  "ammo": 50,
  "delay": 0.1,
  "damage": 9
}
```

Weapons, rides, maps, outfits, dances, songs and rule changes need no code. Modes and everything else are C#. You need Windows and the game, nothing else to install.

```powershell
.\santa new candy-cannon -Kind weapon
.\santa install
```

**[Start here: make your first mod](docs/making-mods.md)**

- [JSON formats](docs/json.md)
- [Writing code](docs/code.md)
- [Testing](docs/testing.md)
- [How to contribute](CONTRIBUTING.md)
- [How releases are made](docs/releasing.md)

## Is it safe?

Mods made of JSON can't touch your PC. Mods with a `.dll` are programs, like any mod for any game, so only accept them from people you trust. SantaKit always asks first. More in [SECURITY.md](SECURITY.md).

## License

[MIT](LICENSE). Uses [BepInEx](https://github.com/BepInEx/BepInEx), see [THIRD-PARTY.md](THIRD-PARTY.md). This is a fan project and has nothing to do with Doborog.
