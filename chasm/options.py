from dataclasses import dataclass

from Options import Choice, DeathLink, DefaultOnToggle, OptionGroup, OptionSet, PerGameCommonOptions, Range, StartInventoryPool, Toggle


class ArenaChecks(Range):
    """
    How many of the four arena wins in the Keep are checks. 0 turns them all off, 2 keeps the first two.

    The fights are hard, so logic expects wins 1 and 2 once you can reach the Temple, and wins 3 and 4 once you can reach
    Magma. A win that is not a check gives its normal prize, except that win 4 gives an Elixir instead of the Diving Gear,
    which is always in the item pool.
    """
    display_name = "Arena Checks"
    range_start = 0
    range_end = 4
    default = 4


class BestiaryChecks(Toggle):
    """
    On or off. When on, unlocking an enemy's bestiary entry is a check. This adds 71 checks, one for each regular enemy.
    13 of them are rare or not on every map, so those only ever hold filler. An enemy your map doesn't have counts right away.

    **The other 58 can hold progression**, so you may have to hunt certain enemies to finish. The extra items added to
    the pool are filler and traps.
    """
    display_name = "Bestiary Checks"


class BestiaryKills(Range):
    """
    How many of an enemy you have to defeat to unlock its bestiary entry, when Bestiary Checks is on. The normal game picks
    a number between 4 and 14 for each enemy. Enemies come back when you leave a room and return.

    These checks can hold progression, so a high number can mean more grinding for an item you need.
    """
    display_name = "Bestiary Kills"
    range_start = 1
    range_end = 15
    default = 1


class BossChests(DefaultOnToggle):
    """
    On or off. Wendigo, Bone Worm, Titan, King Trell and Shaman normally only leave a chest when you beat them without
    taking damage. When on, they always leave it. The 5 chests become checks that can hold progression, and what they hold
    (Wendigo's Claw, Bone Worm Armor, Titan's Hammer, Trell's Sword and Shaman's Ax) goes into the item pool.

    When off, the chests work as in the normal game and are not checks.
    """
    display_name = "Boss Chests"


class QuestChecks(Toggle):
    """
    On or off. When on, finishing a villager's quest is a check. This adds 11 checks: Dom, Narina, Ethel, Wynn, Duncan,
    Rupert, Ash, Jinx, Kade, Grant and J.Q.

    **These checks can hold progression.** The unique rewards (Lion Ring, Mana Ring, Hunting Sword, Secret Detector and
    Magic Charm) go into the item pool. Some quests take a while: Ethel wants the 3 Flour Bags hidden in breakable crates,
    Kade wants 4 Venison, Grant wants 3 Platinum Ingots, Ash wants all 8 recipes and J.Q. wants everyone back in town.
    """
    display_name = "Quest Checks"


class EnemyDrops(Choice):
    """
    What enemies drop when defeated. Bosses, gold and loose gems are never changed, and drops are never checks.

    **Vanilla:** the normal drops.

    **By Area:** drops are shuffled between the enemies of the same area. Every item keeps its own rarity.

    **Full Chaos:** every regular enemy gets two random drops from almost all gear, food, potions, scrolls, ingots and
    gems, including enemies that normally drop nothing. Late game gear can show up in the Mines.
    """
    display_name = "Enemy Drops"
    option_vanilla = 0
    option_by_area = 1
    option_full_chaos = 2
    default = 0


class GearQuality(Choice):
    """
    How often weapons, armor and accessories come with bonus stats. Blue gear has 1 or 2 bonuses, yellow gear has 2 or 3
    stronger ones, and both get better with your level. This counts for enemy drops, chests and gear from the multiworld.

    **Normal:** as in the normal game, about 1 in 12 without Luck and more with it. 1 in 5 of those is yellow.

    **Often:** about three times as likely.

    **Always:** all gear is blue or yellow.

    **Always Yellow:** all gear is yellow.
    """
    display_name = "Gear Quality"
    option_normal = 0
    option_often = 1
    option_always = 2
    option_always_yellow = 3
    default = 0


class XPMultiplier(Range):
    """
    How much experience defeated enemies give, in percent. 100 is normal, 200 is double. The game's own bonuses, such as
    the experience shrine, still apply on top.
    """
    display_name = "XP Multiplier"
    range_start = 50
    range_end = 500
    default = 100


class DropRate(Range):
    """
    How often enemies drop items, in percent. 100 is normal, 300 is about three times as often. It works with every
    Enemy Drops setting. Gold is not affected.
    """
    display_name = "Drop Rate"
    range_start = 100
    range_end = 1000
    default = 100


class GoldMultiplier(Range):
    """
    How much gold you get from coins and money bags you pick up, in percent. 100 is normal, 200 is double. Selling, gambling
    and gold sent as an item are not changed.
    """
    display_name = "Gold Multiplier"
    range_start = 50
    range_end = 500
    default = 100


