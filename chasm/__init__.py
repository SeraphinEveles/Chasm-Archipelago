"""Chasm for Archipelago."""
from typing import TextIO

from BaseClasses import CollectionState, Item, ItemClassification, Location, LocationProgressType, Region, Tutorial
from worlds.AutoWorld import WebWorld, World

from .data import BESTIARY, BESTIARY_SPECIAL, BOSS_CHESTS, BOSS_ITEMS, CHAOS_DROPS, ENEMIES, FLOOR, FLOOR_ITEMS, GOAL, ITEMS, LOCATIONS, MAP_SEEDS, QUEST_REWARDS, QUESTS
from .options import ChasmOptions, option_groups

GAME = "Chasm"
# Raised when a seed needs a mod that knows something new. 8: the Bird Hat is a check.
PROTOCOL = 8
QUEST_NEEDS = {name for _, sets, _ in QUESTS.values() for items in sets for name in items}

VILLAGERS = {"Narina", "Dom", "Ethel", "Princess", "Kade", "Grant", "Duncan", "Ash", "Jinx", "Rupert", "Wynn"}
# These are spawned endlessly by other enemies, so they never get drops of their own.
SPAWNED = {"EyebatMini"}

# enemy class: what it takes to reach one
FARMABLE = {data[3]: data[2] for data in BESTIARY.values() if data[3] not in SPAWNED}

CLASSES = {
    "P": ItemClassification.progression,
    "U": ItemClassification.useful,
    "F": ItemClassification.filler,
    "T": ItemClassification.trap,
}
# weights for the leftover slots
FILLER = {
    "100 Gold": 5, "50 Gold": 5, "High Potion": 4, "High Tonic": 4, "Elixir": 1, "Antidote": 1,
    "Steak": 2, "Turkey Leg": 2, "Pizza": 2, "Iron Ingot": 2, "Silver Ingot": 2, "Gold Ingot": 2,
    "Ruby": 1, "Sapphire": 1, "Emerald": 1, "Fortune Blessing": 2, "Experience Blessing": 2, "Protection Blessing": 2,
}


class ChasmItem(Item):
    game = GAME


class ChasmLocation(Location):
    game = GAME


class ChasmWeb(WebWorld):
    theme = "stone"
    rich_text_options_doc = True
    option_groups = option_groups
    tutorials = [Tutorial(
        "Multiworld Setup Guide",
        "How to play Chasm with Archipelago.",
        "English", "setup_en.md", "setup/en", ["Chasm AP"],
    )]


def make_rule(sets: list[list[str]], player: int):
    """Any one of the item sets is enough. A repeated name means that many copies."""
    needs = []
    for names in sets:
        counts: dict[str, int] = {}
        for name in names:
            counts[name] = counts.get(name, 0) + 1
        needs.append(counts)

    def rule(state: CollectionState) -> bool:
        return any(state.has_all_counts(counts, player) for counts in needs)
    return rule


# Items a quest asks for that only enemies give.
QUEST_DROPS = ("food_venison", "ing_Platinum")


