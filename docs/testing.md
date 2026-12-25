# Testing

`santa check` builds the mods and starts the game as far as the menu. It fails if a mod does not load.

`santa run` plays a script in a private match:

```powershell
.\santa run skateboard,north-pole-skatepark -Map north-pole-skatepark -Steps "goto 40 3 0;look -90;give skateboard;run 1;jump;wait 0.1;trick;shot flip"
```

Only the mods you name are on. Your own settings are not touched. The game opens on the second monitor if there is one, muted, and leaves your keyboard and mouse alone.

Afterwards you get errors, warnings, notes and screenshots, and a `report.json` with all of it. `-Json` prints that file. The exit code is 1 when something is wrong.

## Steps

Separate them with `;`. Times are in seconds.

| Step | |
|---|---|
| `wait 2` | |
| `shot name` | take a picture |
| `log` | note where everybody is, their health and weapon |
| `expect weapon candy-cannon` | fail if it is something else. Also `map id`, `alive 2` (how many Santas), `mode`, `round running`, `points`, `team`, `health`, `sky`, `other-weapon`, `other-emote`, `song`, `songs` (how many mods brought), `screen` (`match`, `menu`, `old-menu` or `loading`), `mouse` (`free` or `locked`), `problem`, `update` (a newer SantaKit, or `none`) |
| `give id` | hold a weapon or ride |
| `dummy 8` | practice Santa 8 metres ahead |
| `attack 1`, `walk 1`, `run 1`, `jump`, `trick` | hold that key for so long. Add `and` to go on with the next step at once: `run 2 and` |
| `goto x y z`, `look yaw pitch` | |
| `start` | start the round without the countdown |
| `map id` | change the map. Without an id, the original |
| `wear id`, `emote id` | |
| `set mod key value` | change one of a mod's settings, or one of `santakit` itself |
| `disable mod`, `enable mod` | |
| `leave`, `host map` | leave the match, and start one from the menu |
| `hide-mouse` | hide the mouse, as playing does, to see that it comes back |
| `menu page`, `close` | play, find, host, hostmods, mods, outfit, graphics, controls, sound; in a match also modes, players |
| `quality 0`, `bloom 1`, `window 0` | graphics |
| `song id` | play a song. Without an id, a random one |
| `mode id`, `finish` | change the mode, end the round |
| `say words`, `vote 2`, `score`, `board 1` | chat, vote, note the scores, show the scoreboard |
| `hurt 50` | lose health |
| `click x y` | click on the menu, from 0 0 (top left) to 1 1 |
| `net` | note the region and the ping |
| `scene` | note every object at the top of the scene |

Start with `menu-only` to stay in the main menu.

## With a second player

```powershell
.\santa run candy-cannon -Map frozen-lake `
  -Steps "start;goto 0 1 28;look 90;duel 8;give-other candy-cannon;wait 5;log" `
  -ClientSteps "start;wait 2;expect weapon candy-cannon;attack 0.5;log"
```

This starts the game twice. The second one has no mods, joins the first with its code and downloads everything, like a friend would. `give-other` and `duel 8` (put the other player 8 metres in front of you, face to face) work for the host.

This needs an internet connection, because players meet through the game's own servers.
