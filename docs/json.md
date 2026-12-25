# JSON formats

These tables are made from the files in [`schemas/`](../schemas). An editor like VS Code uses the same files to complete names and mark mistakes.

Positions are in metres: x is right, y is up, z is forward. Santa is about 4 high. Colours are `"#rrggbb"` or one of: red, white, green, gold, brown, ginger, black, grey, skin, ice, pink, blue, purple, orange, snow, cyan.

## Models

Used by weapons, cosmetics and `decor` in maps.

```json
"model": {
  "parts": [
    { "at": [0, 0, 0.5], "size": [0.3, 0.3, 1], "color": "red" },
    { "shape": "ball", "at": [0, 0.3, 0], "size": 0.4, "color": "gold" }
  ]
}
```

| | | |
|---|---|---|
| `scale` | number | Make everything bigger or smaller |
| `offset` | [x, y, z] | Move everything |
| `turn` | [x, y, z] | Turn everything, in degrees |
| `obj` | text | Path of an .obj in the mod's folder |

Every part:

| | | |
|---|---|---|
| `shape` | `box`, `ball`, `cylinder`, `capsule` |  |
| `at` | [x, y, z] | Middle of the part |
| `size` | x, y, z or a number | [x, y, z], or one number |
| `turn` | [x, y, z] | Degrees around x, y and z |
| `color` | colour | "#rrggbb" or a name |
| `glow` | true or false | Shines, and is see-through |

A cylinder's size is [width, height, width].

## Weapons and rides: `weapons/*.json`

Examples: [stake](../mods/candy-cane-stake/weapons/candy-cane-stake.json), [AK](../mods/candy-cane-ak/weapons/candy-cane-ak.json), [glock](../mods/gingerbread-glock/weapons/gingerbread-glock.json).

| | | |
|---|---|---|
| `type` | `melee`, `gun`, `projectile`, `ride` |  |
| `id` | text | Leave out to use mod-id/file-name |
| `name` | text | What players see |
| `hint` | text | Shown when picked up |
| `rarity` | `common`, `rare`, `epic`, `legendary` |  |
| `delay` | number | Seconds between attacks |
| `moveSpeed` | number | 1 is normal walking speed |
| `ammo` | whole number | Shots before it is gone. 0 never runs out |
| `drops` | true or false | False keeps it out of presents |
| `model` | see below | Built from simple parts, or read from an .obj file. +z points forward. |
| `damage` | whole number | Santas have 100 health |
| `sound` | text | shot, pop, boom, wind, sparkle, land, or the path of a 16-bit .wav |

### Melee

| | | |
|---|---|---|
| `reach` | number | how far |
| `angle` | number | degrees to each side |
| `push` | number |  |
| `lift` | number |  |
| `windUp` | number | seconds before it hits |
| `swingPitch` | number | sound, higher is faster |

### Gun

| | | |
|---|---|---|
| `range` | number |  |
| `spread` | number | 0 is perfectly straight |
| `recoil` | number |  |
| `tracer` | colour |  |
| `pellets` | whole number | shots at once, like a shotgun |

### Projectile

| | | |
|---|---|---|
| `recoil` | number |  |
| `shot` | see below | what flies |
| `speed` | number |  |
| `gravity` | number | 0 flies straight |
| `upward` | number | extra speed upward |
| `life` | number | seconds |
| `hitSize` | number |  |
| `blastRadius` | number | 0 does not explode |
| `blastDamage` | whole number |  |
| `blastPush` | number |  |
| `kick` | number | pushes the shooter back |
| `bounces` | true or false |  |
| `trail` | colour |  |
| `spin` | [x, y, z] | degrees a second |

### Ride

| | | |
|---|---|---|
| `seatHeight` | number | How high the rider sits |
| `jumpSpeed` | number | the game's own jump is about 14 |
| `ramDamage` | number |  |
| `ramSpeed` | number | slower than this does no damage |
| `ramReach` | number |  |
| `rolls` | true or false | on wheels: keeps its speed, rolls down slopes and up ramps |
| `tilts` | true or false | leans with the ground. True if left out |
| `pose` | see below | how the rider sits |