class ChasmWorld(World):
    """
    Chasm is an action-adventure platformer by Bit Kid. Explore the mine under the town of Karthas,
    a catacomb, gardens, a keep and a temple, rescue the missing townsfolk and find out what woke below.
    """
    game = GAME
    web = ChasmWeb()
    options_dataclass = ChasmOptions
    options: ChasmOptions
    topology_present = False

    item_name_to_id = {name: data[0] for name, data in ITEMS.items()}
    location_name_to_id = {name: data[0] for name, data in (LOCATIONS | BESTIARY | BOSS_CHESTS | QUESTS | BESTIARY_SPECIAL | FLOOR).items()}
    item_name_groups = {
        "Upgrades": {name for name, data in ITEMS.items() if data[1] == "P"} - VILLAGERS - {"Time Potion Recipe"},
        "Villagers": VILLAGERS,
        "Traps": {name for name, data in ITEMS.items() if data[1] == "T"},
        "Recipes": {name for name in ITEMS if name.endswith("Recipe")},
    }
    location_name_groups = {
        **{area: {n for n, d in LOCATIONS.items() if d[1] == area} for area in {d[1] for d in LOCATIONS.values()}},
        "Bosses": {n for n in LOCATIONS if ": Defeat " in n},
        "Rescues": {n for n in LOCATIONS if ": Rescue " in n or n.endswith("Find Felix")},
        "Journals": {n for n in LOCATIONS if "Journal" in n},
        "Chests": {n for n in LOCATIONS if "Chest" in n or "Stash" in n},
        "Arena": {n for n in LOCATIONS if "Arena Win" in n},
        "Pedestals": {n for n in LOCATIONS if n.endswith("Pedestal")},
        "Bestiary": set(BESTIARY) | set(BESTIARY_SPECIAL),
        "Boss Chests": set(BOSS_CHESTS),
        "Quests": set(QUESTS),
    }
    for _name, _data in FLOOR.items():
        location_name_groups[_data[1]].add(_name)

    map_seed: int
    # False only for older seeds in Universal Tracker
    floor_items: bool = True
    # enemy class -> [uncommon item, rate, rare item, rate], empty when drops are vanilla
    drops: dict[str, list]

    # Universal Tracker: rebuild the world from the seed itself, so no yaml is needed.
    ut_can_gen_without_yaml = True

    @staticmethod
    def interpret_slot_data(slot_data: dict) -> dict:
        return slot_data

    def use_slot_data(self, seed: dict) -> None:
        self.map_seed = seed["map_seed"]
        self.floor_items = seed["protocol"] >= 8
        self.drops = dict(seed.get("drops") or {})
        self.options.bestiary_checks.value = int(seed.get("bestiary_kills", 0) > 0)
        self.options.boss_chests.value = int(seed.get("boss_chests", False))
        self.options.quest_checks.value = int(seed.get("quest_checks", False))
        self.options.arena_checks.value = seed.get("arena_checks", 4)

    def generate_early(self) -> None:
        seed = getattr(self.multiworld, "re_gen_passthrough", {}).get(self.game)
        if seed:
            self.use_slot_data(seed)
            return
        self.map_seed = self.random.choice(MAP_SEEDS)
        self.drops = self.roll_drops()
        if self.options.quest_checks:
            for name in QUEST_DROPS:
                self.keep_farmable(name)

    def roll_drops(self) -> dict[str, list]:
        """Drops are not checks, so they never affect logic."""
        mode = self.options.enemy_drops
        table: dict[str, list] = {}
        if mode == mode.option_by_area:
            # Items trade places inside their area and keep their own rarity.
            for area in dict.fromkeys(data[1] for data in ENEMIES.values()):
                for slot in (2, 3):
                    owners = [enemy for enemy, data in ENEMIES.items() if data[1] == area and data[slot]]
                    items = [ENEMIES[enemy][slot] for enemy in owners]
                    self.random.shuffle(items)
                    for enemy, (item, rate) in zip(owners, items):
                        entry = table.setdefault(enemy, ["None", 0, "None", 0])
                        entry[(slot - 2) * 2:(slot - 1) * 2] = [item, rate]
        elif mode == mode.option_full_chaos:
            pool = list(CHAOS_DROPS)
            for enemy in ENEMIES:
                if enemy in SPAWNED:
                    continue
                uncommon, rare = self.random.sample(pool, 2)
                table[enemy] = [
                    uncommon, self.random.choice((3, 4) if CHAOS_DROPS[uncommon][1] else (1, 2, 3)),
                    rare, self.random.choice((3, 4, 5) if CHAOS_DROPS[rare][1] else (2, 3)),
                ]
        return table

    def drop_sources(self, item: str) -> list[str]:
        """Enemies on every map that drop this often enough to farm it."""
        sources = []
        for enemy in FARMABLE:
            if self.drops:
                uncommon, uncommon_rate, rare, rare_rate = self.drops.get(enemy, ["None", 0, "None", 0])
                found = [(uncommon, uncommon_rate), (rare, rare_rate)]
            else:
                found = [drop for drop in ENEMIES[enemy][2:] if drop]
            if any(name == item and 0 < rate <= 2 for name, rate in found):
                sources.append(enemy)
        return sources

    def keep_farmable(self, item: str) -> None:
        """Shuffled drops can leave a quest without its item. Then one enemy that normally lives with it gets it."""
        if not self.drops or self.drop_sources(item):
            return
        areas = {data[1] for data in ENEMIES.values() if any(drop and drop[0] == item for drop in data[2:])}
        # Never an enemy that already has the other quest item, or that one would be lost.
        enemy = self.random.choice([
            name for name in FARMABLE
            if ENEMIES[name][1] in areas and not set(QUEST_DROPS) & set(self.drops.get(name, ()))
        ])
        entry = self.drops.setdefault(enemy, ["None", 0, "None", 0])
        for other in self.drops.values():  # what it had goes to an enemy that had the item, if there is one
            if other is not entry and item in (other[0], other[2]):
                slot = 0 if other[0] == item else 2
                other[slot:slot + 2] = entry[0:2]
                break
        entry[0:2] = [item, 1]

    def create_item(self, name: str) -> ChasmItem:
        item_id, kind, _ = ITEMS[name]
        if kind == "U" and self.options.quest_checks and name in QUEST_NEEDS:
            kind = "P"
        return ChasmItem(name, CLASSES[kind], item_id, self.player)

    def get_filler_item_name(self) -> str:
        return self.random.choices(list(FILLER), list(FILLER.values()))[0]

    def create_regions(self) -> None:
        menu = Region("Menu", self.player, self.multiworld)
        self.multiworld.regions.append(menu)
        skipped = {f"Keep: Arena Win {win}" for win in range(self.options.arena_checks + 1, 5)}
        for area in dict.fromkeys(data[1] for data in LOCATIONS.values()):
            region = Region(area, self.player, self.multiworld)
            self.multiworld.regions.append(region)
            # Every check carries its complete requirements, so the area entrances stay open.
            menu.connect(region)
            for name, (loc_id, loc_area, sets) in LOCATIONS.items():
                if loc_area != area or name in skipped:
                    continue
                location = ChasmLocation(self.player, name, loc_id, region)
                if [] not in sets:
                    location.access_rule = make_rule(sets, self.player)
                region.locations.append(location)

        extra = dict(FLOOR) if self.floor_items else {}
        if self.options.bestiary_checks:
            extra |= {name: data[:3] for name, data in (BESTIARY | BESTIARY_SPECIAL).items()}
        if self.options.boss_chests:
            extra |= BOSS_CHESTS
        for name, (loc_id, area, sets) in extra.items():
            region = self.multiworld.get_region(area, self.player)
            location = ChasmLocation(self.player, name, loc_id, region)
            if [] not in sets:
                location.access_rule = make_rule(sets, self.player)
            if name in BESTIARY_SPECIAL:
                location.progress_type = LocationProgressType.EXCLUDED  # filler and traps only
            region.locations.append(location)

        if self.options.quest_checks:
            town = self.multiworld.get_region("Town", self.player)
            for name, (loc_id, sets, farmed) in QUESTS.items():
                location = ChasmLocation(self.player, name, loc_id, town)
                if farmed:
                    sources = [FARMABLE[enemy] for enemy in self.drop_sources(farmed)]
                    sets = [need + reach for need in sets for source in sources for reach in source]
                location.access_rule = make_rule(sets, self.player)
                town.locations.append(location)

        magma = self.multiworld.get_region("Magma", self.player)
        goal = ChasmLocation(self.player, "Defeat X'uta Ulak", None, magma)
        goal.access_rule = make_rule(GOAL, self.player)
        goal.place_locked_item(ChasmItem("Victory", ItemClassification.progression, None, self.player))
        magma.locations.append(goal)

    def create_items(self) -> None:
        pool = [self.create_item(name) for name, data in ITEMS.items() for _ in range(data[2])]
        if self.floor_items:
            pool += [self.create_item(name) for name in FLOOR_ITEMS]
        if self.options.boss_chests:
            pool += [self.create_item(name) for name in BOSS_ITEMS]
        if self.options.quest_checks:
            pool += [self.create_item(name) for name in QUEST_REWARDS]
        room = len(self.multiworld.get_unfilled_locations(self.player)) - len(pool)
        traps = sorted(self.options.trap_types.value)
        for _ in range(room):
            if traps and self.random.randrange(100) < self.options.trap_percentage:
                pool.append(self.create_item(self.random.choice(traps)))
            else:
                pool.append(self.create_filler())
        self.multiworld.itempool += pool

    def set_rules(self) -> None:
        self.multiworld.completion_condition[self.player] = lambda state: state.has("Victory", self.player)

    def fill_slot_data(self) -> dict:
        return {
            "protocol": PROTOCOL,
            "map_seed": self.map_seed,
            "death_link": bool(self.options.death_link),
            "villagers": True,
            "xp_percent": self.options.xp_multiplier.value,
            "mp_regen": self.options.mp_regen.value,
            "drop_percent": self.options.drop_rate.value,
            "gear_quality": self.options.gear_quality.value,
            "gold_percent": self.options.gold_multiplier.value,
            "potion_percent": self.options.potion_duration.value,
            "respawn_in_town": bool(self.options.respawn_in_town),
            "speed_percent": self.options.movement_speed.value,
            "enemy_health_bars": bool(self.options.enemy_health_bars),
            "skip_intro": bool(self.options.skip_intro),
            "reveal_map": bool(self.options.reveal_map),
            "instant_text": bool(self.options.instant_text),
            "no_hard_landing": bool(self.options.no_hard_landing),
            "blessing_seconds": self.options.blessing_duration.value,
            "bestiary_kills": self.options.bestiary_kills.value if self.options.bestiary_checks else 0,
            "bestiary_special": bool(self.options.bestiary_checks),
            "arena_checks": self.options.arena_checks.value,
            "quest_checks": bool(self.options.quest_checks),
            "boss_chests": bool(self.options.boss_chests),
            "drops": self.drops,
        }

    def write_spoiler(self, spoiler_handle: TextIO) -> None:
        if not self.drops:
            return
        spoiler_handle.write(f"\n\nChasm enemy drops ({self.player_name}):\n")
        for enemy, (uncommon, _, rare, _) in self.drops.items():
            shown = [CHAOS_DROPS[item][0] if item in CHAOS_DROPS else "nothing" for item in (uncommon, rare)]
            spoiler_handle.write(f"{ENEMIES[enemy][0]} ({ENEMIES[enemy][1]}): {shown[0]}, rare: {shown[1]}\n")
