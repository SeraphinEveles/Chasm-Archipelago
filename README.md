# Chasm - Archipelago world

An [Archipelago](https://archipelago.gg) multiworld implementation for **Chasm** (Steam, Windows): an apworld, a mod that
connects the game to a multiworld, and an item tracker for PopTracker. The mod changes the game in memory while it runs, so the
game's own files are never edited. Starting Chasm from Steam still gives you the normal game.

**Version 1.1.0.** Please report any problems as issues.
Tested with Archipelago 0.6.8 and version 1.113 of the game from Steam. Two seeds have been played from start to finish. What is
new in this version has had little time in the real game so far: Gear Quality, the quest hints and the Bird Hat check.

## What is randomized

**Checks** (118 with the default options, up to 200)

- **113 always:** chests, gem chests, journals, upgrade pedestals, the Bird Hat, bosses and minibosses, rescued townsfolk, the four arena
  wins and Duncan's gift. The number of arena wins can be lowered.
- **Boss chests** (5, on by default): the chests that bosses normally only leave after a fight without damage.
- **Bestiary** (71, optional): unlocking the entry of each regular enemy.
- **Quests** (11, optional): finishing each villager's quest.

**Items**

- **Movement upgrades and keys:** Spiked Gloves, Shin Guards, Climbing Gear, Parachute, Winged Boots, Diving Gear, Lantern,
  Shovel, Black Feather, Ulak Pendant, Shadow Gem and two Light Stones.
- **Eleven villagers.** Rescuing one sends a check. They only move to town, with their shop and quest, once you receive them.
- **Gear, potion recipes, quest items, and HP and MP boosts.**
- **Filler:** gold, food, potions, ingots, gems, and blessings like those of the shrines. Part of it can be traps.

**Goal:** defeat X'uta Ulak. That takes the Climbing Gear, Winged Boots, Lantern and Shadow Gem.

The map is one of 300 that the logic was checked against, picked by the seed.

## Options

| Option | What it does | Default |
|---|---|---|
| `boss_chests` | Bosses always leave their chest, and it is a check | On |
| `arena_checks` | How many of the four arena wins are checks, 0 to 4 | 4 |
| `quest_checks` | Villagers' quests are checks | Off |
| `bestiary_checks` | Bestiary entries are checks | Off |
| `bestiary_kills` | Kills needed for an entry, 1 to 15 | 1 |
| `enemy_drops` | Vanilla, by area or full chaos | Vanilla |
| `drop_rate` | How often enemies drop items, 100 to 1000 percent | 100 |
| `gear_quality` | How often gear is blue or yellow, with bonus stats: normal, often, always or always yellow | Normal |
| `xp_multiplier` | Experience, 50 to 500 percent | 100 |
| `gold_multiplier` | Gold you pick up, 50 to 500 percent | 100 |
| `mp_regen` | MP that comes back per minute, 0 to 120 | 0 |
| `potion_duration` | Time of Strength, Time, Sight and Speed Potions, 100 to 1000 percent | 100 |
| `blessing_duration` | Seconds a blessing lasts, 30 to 600. Blessings of the same kind add up | 120 |
| `respawn_in_town` | Dying takes you back to town instead of loading your save | On |
| `movement_speed` | 100 to 200 percent. Never expected by logic | 100 |
| `enemy_health_bars` | Always shows enemies' health, like the White Mask | Off |
| `skip_intro` | Start in town | Off |
| `reveal_map` | Shows all rooms of an area once you enter it | Off |
| `instant_text` | Dialogue appears all at once | Off |
| `no_hard_landing` | No pause after a long fall | Off |
| `trap_percentage` | How much of the filler is traps | 0 |
| `trap_types` | Poison, web, weakness, warp, curse | All |
| `death_link` | Dying is shared with other players | Off |

The YAML is in `examples/Chasm.yaml`, and a player guide is in `chasm/docs/`.

## Requirements

- Archipelago 0.6.8 or newer.
- Chasm 1.113 from Steam, on Windows.

The apworld and the mod contain no game files.

## Install

Download the files from the [releases page](https://github.com/SeraphinEveles/Chasm-Archipelago/releases).

1. Double-click `chasm.apworld`, or put it in the `custom_worlds` folder of your Archipelago install. Restart the Launcher.
2. Extract `ChasmAP-mod.zip` into the Chasm folder, so that `ChasmAP.exe` and `0Harmony.dll` sit next to `Chasm.exe`. In
   Steam: right-click Chasm, Manage, Browse local files.
3. Copy `Chasm.yaml` to your `Players` folder, edit it, and generate a game as usual.

Don't update the apworld or the mod in the middle of a multiworld. Finish it on the version it was generated with.

To remove the mod, delete `ChasmAP.exe`, `0Harmony.dll`, `LICENSE-Harmony.txt` and the files that start with `ChasmAP-` from the
Chasm folder.

## Play

1. With Steam running, start `ChasmAP.exe`.
2. Enter the server address with its port, your slot name and any password, and press **Connect and play**.
3. Start a **new game** in an empty save slot. To continue later, connect again and load that save.

Press **F7**, or both controller sticks together, to warp to town for free. Use it whenever you are stuck.

If the connection drops, keep playing: checks are kept in your save and sent when it comes back. Save at a campfire before you
quit. The mod shows items as they arrive. Use the Archipelago Text Client for chat and hints.

Windows may warn about `ChasmAP.exe`, because it is not signed. If something goes wrong, please attach `ChasmAP-log.txt` from the
Chasm folder to your report.

## Trackers

- **PopTracker:** download `chasm-poptracker.zip` from the newest tracker release on the
  [releases page](https://github.com/SeraphinEveles/Chasm-Archipelago/releases) and put it in the `packs` folder of
  [PopTracker](https://poptracker.github.io). Load it, click "AP" at the top and connect with your slot name. It is only an item
  tracker: it shows items, villagers and defeated bosses. There is no map, because the map is different in every seed.
  PopTracker offers new versions of the pack when you load it.
- **Universal Tracker** works, and doesn't need your yaml. Checks that only hold filler are gray.

## Build

- `python tools/build.py` writes `dist/chasm.apworld`. You can also use the Archipelago Launcher's "Build APWorlds" tool.
- `mod/build.sh "<Chasm folder>"` builds `dist/ChasmAP.exe` with Mono. It needs your own copy of the game to compile against.

How the game, the mod and the logic work is in [TECHNICAL_REFERENCE.md](TECHNICAL_REFERENCE.md).

## Changelog

See the `changelog/` folder.

## AI disclosure

This project was made with the help of AI. The Claude AI assistant by Anthropic helped analyze the game and write the world, the
mod, the tracker, the documentation and the changelogs. The work was directed, tested in the game and approved by the project
owner. Not every option has been tested on every setup, so please report problems as issues.

## Credits

- [Harmony](https://github.com/pardeike/Harmony) by Andreas Pardeike, used under the MIT license, makes the changes in memory.
  Its license and those of the libraries inside it are in `mod/LICENSE-Harmony.txt`.
- The Archipelago logo © 2022 by Krista Corkos and Christopher Wilson, licensed under
  [CC BY-NC 4.0](http://creativecommons.org/licenses/by-nc/4.0/). The mod shows a scaled-down version of it.

## License

The code and documentation in this repository are released under the [MIT License](LICENSE), except Harmony and the Archipelago
logo in `mod/ApIcon.cs`, which keep their own licenses. The license does not cover the game or anything from it: Chasm belongs to
Bit Kid, Inc.

## Notes

This is a fan project. It is not made by, affiliated with or endorsed by Bit Kid, Inc. or the Archipelago project. Archipelago is
open source; see [archipelago.gg](https://archipelago.gg). The optional tracker pack shows pictures of items, villagers and
bosses from the game, which belong to Bit Kid, Inc.