`pose` can have `seat`, `handLeft`, `handRight`, `footLeft` and `footRight`, each `[x, y, z]`, and `bodyTurn`, `headTurn`, `footLeftTurn` and `footRightTurn`, each `[x, y, z]` in degrees. Leave out what you do not need. It is easier to drag the hands and feet in the [Studio](https://santakit.projectnetworks.co.uk/studio/).

## Maps: `maps/*.json`

Example: [Frozen Lake](../mods/frozen-lake/maps/frozen-lake.json). A map replaces the whole level, so it needs its own floor.

| | | |
|---|---|---|
| `id` | text | Leave out to use mod-id/file-name |
| `name` | text | What players see |
| `description` | text | One line |
| `killHeight` | number | Santas below this die |
| `sky` | see below |  |
| `objects` | list |  |
| `spawns` | list | Where Santas start. At least 2, better 20 |
| `centrePresent` | [x, y, z] | The first present lands here |
| `presents` | list | Where the others land. At least 3, better 9 |

`spawns` and `presents` are lists of positions, circles, or both: `[ [0, 1, 5], { "circle": 20, "radius": 30 } ]`. Circles find the ground by themselves.

### Objects

| type | uses |
|---|---|
| `box` | `at` (middle), `size`, `yaw` or `turn` |
| `ramp` | `at` (middle of the low edge), `width`, `length`, `height`, `yaw`. Rises towards +z |
| `cylinder` | `at` (middle), `width`, `height`, `turn` |
| `ball` | `at` (middle), `size` |
| `tree`, `candycane` | `at` (foot), `height`; the cane also `yaw` |
| `gift` | `at` (foot), `size`, `color`, `ribbon` |
| `light` | `at`, `color`, `range`, `strength` |
| `neon` | `at`, `size`, `color`, `yaw`. A glowing bar you can walk through |
| `obj` | `at`, `file`, `scale`, `yaw`, `solid`. Your own model |
| `decor` | `at`, `yaw`, `model`. Made of parts, without collision |

Everything solid also takes `color` and `ground` (snow, dirt, ice, stone, wood or tree), except trees, canes and gifts.

Any object can be repeated: `"repeat": { "count": 8, "step": [4, 0, 0], "turnStep": 10 }`.

### Sky

`"sky": { "preset": "night" }`, or `day` or `sunset`. Everything else changes a part of the preset:

| | | |
|---|---|---|
| `top` | colour | "#rrggbb" or a name |
| `middle` | colour | "#rrggbb" or a name |
| `horizon` | colour | "#rrggbb" or a name |
| `below` | colour | "#rrggbb" or a name |
| `ambient` | colour | "#rrggbb" or a name |
| `sun` | colour | "#rrggbb" or a name |
| `fog` | colour | "#rrggbb" or a name |
| `sunStrength` | number |  |
| `sunAngle` | [x, y, z] |  |
| `fogAmount` | number | Try 0.002 to 0.01 |
| `stars` | true or false |  |
| `moon` | true or false |  |
| `aurora` | true or false |  |
| `snow` | true or false |  |

## Rules: `rules/*.json`

Changes the game's own numbers while the mod is on. Example: [Fair Fight](../mods/fair-fight/rules/fair-fight.json). If two mods change the same number, the one that was switched on last wins.

| | | |
|---|---|---|
| `health` | 1 to 1000 | Health at the start. Normally 100 |
| `moveSpeed` | 2 to 40 | Walking speed, in metres a second. Normally 12 |
| `jump` | 0 to 60 | Speed of a jump. Normally 18 |
| `sprint` | 1 to 4 | How many times faster running is. Normally 2 |
| `stamina` | 1 to 1000 | Stamina when rested. Normally 100 |
| `staminaDrain` | 0 to 500 | Stamina used by each second of running. Normally 40 |
| `staminaRegen` | 0 to 500 | Stamina back each second. Normally 15 |
| `punchDamage` | 0 to 1000 | Damage of the mittens. Normally 34 |
| `punchDelay` | 0.1 to 5 | Seconds between punches. Normally 0.8 |
| `swordDamage` | 0 to 1000 | Damage of the sword. Normally 60 |
| `swordDelay` | 0.1 to 5 | Seconds between swings. Normally 1 |
| `swordMoveSpeed` | 0.1 to 3 | Walking speed with a sword. 1 is normal. Normally 0.75 |
| `crossbowDelay` | 0.1 to 5 | Seconds between shots. Normally 1.5 |
| `crossbowMoveSpeed` | 0.1 to 3 | Walking speed with a crossbow. 1 is normal. Normally 0.6 |
| `reindeerDamage` | 0 to 1000 | Damage of the antlers. Normally 90 |
| `reindeerMoveSpeed` | 0.1 to 5 | Speed on a reindeer. 1 is walking |
| `reindeerSprint` | 1 to 5 | How many times faster a charging reindeer is. Normally 2.7 |
| `reindeerStaminaDrain` | 0 to 500 | Stamina used by each second of charging. Normally 30 |
| `crossbowDamage` | 0 to 1000 | Damage of a bolt. Normally 25 |
| `crossbowSpeed` | 20 to 600 | Speed of a bolt. Normally 500 |
| `crossbowAmmo` | 1 to 999 | Bolts in a crossbow from a present. Normally 15 |
| `gravity` | -120 to -5 | Pull downwards, less than 0. Normally -39.82 |
| `presentSeconds` | 2 to 120 | Seconds between presents. Normally 20 |

## Cosmetics: `cosmetics/*.json`

| | | |
|---|---|---|
| `slot` | `suit`, `trim`, `hat`, `face`, `back`, `trail` |  |
| `id` | text | Leave out to use mod-id/file-name |
| `name` | text | What players see |
| `color` | colour | suit, trim, trail. |
| `model` | see below | Built from simple parts, or read from an .obj file. +z points forward. |
| `rainbow` | true or false | trail |
| `size` | number | trail |
| `rise` | number | trail |
| `life` | number | trail: seconds |

`suit` and `trim` (beard and fur) are a `color`. `hat`, `face` and `back` are a `model`. `trail` uses the rest. Zero is the top of the hat's brim, the middle of the face, or the middle of the body, whose back is at z = -0.6.

## Songs: `music/*.json`

| | | |
|---|---|---|
| `id` | text | Leave out to use mod-id/file-name |
| `name` | text | What players see |
| `file` | text | Path of an .ogg or a 16-bit .wav. An .ogg is about ten times smaller |
| `for` | `match`, `menu` or `both` | both if left out |

The song joins the game's own, which picks one at random for every round. Make it loop, and share only music you may share. Put `"clientOnly": true` in `mod.json`: everybody chooses their own songs.

## Emotes: `emotes/*.json`

| | | |
|---|---|---|
| `id` | text | Leave out to use mod-id/file-name |
| `name` | text | What players see |
| `bpm` | number | Beats a minute |
| `beats` | number | Length before it repeats |
| `music` | text | Path of a 16-bit .wav |
| `tune` | whole number | Which built-in tune to play without a music file |

Each frame has a `beat`, starting at 0, and any of `root`, `body`, `handLeft`, `handRight`, `footLeft`, `footRight` (positions) and `turn`, `bodyTurn`, `headTurn` (degrees). Hands rest at [-1.1, 0.4, 0.4] and [1.1, 0.4, 0.4]. Movement between frames is filled in, and the last one flows back into the first.
