# Chasm

## What is shuffled?
Eleven villagers, movement upgrades, the Lantern, Shovel, Black Feather, Ulak Pendant, Shadow Gem, two Light Stones, and the gear,
recipes, quest items and HP/MP boosts from chests.

## What are the checks?
113 of them: chests, gem chests, journals, upgrade pedestals, the Bird Hat in the Mines, bosses and minibosses, rescued townsfolk, the four arena
wins and Duncan's gift after you rescue him.

The Bestiary Checks option adds 71 more, one for each regular enemy. Defeat enough of an enemy to unlock its bestiary entry,
one by default. 58 of them can hold progression. The other 13 enemies are rare or not on every map, so those only hold
filler, and one your map doesn't have counts right away.

Arena Checks sets how many of the four arena wins count, from 0 to 4. Logic expects the first two once you can reach the
Temple, and the last two once you can reach Magma.

The Quest Checks option adds 11, one for finishing each villager's quest, and puts the unique rewards in the item pool.

Kade and Grant ask for items that only enemies drop. Talk to them and the game shows which enemies to hunt, and where.

The Boss Chests option, on by default, adds 5 more. Wendigo, Bone Worm, Titan, King Trell and Shaman then always leave the
chest they normally only leave after a fight without damage, and what was in those chests joins the item pool.

Gem chests show the item they held instead of bursting into gems. Bosses still drop what they normally do.

## How do villagers work?
Rescuing a villager only sends the check. They move to town, with their shop, dialogue and quests, once you receive them
as an item. Princess opens the way to the tavern loft chest, and Duncan has to be in town to give you his gift.
Basden and Felix are checks only.

## Can enemy drops be shuffled?
Yes, with the Enemy Drops option: vanilla, by area or full chaos. The bestiary shows the new drops.

## What is the goal?
Defeat X'uta Ulak in the Magma area. You need the Climbing Gear, Winged Boots, Lantern and Shadow Gem.

## What does the logic expect?
The chest in the Keep behind the gate that shuts as you walk in needs a Time Potion, which Ash sells once he is in town and has
the recipe. The Sword of Light chest needs both Light Stones.

Shortcut doors only count once you can reach their far side, and the Temple needs the Lantern as well as the Ulak Pendant.

Otherwise it is normal movement. It can ask you to climb with wall jumps and the Winged Boots, but never with wall jumps and
the Parachute alone, and it never expects extra speed. It doesn't look at how strong you are, so an area in logic can still be
tough.

## What happens when I die?
You wake up in town with full HP and MP, and keep everything since your last save. Turn Respawn in Town off for the normal game
over. Either way, save at a campfire before you quit.

## How do I see what a check held?
You hold it up after opening a chest, and upgrade pedestals show it before you take it. The Archipelago icon stands for another
player's item, and for your own villagers, blessings and traps.

## What changes in the game?
- The two magically hidden chests are always visible.
- Upgrades and other required items can't be sold.
- The generated map is one of 300 that the logic was checked against.

## What else can I change?
- **XP Multiplier:** 50% to 500%.
- **Drop Rate:** enemies drop items more often, up to 1000%.
- **Gear Quality:** how often gear is blue or yellow, with bonus stats. Gear from the multiworld counts too.
- **Gold Multiplier:** 50% to 500% of the gold you pick up.
- **Potion Duration:** Strength, Time, Sight and Speed Potions last longer, up to 1000%.
- **Movement Speed:** up to 200%.
- **Enemy Health Bars:** always shown, without the White Mask.
- **Quality of life:** skip the intro, show the whole map of an area once you enter it, instant dialogue, and no pause after a
  long fall.
- **MP Regen:** MP comes back by itself, up to 120 per minute.
- **Traps:** replace part of the filler with poison, web, weakness, warp and curse traps.
- Fortune, experience and protection blessings are filler items. They give the same buffs as the shrines, for two
  minutes unless you change Blessing Duration. Blessings of the same kind add their time together.

## Does it work with Universal Tracker?
Yes, and it doesn't need your yaml. The 13 bestiary entries that only hold filler are listed last, in gray.

## Credits
The Archipelago logo © 2022 by Krista Corkos and Christopher Wilson, licensed under
[CC BY-NC 4.0](http://creativecommons.org/licenses/by-nc/4.0/). The mod shows a scaled-down version of it.