class PotionDuration(Range):
    """
    How long the timed potions that Ash sells last, in percent. 100 is normal, 200 is twice as long. The normal times are:

    Strength 30 seconds, Time 20 seconds, Sight 60 seconds, Speed 60 seconds.
    """
    display_name = "Potion Duration"
    range_start = 100
    range_end = 1000
    default = 100


class RespawnInTown(DefaultOnToggle):
    """
    On or off. When on, dying takes you back to town with full HP and MP, and you keep everything you did since your last
    save. When off, dying ends in a game over and you load your save, like in the normal game.

    You still have to save at a campfire before you quit. Mortal games always end in a game over.
    """
    display_name = "Respawn in Town"


class MovementSpeed(Range):
    """
    How fast you run and move in the air, in percent. 100 is normal. The Speed Potion makes you 30% faster on top of this.
    Logic never expects extra speed.
    """
    display_name = "Movement Speed"
    range_start = 100
    range_end = 200
    default = 100


class EnemyHealthBars(Toggle):
    """
    On or off. When on, enemies always show their health bar, like they do when you wear the White Mask.
    """
    display_name = "Enemy Health Bars"


class SkipIntro(Toggle):
    """
    On or off. When on, a new game starts in town with the Shortsword, like the game's own Skip Intro setting. There are no
    checks in the intro.
    """
    display_name = "Skip Intro"


class RevealMap(Toggle):
    """
    On or off. When on, the map shows every room of an area as soon as you have entered that area. Rooms you haven't been to
    are gray, with campfires in dark red and portals in dark orange. Secret areas stay hidden.
    """
    display_name = "Reveal Map"


class InstantText(Toggle):
    """
    On or off. When on, dialogue shows up all at once instead of letter by letter.
    """
    display_name = "Instant Text"


class NoHardLanding(Toggle):
    """
    On or off. When on, you keep moving after a long fall instead of stopping to recover, as if you always wore the
    Feather Wristlet.
    """
    display_name = "No Hard Landing"


class MPRegen(Range):
    """
    How much MP comes back by itself, in MP per minute. 0 is the normal game, where it doesn't. For comparison, the
    Sacrificial Pendant gives about 10 per minute, and it still adds its own on top.
    """
    display_name = "MP Regen"
    range_start = 0
    range_end = 120
    default = 0


class BlessingDuration(Range):
    """
    How long the Fortune, Experience and Protection Blessing items last, in seconds. The game's own shrines give 120.

    Blessings of the same kind add up: getting a second one adds its time to what is left of the first.
    Shrines themselves are not changed.
    """
    display_name = "Blessing Duration"
    range_start = 30
    range_end = 600
    default = 120


class TrapPercentage(Range):
    """
    How many of the filler items are replaced by traps, in percent. Only filler is replaced, never gear or upgrades.
    """
    display_name = "Trap Percentage"
    range_start = 0
    range_end = 100
    default = 0


class TrapTypes(OptionSet):
    """
    Which traps can appear when Trap Percentage is above 0.

    **Poison Trap:** poisons you for up to about a third of your health.

    **Web Trap:** tangles you in a web. Mash the buttons to get out.

    **Weakness Trap:** lowers your strength for a minute.

    **Warp Trap:** sends you back to town.

    **Curse Trap:** you can't heal for a minute. A campfire, fountain, healing shrine or Antidote lifts it.
    """
    display_name = "Trap Types"
    valid_keys = frozenset({"Poison Trap", "Web Trap", "Weakness Trap", "Warp Trap",
                            "Curse Trap"})
    default = valid_keys


@dataclass
class ChasmOptions(PerGameCommonOptions):
    start_inventory_from_pool: StartInventoryPool
    boss_chests: BossChests
    arena_checks: ArenaChecks
    quest_checks: QuestChecks
    bestiary_checks: BestiaryChecks
    bestiary_kills: BestiaryKills
    enemy_drops: EnemyDrops
    drop_rate: DropRate
    gear_quality: GearQuality
    xp_multiplier: XPMultiplier
    gold_multiplier: GoldMultiplier
    mp_regen: MPRegen
    potion_duration: PotionDuration
    blessing_duration: BlessingDuration
    respawn_in_town: RespawnInTown
    movement_speed: MovementSpeed
    enemy_health_bars: EnemyHealthBars
    skip_intro: SkipIntro
    reveal_map: RevealMap
    instant_text: InstantText
    no_hard_landing: NoHardLanding
    trap_percentage: TrapPercentage
    trap_types: TrapTypes
    death_link: DeathLink


option_groups = [
    OptionGroup("Checks", [BossChests, ArenaChecks, QuestChecks, BestiaryChecks, BestiaryKills]),
    OptionGroup("Enemies and Rewards", [EnemyDrops, DropRate, GearQuality, XPMultiplier, GoldMultiplier]),
    OptionGroup("Magic, Potions and Blessings", [MPRegen, PotionDuration, BlessingDuration]),
    OptionGroup("Quality of Life", [RespawnInTown, MovementSpeed, EnemyHealthBars, SkipIntro, RevealMap, InstantText, NoHardLanding]),
    OptionGroup("Traps and Death Link", [TrapPercentage, TrapTypes, DeathLink]),
]
