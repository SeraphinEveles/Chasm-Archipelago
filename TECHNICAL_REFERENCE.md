# Technical reference

How Chasm works as far as this project needs it, how the mod hooks into it, and what the logic is based on. Everything here is for
version 1.113 of the Windows version from Steam (app 312200).

## Contents

- [The game](#the-game)
- [How the mod starts](#how-the-mod-starts)
- [Hooks](#hooks)
- [Check keys](#check-keys)
- [Save flags](#save-flags)
- [Slot data](#slot-data)
- [Maps](#maps)
- [Logic](#logic)
- [Enemies, bestiary and drops](#enemies-bestiary-and-drops)
- [Quests](#quests)
- [Items without a chest](#items-without-a-chest)
- [IDs](#ids)
- [Every check and what it needs](#every-check-and-what-it-needs)

## The game

Chasm is a .NET program (x64, FNA). `Chasm.exe` holds the game and `bitkid.common.dll` its engine. Neither is obfuscated.

- **Rooms.** `OverWorldManager.RoomInstances` holds every room of the generated map. Rooms with a positive ID are fixed and are on
  every map. Rooms with a negative ID are generated and move around inside their stretch.
- **Props** (chests, levers, doors) get new IDs on each map. `RoomInstance.IdTranslations` leads back to the ID in the room's
  template, which never changes.
- **Progress** is in `WorldSaveState.Variables`, a dictionary of names and numbers in the save. An upgrade such as
  `pu_walljump` is a flag there, and so are bosses (`wendigo`) and rescued villagers (`rescued_ash`).
- **Scripts** call methods by name and take the first match, so they depend on the order in which .NET lists methods.

## How the mod starts

`ChasmAP.exe` sets the Steam app ID, loads `Chasm.exe` into its own process, shows the connection window, applies its hooks with
Harmony and then calls the game's normal entry point. Nothing is written to the game's files. The mod's own files are:

| File | Content |
|---|---|
| `ChasmAP-log.txt` | What happened since the last start: rooms, checks, items, errors |
| `ChasmAP-server.txt` | The last server and slot name. The password is not kept |
| `ChasmAP-effects.txt` | How many traps and blessings a seed has already set off, so that loading an older save doesn't repeat them |

- **Small functions are hooked first.** Hooking a function makes .NET compile it, and it may copy a tiny function that is not hooked
  yet right into it. `GetValue` and `HasACC` are such functions.
- **Harmony can change the order in which .NET lists methods**, which made the game's scripts pick the wrong `CameraShake` and crash.
  The hook on `GetMethodInfoByName` restores the original order.
- **Every hook is guarded.** An error is logged once and the game goes on.
- The network client (`ApClient.cs`) runs on its own thread. Everything that touches the game runs in `World.Update`.

## Hooks

| Function | Why |
|---|---|
| `WorldSaveState.SetVarible`, `GetValue`, `GetVarible`, `GetBoolValue`, `GetBoolVarible` | Notice bosses, rescues and quests, and keep "rescued" apart from "in town" |
| `RoomInstance.Activate` | Upgrades lying in a room depend on their check, not on whether you own them. Also wakes you in town |
| `TreasureChest.Activated`, `SpawnTreasure`; `GemChest.Activated`, `SpawnTreasure`; `Journal.Activated` | Checks, and holding up what they held |
| `Pickup.Initialize`, `PlayerPickup`; `TempleGem.Update` | Upgrade pedestals, the Bird Hat and the Shadow Gem |
| `Player.AddItem`, `Conversation.Finish` | Keep a villager's normal reward back, notice finished quests, and show the quest hints |
| `WorldSaveState.IntializeWorldData` | A new game gets the seed's map and settings |
| `WorldSaveState.KilledEnemy` | Bestiary checks |
| `BossRoom.Intialize`, `BossKilled` | Boss chests |
| `Enemy.TryDrop`, `Enemy.Draw` | Drop rate and health bars |
| `Player.AddExperience`, `AddGold`, `Update`, `GetAttemptedHorizontalSpeed`, `HasACC` | XP, gold, MP regeneration, speed and landing |
| `Player.UpdateMovement` | Falling as fast as you move |
| `Player.RareDropRoll`, `Item.MakeRare` | Gear quality |
| `Potion.Use`, `StatusEffectManager.Add`, `AddBuff` | Potion time, stacking blessings |
| `Player.AddHP`, `Item.Use`, `Savepoint`, `Fountain` and `Shrine.Activated` | Curse Trap: no healing, and what lifts it |
| `MenuManager.ShowDied`, `Player.Kill` | Respawning in town, DeathLink |
| `MapMenu.InitializeSubArea`, `DrawBackgrounds`; `DialogueMenu.Update` | Revealed map, instant text |
| `MessageDisplayer.AddStatusMessage`, `AddGoldMessage` | Messages |
| `World.Update` | Items, messages, F7 |
| `ReflectionHelper.GetMethodInfoByName` | See above |

Some details that are easy to get wrong:

- **Opening a chest locks the controls**, and only the end of the "hold the item up" animation unlocks them. So the animation always
  plays, with a picture in place of the item.
- **Boss chests** get a new ID each time the game starts. The mod gives them a fixed one, so that opened ones stay open.
- **Refreshing a running strength buff** writes to the wrong slot in the game when other effects run too, and can overwrite one of
  them. The mod corrects that in Archipelago games.
- **Respawning** replaces the game over screen with the room change that the Warp Scroll uses. Bosses and the arena reset when you
  leave their room, as they do with the scroll. HP comes back only once the town loads, so nothing can hit you in between.
- **Falling** uses the plain walking speed in the normal game, whatever bonuses you have, so a fast jump slowed down on the way
  down. In Archipelago games it uses the speed you move at.
- **The revealed map** is only drawn. Rooms are never marked as explored, so exploration percent and achievements are not affected.

## Check keys

The mod names each check with a key that is the same on every map. A finished check is kept in the save as `ap:<key>`.

| Key | Check |
|---|---|
| `chest:<room>:<prop>`, `gem:...`, `journal:...` | In a fixed room, with the template's ID of the prop |
| `chest:s<stretch>:main` or `:special` | In a generated stretch. A stretch is recognized by the fixed rooms at its ends, listed in `Tables.cs`. "Special" is a platforming, throwing or story room |
| `chest:<room>:drop` | Boss chest |
| `upgrade:<item>` | Upgrade pedestal |
| `boss:<flag>` | Boss or miniboss |
| `rescue:<name>` | Rescued villager |
| `arena:<1-4>` | Arena win |
| `floor:birdhat` | The Bird Hat, which a room script drops in a dark room of the Mines |
| `gift:shovel` | Duncan's gift |
| `quest:<flag>` | Finished quest |
| `bestiary:<class>` | Bestiary entry |

## Save flags

Settings are copied into the save when a new game starts, so a save keeps its rules without a connection.

| Flag | Meaning |
|---|---|
| `apgame` | Hash of the seed name, team and slot. A save only works with its own multiworld |
| `apitems` | How many received items were handed out. An older save gets the missing ones again |
| `apvillagers` | Villagers are items |
| `apbosschests`, `aparenaoff`, `apquests` | Which groups are checks. `aparenaoff` counts the arena wins that are not |
| `apbestiary`, `apspecial` | Kills needed for an entry, and whether the 13 rare enemies are checks |
| `apxp`, `apgold`, `apdroprate`, `appotions`, `apspeed`, `apmpregen` | Multipliers in percent, and MP per minute |
| `apgear` | Gear quality plus 1. 0 is a seed from before the option |
| `apfloor` | The Bird Hat is a check |
| `aprespawn`, `apmap`, `aptext`, `aplanding`, `aphealthbars` | Options that are on |

## Slot data

`protocol` is raised when an older mod could not play a seed properly. The mod accepts 1 to 8 and refuses anything newer.

| Protocol | Added |
|---|---|
| 2 | Base game |
| 4 | Boss chests |
| 5 | Fewer than four arena checks |
| 6 | Quest checks |
| 7 | Bestiary checks with the 13 rare enemies |
| 8 | The Bird Hat check. Every seed from 1.1.0 on |

The rest is `map_seed`, `drops` (enemy class to uncommon item and rate, rare item and rate) and one entry per option.
Universal Tracker rebuilds the world from this, which is why it needs no yaml.

## Maps

The game builds its map from a seed number. The world picks one of 300 seeds (`MAP_SEEDS` in `chasm/data.py`) for which every
check was confirmed to exist and its requirements were worked out. A requirement in the table below holds on all 300.

Skipping the intro doesn't change the map.

## Logic

The requirements were computed, not written by hand:

1. **Movement.** For every room, a solver tried each set of upgrades with the game's own movement values: jump and wall jump arcs,
   double jump, slide, ledge grab, parachute, swimming, ladders and moving platforms. The result is which door or prop can be reached
   from which door, with which upgrades.
2. **Routes.** The rooms of each of the 300 maps were joined into one graph with these results, plus everything that blocks a way.
   Each check gets the sets of items that are enough on every map.
3. **Real play.** A complete run was replayed against the graph from its log. It explains 921 of 923 room changes. The other two
   used wall jumps with the Parachute, which logic doesn't ask for.

What blocks a way:

| Obstacle | Opens with |
|---|---|
| Shortcut hub doors | Coming through from the far side. In the hub they are just closed |
| The boulder before the Mines hub | The plunger on the hub's side |
| Gardens dark gate | A lever in a dark room, so the Lantern. This is the way to the Temple |
| Dark rooms | Nothing can be used in them without the Lantern. Walking through is possible |
| Dark Catacombs altar | Black Feather |
| Temple gate | Ulak Pendant, worn |
| Magma gate | Shadow Gem |
| Portals | Reaching them once. The one in the Mines works from the start |
| Keep closing gate | Slowing time, so Ash and the Time Potion Recipe |
| Sword of Light gate | Both Light Stones |

Rules on top of that:

- Wall jumps with the Winged Boots are normal climbing. The Parachute counts after a wall jump only if you also have the Winged Boots.
  It can be opened once until you land, hang, swim or climb.
- The arena fights are far above their area. The first two are expected with the Temple, the other two with Magma.
- Extra movement speed, potions other than the Time Potion, and F7 are never expected.

## Enemies, bestiary and drops

- **An entry unlocks** after 4 to 14 kills in the normal game. The mod sets the number from the options for every regular enemy.
- **58 enemies are on all 300 maps** and can hold progression.
- **13 are special:** Spider, Meatman, Fly Pod, Fly, Zombie Hand, Vine Crawler, Thorn Plant, Golem, Grilla, Ghost Worker, Royal
  Guard, Ladori Priest and Fire Crawler. They are excluded locations, so they hold filler or traps. If a map lacks one, the game
  unlocks its entry at the start, and the mod sends that check at once.
- **Drop rates** are classes from 1 (often) to 8 (rare). Drop Rate gives an enemy more tries when it dropped nothing: 250 percent is
  one more try, and half of the time another.
- **Blue and yellow gear** comes from `RareDropRoll`, about 1 in 12 without Luck, and `MakeRare`, 1 in 5 of them yellow. "Often" rolls
  three times. Gear from the multiworld is rolled when you receive it. Upgrades and other required items never are.
- **Shuffled drops** are stored in the slot data and put into the game's own table, so the bestiary shows them.

## Quests

Finishing a quest is noticed by the flag its conversation sets. Small rewards, such as gold and shop stock, stay as they are. The
five unique ones are in the item pool instead.

| Villager | Flag | Wants | Unique reward |
|---|---|---|---|
| Dom | `blacksmith_hammer` | Forging Hammer | |
| Narina | `crone_crystalball` | Book of Incantations | |
| Ethel | `innkeeper_flour` | 3 Flour Bags from crates in the Catacombs, Gardens and Keep | |
| Wynn | `wynn_cards` | Deck of Cards | |
| Duncan | `duncan_stashes` | 3 Secret Stashes | |
| Rupert | `rupert_toy` | Knight Figurine | Mana Ring |
| Ash | `ash_recipes` | All 8 recipes | |
| Jinx | `jinx_thieves` | Felix's Pocketwatch and Drake's Glass Eye | Magic Charm |
| Kade | `hunter_meat` | 4 Venison | Hunting Sword |
| Grant | `grant_platinum` | 3 Platinum Ingots | Secret Detector |
| J.Q. | `minemanager_allrescued` | All 11 villagers in town | Lion Ring |

With shuffled drops, at least one enemy that is on every map always drops Venison often, and one drops Platinum. After you talk to
Kade or Grant, the mod shows up to three of these enemies and their areas.

## Items without a chest

- **Blessings** give the shrines' buffs. The same kind adds its time to what is left. A shrine never shortens a longer blessing.
- **Poison Trap** takes at most about a third of your health and can't kill. **Web Trap** tangles you. **Weakness Trap** lowers
  strength for a minute. **Warp Trap** sends you to town. **Curse Trap** blocks healing for a minute, until a campfire, fountain,
  healing shrine or Antidote.
- They wait until you can move, and happen once per seed.

## IDs

| Range | Content |
|---|---|
| 312200001 to 312200112 | Items |
| 312210001 to 312210112 | Checks that are always there |
| 312210113 to 312210170 | Bestiary |
| 312210171 to 312210175 | Boss chests |
| 312210176 to 312210186 | Quests |
| 312210187 to 312210199 | Bestiary, filler only |
| 312210200 | Bird Hat Room, always there |

New ones are only ever added at the end.

## Every check and what it needs

"or" separates sets of items. Each set is enough on its own.

### Town

| Check | Needs |
|---|---|
| Tavern Loft Chest | Princess |
| Duncan's Gift | Duncan |

### Mines

| Check | Needs |
|---|---|
| Hammer Chest | Shin Guards |
| Slide Hall Chest | Nothing |
| Buried Stash 1 | Shovel |
| Officer's Sword Chest | Climbing Gear |
| Tonic Recipe Chest | Nothing |
| Strength Recipe Chest | Shovel |
| Knight Figurine Chest | Spiked Gloves, Winged Boots **or** Climbing Gear, Winged Boots |
| Lantern Cache Chest | Shin Guards |
| Buried Stash 2 | Shovel |
| Tunnel Chest 1 | Climbing Gear **or** Spiked Gloves, Winged Boots |
| Tunnel Chest 2 | Shin Guards |
| Tunnel Chest 3 | Climbing Gear **or** Spiked Gloves, Winged Boots |
| Platforming Chest 1 | Shovel |
| Tunnel Chest 4 | Climbing Gear **or** Spiked Gloves, Winged Boots |
| Platforming Chest 2 | Winged Boots **or** Spiked Gloves |
| Shaft Gem Chest | Nothing |
| Elevator Gem Chest | Nothing |
| Story Room Journal | Nothing |
| Side Room Journal | Nothing |
| Tunnel Journal | Nothing |
| Lantern Pedestal | Shin Guards |
| Bird Hat Room | Lantern |
| Defeat Cave Troll | Nothing |
| Defeat Wendigo | Nothing |
| Rescue Basden | Nothing |
| Rescue Narina | Nothing |
| Rescue Duncan | Winged Boots **or** Spiked Gloves |
| Rescue Wynn | Nothing |

### Catacombs

| Check | Needs |
|---|---|
| Deep Shaft Chest | Spiked Gloves, Shin Guards **or** Shin Guards, Climbing Gear, Winged Boots |
| Longsword Chest | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Antidote Recipe Chest | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Gold Crown Chest | Spiked Gloves, Climbing Gear **or** Climbing Gear, Winged Boots |
| Light Stone Chest | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Tunnel Chest 1 | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Tunnel Chest 2 | Spiked Gloves, Climbing Gear, Black Feather **or** Climbing Gear, Winged Boots, Black Feather |
| Tunnel Chest 3 | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Tunnel Chest 4 | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Tunnel Chest 5 | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Mural Journal | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Hub Journal | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Deep Shaft Journal | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Tunnel Journal | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Spiked Gloves Pedestal | Nothing |
| Parachute Pedestal | Spiked Gloves, Climbing Gear, Black Feather **or** Climbing Gear, Winged Boots, Black Feather |
| Defeat Bone Devil | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Defeat Bone Worm | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Rescue Ash | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Rescue Dom | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Find Felix | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Rescue Jinx | Spiked Gloves, Climbing Gear **or** Climbing Gear, Winged Boots |

### Gardens

| Check | Needs |
|---|---|
| Deck of Cards Chest | Spiked Gloves, Climbing Gear **or** Climbing Gear, Winged Boots |
| Branch Chest | Spiked Gloves, Winged Boots **or** Spiked Gloves, Shin Guards **or** Climbing Gear, Winged Boots |
| Falchion Chest | Spiked Gloves, Winged Boots **or** Spiked Gloves, Shin Guards **or** Climbing Gear, Winged Boots |
| Speed Recipe Chest | Spiked Gloves, Winged Boots, Diving Gear **or** Spiked Gloves, Shin Guards, Diving Gear **or** Climbing Gear, Winged Boots, Diving Gear |
| High Potion Recipe Chest | Spiked Gloves, Winged Boots **or** Spiked Gloves, Shin Guards **or** Climbing Gear, Winged Boots |
| Sword Hat Chest | Climbing Gear, Winged Boots **or** Spiked Gloves, Parachute, Winged Boots **or** Spiked Gloves, Shin Guards, Parachute |
| Tunnel Chest 1 | Climbing Gear, Winged Boots **or** Spiked Gloves, Shin Guards, Lantern **or** Spiked Gloves, Shin Guards, Parachute, Winged Boots |
| Tunnel Chest 2 | Spiked Gloves, Shin Guards, Lantern **or** Climbing Gear, Winged Boots, Lantern |
| Tunnel Chest 3 | Spiked Gloves, Shin Guards **or** Climbing Gear, Winged Boots |
| Tunnel Chest 4 | Spiked Gloves, Shin Guards **or** Climbing Gear, Winged Boots |
| Branch Gem Chest | Climbing Gear, Winged Boots **or** Spiked Gloves, Shin Guards, Climbing Gear |
| Tall Branch Gem Chest | Spiked Gloves, Winged Boots, Lantern **or** Spiked Gloves, Shin Guards, Lantern **or** Climbing Gear, Winged Boots, Lantern |
| Prophecy Room Journal | Spiked Gloves, Winged Boots **or** Spiked Gloves, Shin Guards **or** Climbing Gear, Winged Boots |
| Branch Journal | Spiked Gloves, Winged Boots, Lantern **or** Spiked Gloves, Shin Guards, Lantern **or** Climbing Gear, Winged Boots, Lantern |
| Drake's Journal | Climbing Gear, Winged Boots **or** Spiked Gloves, Parachute, Winged Boots |
| Climbing Gear Pedestal | Climbing Gear, Winged Boots **or** Spiked Gloves, Winged Boots, Lantern **or** Spiked Gloves, Parachute, Winged Boots **or** Spiked Gloves, Shin Guards, Lantern |
| Defeat Dire Wasp | Spiked Gloves, Winged Boots **or** Spiked Gloves, Shin Guards **or** Climbing Gear, Winged Boots |
| Defeat Titan | Climbing Gear, Winged Boots **or** Spiked Gloves, Winged Boots, Lantern **or** Spiked Gloves, Parachute, Winged Boots **or** Spiked Gloves, Shin Guards, Lantern |
| Rescue Princess | Climbing Gear, Winged Boots, Diving Gear **or** Spiked Gloves, Shin Guards, Climbing Gear, Diving Gear |
| Rescue Kade | Climbing Gear, Winged Boots **or** Spiked Gloves, Winged Boots, Lantern **or** Spiked Gloves, Parachute, Winged Boots **or** Spiked Gloves, Shin Guards, Lantern |
| Rescue Ethel | Spiked Gloves, Winged Boots **or** Spiked Gloves, Shin Guards **or** Climbing Gear, Winged Boots |

### Keep

| Check | Needs |
|---|---|
| Trell's Bedroom Chest | Climbing Gear, Winged Boots |
| Storeroom Chest | Spiked Gloves, Climbing Gear **or** Climbing Gear, Winged Boots |
| Belltower Chest | Spiked Gloves, Climbing Gear **or** Climbing Gear, Winged Boots |
| Knight Sword Chest | Spiked Gloves, Climbing Gear **or** Climbing Gear, Winged Boots |
| Sword of Light Chest | Spiked Gloves, Climbing Gear, Parachute, Light Stone x2 **or** Climbing Gear, Parachute, Winged Boots, Light Stone x2 |
| Time Recipe Chest | Climbing Gear, Winged Boots |
| Flambard Chest | Climbing Gear, Parachute, Winged Boots |
| Trell's Second Bedroom Chest | Climbing Gear, Winged Boots |
| Tunnel Chest 1 | Spiked Gloves, Climbing Gear **or** Climbing Gear, Winged Boots |
| Tunnel Chest 2 | Climbing Gear, Winged Boots |
| Tunnel Chest 3 | Spiked Gloves, Climbing Gear, Parachute **or** Climbing Gear, Parachute, Winged Boots |
| Tunnel Chest 4 | Spiked Gloves, Climbing Gear **or** Climbing Gear, Winged Boots |
| Closing Gate Chest | Spiked Gloves, Climbing Gear, Ash, Time Potion Recipe **or** Climbing Gear, Winged Boots, Ash, Time Potion Recipe |
| Branch Gem Chest | Climbing Gear, Winged Boots |
| Tunnel Gem Chest | Climbing Gear, Winged Boots |
| Ankaro's Lab Journal | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Library Journal (upper) | Spiked Gloves, Climbing Gear, Parachute **or** Climbing Gear, Parachute, Winged Boots |
| Library Journal (lower) | Spiked Gloves, Climbing Gear, Parachute **or** Climbing Gear, Parachute, Winged Boots |
| Arena Win 1 | Climbing Gear, Winged Boots, Lantern, Ulak Pendant |
| Arena Win 2 | Climbing Gear, Winged Boots, Lantern, Ulak Pendant |
| Arena Win 3 | Climbing Gear, Winged Boots, Lantern, Ulak Pendant, Shadow Gem |
| Arena Win 4 | Climbing Gear, Winged Boots, Lantern, Ulak Pendant, Shadow Gem |
| Shin Guards Pedestal | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Defeat Death Knight | Spiked Gloves, Climbing Gear, Parachute **or** Climbing Gear, Parachute, Winged Boots |
| Defeat King Trell | Climbing Gear, Winged Boots |
| Rescue Grant | Climbing Gear, Winged Boots |
| Rescue Rupert | Spiked Gloves, Climbing Gear, Parachute, Shovel **or** Climbing Gear, Parachute, Winged Boots, Shovel |

### Temple

| Check | Needs |
|---|---|
| Sight Recipe Chest | Climbing Gear, Winged Boots, Lantern, Ulak Pendant |
| Scimitar Chest | Climbing Gear, Winged Boots, Lantern, Ulak Pendant |
| Tunnel Chest 1 | Climbing Gear, Winged Boots, Lantern, Ulak Pendant |
| Tunnel Chest 2 | Climbing Gear, Winged Boots, Lantern, Ulak Pendant |
| Tunnel Chest 3 | Climbing Gear, Winged Boots, Lantern, Ulak Pendant |
| Winged Boots Pedestal | Climbing Gear, Winged Boots, Lantern, Ulak Pendant **or** Spiked Gloves, Shin Guards, Climbing Gear, Lantern, Ulak Pendant |
| Shadow Gem Pedestal | Climbing Gear, Winged Boots, Lantern, Ulak Pendant |
| Defeat Chimera | Climbing Gear, Winged Boots, Lantern, Ulak Pendant |
| Defeat Shaman | Climbing Gear, Winged Boots, Lantern, Ulak Pendant |

### Magma

| Check | Needs |
|---|---|
| Branch Chest | Climbing Gear, Winged Boots, Lantern, Shadow Gem |
| Tunnel Chest 1 | Climbing Gear, Winged Boots, Lantern, Shadow Gem |
| Tunnel Chest 2 | Climbing Gear, Winged Boots, Lantern, Shadow Gem |
| Defeat Lavaworm | Climbing Gear, Winged Boots, Lantern, Shadow Gem |

### Boss chests

| Check | Needs |
|---|---|
| Mines: Wendigo Boss Chest | Nothing |
| Catacombs: Bone Worm Boss Chest | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Gardens: Titan Boss Chest | Climbing Gear, Winged Boots **or** Spiked Gloves, Winged Boots, Lantern **or** Spiked Gloves, Parachute, Winged Boots **or** Spiked Gloves, Shin Guards, Lantern |
| Keep: King Trell Boss Chest | Climbing Gear, Winged Boots |
| Temple: Shaman Boss Chest | Climbing Gear, Winged Boots, Lantern, Ulak Pendant |

### Quests

| Check | Needs |
|---|---|
| Dom's Quest | Dom, Forging Hammer |
| Narina's Quest | Narina, Book of Incantations |
| Ethel's Quest | Climbing Gear, Parachute, Winged Boots, Shovel, Lantern, Ethel |
| Wynn's Quest | Wynn, Deck of Cards |
| Duncan's Quest | Duncan, Secret Stash x3 |
| Rupert's Quest | Rupert, Knight Figurine |
| Ash's Quest | Ash, Tonic Recipe, High Potion Recipe, High Tonic Recipe, Antidote Recipe, Strength Potion Recipe, Time Potion Recipe, Sight Potion Recipe, Speed Potion Recipe |
| Jinx's Quest | Climbing Gear, Winged Boots, Jinx **or** Spiked Gloves, Parachute, Winged Boots, Jinx |
| Kade's Quest | Kade, and an enemy that drops Venison |
| Grant's Quest | Grant, and an enemy that drops Platinum |
| J.Q.'s Quest | Princess, Duncan, Dom, Narina, Ethel, Kade, Grant, Ash, Jinx, Rupert, Wynn |

### Bestiary

| Check | Needs |
|---|---|
| Mines: Crawler | Nothing |
| Mines: Glowworm | Nothing |
| Mines: Troll | Nothing |
| Mines: Gloop | Nothing |
| Mines: Drill Troll | Nothing |
| Mines: Bat | Nothing |
| Mines: Rat | Nothing |
| Mines: Rock Troll | Nothing |
| Mines: Kobold | Nothing |
| Mines: Ice Gloop | Nothing |
| Mines: Spear Kobold | Nothing |
| Mines: Vampire Bat | Shin Guards |
| Mines: Royal Gloop | Shin Guards |
| Mines: Armored Kobold | Shin Guards |
| Catacombs: Bone Crawler | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Catacombs: Spectre | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Catacombs: Zombie | Nothing |
| Catacombs: Cobra | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Catacombs: Skeleton | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Catacombs: Wight | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Catacombs: Mummy | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Catacombs: Necromancer | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Catacombs: Flying Fungus | Spiked Gloves, Climbing Gear, Black Feather **or** Climbing Gear, Winged Boots, Black Feather |
| Catacombs: Ghoul | Spiked Gloves, Climbing Gear, Black Feather **or** Climbing Gear, Winged Boots, Black Feather |
| Catacombs: Phantom | Spiked Gloves, Climbing Gear, Black Feather **or** Climbing Gear, Winged Boots, Black Feather |
| Gardens: Tree Crawler | Spiked Gloves, Winged Boots **or** Spiked Gloves, Shin Guards **or** Climbing Gear, Winged Boots |
| Gardens: Worm | Spiked Gloves, Winged Boots **or** Spiked Gloves, Shin Guards **or** Climbing Gear, Winged Boots |
| Gardens: Jellyfish | Spiked Gloves, Winged Boots **or** Spiked Gloves, Shin Guards **or** Climbing Gear, Winged Boots |
| Gardens: Walking Plant | Spiked Gloves, Winged Boots **or** Spiked Gloves, Shin Guards **or** Climbing Gear, Winged Boots |
| Gardens: Mushboom | Spiked Gloves, Winged Boots **or** Spiked Gloves, Shin Guards **or** Climbing Gear, Winged Boots |
| Gardens: Nymph | Spiked Gloves, Winged Boots **or** Spiked Gloves, Shin Guards **or** Climbing Gear, Winged Boots |
| Gardens: Flesh Slasher | Spiked Gloves, Winged Boots, Lantern **or** Spiked Gloves, Shin Guards, Lantern **or** Climbing Gear, Winged Boots, Lantern |
| Gardens: Wasp | Climbing Gear, Winged Boots **or** Spiked Gloves, Winged Boots, Lantern **or** Spiked Gloves, Parachute, Winged Boots **or** Spiked Gloves, Shin Guards, Lantern |
| Gardens: Toad | Climbing Gear, Winged Boots **or** Spiked Gloves, Winged Boots, Lantern **or** Spiked Gloves, Parachute, Winged Boots **or** Spiked Gloves, Shin Guards, Lantern |
| Gardens: Flesh Spawn | Climbing Gear, Winged Boots **or** Spiked Gloves, Winged Boots, Lantern **or** Spiked Gloves, Parachute, Winged Boots **or** Spiked Gloves, Shin Guards, Lantern |
| Keep: Imp | Spiked Gloves, Climbing Gear **or** Climbing Gear, Winged Boots |
| Keep: Gelatinous Cube | Spiked Gloves, Climbing Gear **or** Climbing Gear, Winged Boots |
| Keep: Hanging Spider | Spiked Gloves, Climbing Gear **or** Climbing Gear, Winged Boots |
| Keep: Puppet | Spiked Gloves, Climbing Gear **or** Climbing Gear, Winged Boots |
| Keep: Animated Armor | Spiked Gloves, Climbing Gear **or** Climbing Gear, Winged Boots |
| Keep: Undead Swordsman | Spiked Gloves, Climbing Gear **or** Climbing Gear, Winged Boots |
| Keep: Gargoyle | Spiked Gloves, Climbing Gear **or** Climbing Gear, Winged Boots |
| Keep: Undead Archer | Spiked Gloves, Climbing Gear **or** Climbing Gear, Winged Boots |
| Keep: Executioner | Climbing Gear, Parachute, Winged Boots |
| Keep: Undead Lancer | Climbing Gear, Winged Boots |
| Keep: Witch | Climbing Gear, Winged Boots |
| Temple: Eyebatlet | Climbing Gear, Winged Boots, Lantern, Ulak Pendant |
| Temple: Cultist | Spiked Gloves, Winged Boots, Lantern, Ulak Pendant **or** Spiked Gloves, Shin Guards, Lantern, Ulak Pendant **or** Climbing Gear, Winged Boots, Lantern, Ulak Pendant |
| Temple: Eyebat | Climbing Gear, Winged Boots, Lantern, Ulak Pendant |
| Temple: Temple Guard | Climbing Gear, Winged Boots, Lantern, Ulak Pendant |
| Temple: Acolyte | Climbing Gear, Winged Boots, Lantern, Ulak Pendant |
| Temple: Ladori Warrior | Climbing Gear, Winged Boots, Lantern, Ulak Pendant |
| Temple: Lamia | Climbing Gear, Winged Boots, Lantern, Ulak Pendant |
| Temple: Ladori Priestess | Climbing Gear, Winged Boots, Lantern, Ulak Pendant |
| Magma: Shadow Spawn | Climbing Gear, Winged Boots, Lantern, Shadow Gem |
| Magma: Grell | Climbing Gear, Winged Boots, Lantern, Shadow Gem |
| Magma: Demon | Climbing Gear, Winged Boots, Lantern, Shadow Gem |
| Magma: Shambler | Climbing Gear, Winged Boots, Lantern, Shadow Gem |

### Bestiary, filler only

| Check | Needs |
|---|---|
| Catacombs: Spider | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Catacombs: Meatman | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Catacombs: Fly Pod | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Catacombs: Fly | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Catacombs: Zombie Hand | Spiked Gloves, Climbing Gear, Black Feather **or** Climbing Gear, Winged Boots, Black Feather |
| Gardens: Vine Crawler | Spiked Gloves, Winged Boots **or** Spiked Gloves, Shin Guards **or** Climbing Gear, Winged Boots |
| Gardens: Thorn Plant | Spiked Gloves, Winged Boots **or** Spiked Gloves, Shin Guards **or** Climbing Gear, Winged Boots |
| Gardens: Golem | Spiked Gloves, Winged Boots, Lantern **or** Spiked Gloves, Shin Guards, Lantern **or** Climbing Gear, Winged Boots, Lantern |
| Gardens: Grilla | Climbing Gear, Winged Boots **or** Spiked Gloves, Winged Boots, Lantern **or** Spiked Gloves, Parachute, Winged Boots **or** Spiked Gloves, Shin Guards, Lantern |
| Keep: Ghost Worker | Spiked Gloves **or** Climbing Gear, Winged Boots |
| Temple: Royal Guard | Climbing Gear, Winged Boots, Lantern, Ulak Pendant |
| Temple: Ladori Priest | Climbing Gear, Winged Boots, Lantern, Ulak Pendant |
| Magma: Fire Crawler | Climbing Gear, Winged Boots, Lantern, Shadow Gem |

Defeating X'uta Ulak needs Climbing Gear, Winged Boots, Shadow Gem, Lantern.
