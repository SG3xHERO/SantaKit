# Contributing

New mods, better maps, fixes and ideas are welcome. For something big, open an issue first.

## Where things are

| | |
|---|---|
| `mods/` | the mods that come with SantaKit, one folder each |
| `src/SantaKit/` | SantaKit itself |
| `templates/` | what `santa new` copies |
| `schemas/` | the rules for the JSON files. Editors use them to complete names |
| `tools/` | the `santa` command |
| `docs/` | guides |

In `src/SantaKit`, start with `SantaMod.cs` (what a mod can do), `Session.cs` (hosting and joining) and `Patches.cs` (every change to the game).

## Sending a change

1. Run `.\santa check`. It builds everything, starts the game and has to say OK.
2. If you can see or play it, run it with `.\santa run` and add a picture.
3. If it sends messages, or changes damage or movement, test it with a second player. [Testing](docs/testing.md) shows how.

Use your own models and sounds, or ones you are allowed to share. Don't add files from the game.

If a change breaks existing mods, raise `Kit.ApiVersion` and say so in the changelog.

The compiler that comes with Windows is an old one (C# 5), so `$"..."`, `?.` and `=>` members don't work.
