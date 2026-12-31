using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Chasm;
using Chasm.Gameplay;
using Microsoft.Xna.Framework;

namespace ChasmAP
{
    // Everything Archipelago does inside the game. Runs on the game's own thread.
    static class ApGame
    {
        const string GameKey = "apgame", ItemsKey = "apitems", VillagerKey = "apvillagers", XpKey = "apxp", BestiaryKey = "apbestiary", BossChestKey = "apbosschests", RegenKey = "apmpregen", ArenaKey = "aparenaoff", QuestKey = "apquests", DropKey = "apdroprate", GoldKey = "apgold", PotionKey = "appotions", MapKey = "apmap", TextKey = "aptext", LandingKey = "aplanding", RespawnKey = "aprespawn", SpeedKey = "apspeed", SpecialKey = "apspecial", BarsKey = "aphealthbars", GearKey = "apgear", FloorKey = "apfloor"; // written into the save
        public static ApClient Client;

        // Items that must stay with the player, because checks depend on them.
        static readonly HashSet<string> Required = new HashSet<string> { "accessory_ulakpendant", "shovel", "key_darkcata", "key_shadowgem", "key_lightbringer", "key_mine" };

        static int Read(WorldSaveState s, string key) { int v; return s != null && s.Variables != null && s.Variables.TryGetValue(key, out v) ? v : 0; }

        // The save was started for a multiworld. Its rewards stay withheld even while disconnected.
        public static bool IsApSave(WorldSaveState s) { return s != null && s.Mode == GameMode.Normal && Read(s, GameKey) != 0; }
        static bool Matches(WorldSaveState s) { return Client != null && Client.Generation > 0 && IsApSave(s) && Read(s, GameKey) == Client.GameHash; }
        public static bool Withhold(string key) { var s = GlobalShare.WorldSaveState; return IsApSave(s) && ApTables.LocationIds.ContainsKey(key) && !SpecialOff(s, key) && (Read(s, FloorKey) != 0 || !key.StartsWith("floor:")) && (BossChestsOn(s) || !IsBossChest(key)) && !ArenaOff(s, key) && (Read(s, QuestKey) != 0 || !key.StartsWith("quest:")); }
        // Older seeds don't have checks for the rare enemies.
        static bool SpecialOff(WorldSaveState s, string key) { return ApTables.Special.Contains(key) && Read(s, SpecialKey) == 0; }
        static bool ArenaOff(WorldSaveState s, string key) { return key.StartsWith("arena:") && key[6] - '0' > 4 - Read(s, ArenaKey); }
        // The Diving Gear is in the item pool, so the arena must not hand out a second one.
        public static bool SwapPrize(string key) { var s = GlobalShare.WorldSaveState; return key == "arena:4" && IsApSave(s) && ArenaOff(s, key); }
        // Boss chests are only checks when the seed says so.
        static bool IsBossChest(string key) { return key.StartsWith("chest:") && key.EndsWith(":drop"); }
        static bool BossChestsOn(WorldSaveState s) { return IsApSave(s) && Read(s, BossChestKey) != 0; }

        // ---- starting a new game
        public static void NewWorld(WorldSaveState s)
        {
            if (Client == null || Client.Generation == 0 || !s.IsNewGame || s.Mode != GameMode.Normal || Read(s, GameKey) != 0) return;
            s.Seed = Client.MapSeed;
            s.Variables[GameKey] = Client.GameHash;
            s.Variables[ItemsKey] = 0;
            s.Variables[XpKey] = Client.XpPercent;
            if (Client.Villagers) s.Variables[VillagerKey] = 1;
            if (Client.DropPercent > 100) s.Variables[DropKey] = Client.DropPercent;
            if (Client.GoldPercent != 100) s.Variables[GoldKey] = Client.GoldPercent;
            if (Client.PotionPercent > 100) s.Variables[PotionKey] = Client.PotionPercent;
            if (Client.RevealMap) s.Variables[MapKey] = 1;
            if (Client.InstantText) s.Variables[TextKey] = 1;
            if (Client.NoHardLanding) s.Variables[LandingKey] = 1;
            if (Client.TownRespawn) s.Variables[RespawnKey] = 1;
            if (Client.SpeedPercent > 100) s.Variables[SpeedKey] = Client.SpeedPercent;
            if (Client.GearQuality >= 0) s.Variables[GearKey] = Client.GearQuality + 1;
            if (Client.HealthBars) s.Variables[BarsKey] = 1;
            if (Client.SkipIntro) s.SkipIntro = true; // the game's own setting. The map does not depend on it.
            if (Client.MpRegen > 0) s.Variables[RegenKey] = Client.MpRegen;
            if (Client.ArenaChecks < 4) s.Variables[ArenaKey] = 4 - Client.ArenaChecks; // how many wins are not checks
            if (Client.Quests) s.Variables[QuestKey] = 1;
            if (Client.FloorItems) s.Variables[FloorKey] = 1;
            if (Client.BossChests) s.Variables[BossChestKey] = 1;
            if (Client.BestiaryKills > 0)
            {
                s.Variables[BestiaryKey] = Client.BestiaryKills;
                if (Client.BestiarySpecial) s.Variables[SpecialKey] = 1;
                // The game only fills in counters that are not there yet.
                // Every enemy, so the few that are not checks don't stand out. Bosses need one kill anyway.
                foreach (var t in Database.EnemyTypeList)
                    if (Database.EnemySpawnInfo[t].BestiaryUnlockMax != 1) s.EnemiesKilled[t] = new EnemyCounter { Needed = Client.BestiaryKills };
            }
            Log.Write("New Archipelago game, map seed " + s.Seed);
        }

        // ---- bestiary entries
        const string Bestiary = "bestiary:";
        public static void Killed(WorldSaveState s, Type enemy)
        {
            string key = Bestiary + enemy.Name;
            EnemyCounter n;
            if (!IsApSave(s) || Read(s, BestiaryKey) == 0 || !ApTables.LocationIds.ContainsKey(key) || SpecialOff(s, key) || CheckDone(s, key)) return;
            if (s.EnemiesKilled.TryGetValue(enemy, out n) && n.Unlocked) Checks.Found(key, null, "Bestiary: " + Database.GetEnemyData(enemy).Name);
        }

        // ---- boss chests
        // The game numbers these chests anew on every load. A fixed number keeps opened ones opened and unopened ones there.
        public static void BossRoomReady(BossRoom room, RoomInstance instance)
        {
            if (room.BossDropTreasureChest != null && BossChestsOn(GlobalShare.WorldSaveState)) room.BossDropTreasureChest.Id = 2100000000 + instance.Id;
        }
        static readonly BindingFlags Hidden = BindingFlags.Instance | BindingFlags.NonPublic;
        static readonly FieldInfo RoomBoss = typeof(BossRoom).GetField("_boss", Hidden), RoomStep = typeof(BossRoom).GetField("step", Hidden), RoomShow = typeof(BossRoom).GetField("spawnAnimation", Hidden);
        // The same as the game's own ending of a fight without damage, minus the profile statistic and the achievement.
        // true = done here
        public static bool LeaveChest(BossRoom room, Boss boss)
        {
            if (!BossChestsOn(GlobalShare.WorldSaveState) || string.IsNullOrEmpty(room.BossDropItem) || room.BossDropTreasureChest == null) return false;
            if (boss.PlayerStartingDamage == GlobalShare.LocalPlayer.Stats.DamageTaken) return false; // earned the normal way
            var show = (Chasm.Graphics.Animation2D)RoomShow.GetValue(room);
            show.Play();
            RoomBoss.SetValue(room, boss);
            GlobalShare.WorldSaveState.SetBoolean(room.BossDropKey, true);
            RoomStep.SetValue(room, Enum.Parse(RoomStep.FieldType, "BossDropAppear"));
            return true;
        }

        // ---- withholding the normal reward
        [ThreadStatic] static string suppress;
        public static void Suppress(string itemId) { suppress = itemId; }
        public static bool BlockItem(Item item) { return suppress != null && item != null && item.ID == suppress; }
        public static bool BlockMessage(string text)
        {
            if (suppress == null) return false;
            var d = Database.GetItemDefinition(suppress);
            return d != null && (text == d.Name || text == d.DisplayName);
        }

        // Opening a chest locks the controls, and only the end of the "hold the item up" animation unlocks them.
        // So the animation always has to play, here with a picture of what the check held.
        public const string Silent = "~ap~"; // our own message names the item already
        static readonly FieldInfo Held = typeof(Player).GetField("fancyItemReceived", BindingFlags.Instance | BindingFlags.NonPublic);
        // Our own items look like themselves. Other players' items, and ours without a picture (villagers, blessings, traps), get the AP icon.
        static Item Picture(ApScout sc)
        {
            string id = null;
            if (sc != null && sc.Mine) ApTables.Items.TryGetValue(sc.ItemId, out id);
            if (id != null && id.IndexOf(':') < 0) return Database.GetItem(id);
            var orb = Database.GetItem("material_crystalball");
            ApIcon.PutOn(orb); // stays an orb if that fails
            return orb;
        }
        // What an upgrade lying on a pedestal should look like. null = as always
        public static Item OnPedestal(Item item)
        {
            string key = item.ID.StartsWith("head_birdhat") ? "floor:birdhat" : "upgrade:" + item.ID;
            if (Client == null || !Withhold(key) || !Matches(GlobalShare.WorldSaveState)) return null;
            var sc = Client.Scout(ApTables.LocationIds[key]);
            return sc == null ? null : Picture(sc);
        }
        public static void HoldUp(string key)
        {
            var p = GlobalShare.LocalPlayer;
            try
            {
                var show = Picture(Client == null ? null : Client.Scout(ApTables.LocationIds[key]));
                show.Name = Silent;
                show.Type = ItemType.Material; // a picture only: no elixir effect, no note to read
                Held.SetValue(p, show);
                p.ChangeState(MovementState.OpenChest);
            }
            catch (Exception e)
            {
                Log.Write("ERROR showing the item: " + e);
                GlobalShare.IgnoreInput = false; // never leave the player stuck
            }
        }

        // An upgrade's pickup is gone once its own check is done, not once the ability is owned.
        // The game leaves out an upgrade's pickup when the save says you own the upgrade. While a room loads, the flags of
        // the upgrades lying in it say whether the check is done instead.
        static readonly List<KeyValuePair<string, int?>> lent = new List<KeyValuePair<string, int?>>();
        static WorldSaveState lentFrom;
        public static void LendFlags(RoomInstance r)
        {
            ReturnFlags();
            if (r.ItemSpawnPoints == null) return;
            lentFrom = GlobalShare.WorldSaveState;
            foreach (var p in r.ItemSpawnPoints)
            {
                if (p.Id == null || !p.Id.StartsWith("pu_") || !ApTables.LocationIds.ContainsKey("upgrade:" + p.Id) || lent.Any(k => k.Key == p.Id)) continue;
                int old;
                lent.Add(new KeyValuePair<string, int?>(p.Id, lentFrom.Variables.TryGetValue(p.Id, out old) ? old : (int?)null));
                lentFrom.Variables[p.Id] = CheckDone(lentFrom, "upgrade:" + p.Id) ? 1 : 0;
            }
        }
        public static void ReturnFlags()
        {
            foreach (var k in lent) if (k.Value == null) lentFrom.Variables.Remove(k.Key); else lentFrom.Variables[k.Key] = k.Value.Value;
            lent.Clear();
        }

        [ThreadStatic] static bool spawning;
        public static void Spawning(bool on) { spawning = on; }
        public static bool PickupTaken(WorldSaveState s, string name, out int value)
        {
            value = 0;
            if (!spawning || !name.StartsWith("pu_") || !IsApSave(s) || !ApTables.LocationIds.ContainsKey("upgrade:" + name)) return false;
            value = CheckDone(s, "upgrade:" + name) ? 1 : 0;
            return true;
        }

        public static bool CheckDone(WorldSaveState s, string key) { return s.Variables.ContainsKey(Checks.Mark + key); }

        // ---- villagers as items
        // The cage and the town share one "rescued" flag. When villagers are items, the flag means "is in town", and inside
        // the villager's own cage room it is answered with whether that rescue was made.
        static readonly HashSet<string> Townsfolk = new HashSet<string>("dog duncan blacksmith crone innkeeper hunter inventor ash jinx rupert wynn".Split(' ').Select(x => "rescued_" + x));
        [ThreadStatic] static RoomInstance loading;
        [ThreadStatic] static bool direct;
        public static void Loading(RoomInstance r) { loading = r; }

        static string CageFlag()
        {
            var r = loading ?? (GlobalShare.World == null ? null : GlobalShare.World.CurrentRoom);
            if (r == null) return null;
            foreach (var p in r.GenericProps ?? new List<GenericProp>())
            {
                var l = p as WallLever;
                if (l != null && l.SaveActiveKey != null && Townsfolk.Contains(l.SaveActiveKey)) return l.SaveActiveKey;
            }
            return null;
        }

        // true = this read or write is about the cage, not about the town
        public static bool AboutCage(WorldSaveState s, string name, out string check)
        {
            check = null;
            if (direct || name == null || !name.StartsWith("rescued_") || !IsApSave(s) || Read(s, VillagerKey) == 0 || name != CageFlag()) return false;
            check = "rescue:" + name.Substring(8);
            return true;
        }

        // Moving into town is not a rescue, so it must not count as that check.
        public static bool AboutTown(WorldSaveState s, string name) { return name != null && IsApSave(s) && Read(s, VillagerKey) != 0 && Townsfolk.Contains(name); }

        static void MoveIn(string who, string name, string from)
        {
            direct = true;
            try { GlobalShare.WorldSaveState.SetVarible("rescued_" + who, 1); }
            finally { direct = false; }
            Session.Say(name + " came to town" + from);
        }

        // ---- experience from enemies
        public static int Experience(int xp)
        {
            int percent = IsApSave(GlobalShare.WorldSaveState) ? Read(GlobalShare.WorldSaveState, XpKey) : 0;
            if (percent <= 0 || percent == 100 || xp <= 0) return xp;
            return (int)Math.Min(1000000L, Math.Max(1L, (long)xp * percent / 100));
        }

        // ---- more settings that live in the save. 0 = this save doesn't use it.
        static int Setting(string key) { var s = GlobalShare.WorldSaveState; return IsApSave(s) ? Read(s, key) : 0; }
        public static bool MapShown { get { return Setting(MapKey) != 0; } }
        public static bool TextInstant { get { return Setting(TextKey) != 0; } }
        // With the White Mask on, the game draws the bars itself.
        public static bool HealthBars { get { var head = GlobalShare.LocalPlayer.EQHead; return Setting(BarsKey) != 0 && (head == null || head.ID != "head_whitemask"); } }
        public static int BarWidth(int hp, int max) { return max <= 0 ? 0 : Math.Max(0, Math.Min(11, (int)((float)hp / max * 11f))); }
        public static bool SoftLanding { get { return Setting(LandingKey) != 0; } }

        // Not while pushing a block or during the ending, where the game sets the pace.
        public static float Speed(Player p, float speed)
        {
            int percent = Setting(SpeedKey);
            return percent <= 100 || p.IsPushingObject || GlobalShare.World.IsEnding ? speed : speed * percent / 100f;
        }

        // The game falls at plain walking speed and ignores every speed bonus, so a fast jump slowed down halfway.
        public static float FallSpeed(Player p, float speed)
        {
            if (speed == 0f || !IsApSave(GlobalShare.WorldSaveState) || GlobalShare.World.IsEnding || p.EnableEndingSlowdown) return speed;
            float wanted = p.GetAttemptedHorizontalSpeed(); // the speed on the way up, with all bonuses
            return p.LastMovement == MovementState.Walking ? wanted * 0.65f : wanted; // walking off a ledge is slower, as always
        }

        // ---- dying: back to town instead of the game over screen
        static bool waking;
        static readonly FieldInfo BossStep = typeof(BossRoom).GetField("step", BindingFlags.Instance | BindingFlags.NonPublic);
        // False = the normal game over
        public static bool Respawn()
        {
            var s = GlobalShare.WorldSaveState;
            var w = GlobalShare.World;
            if (Setting(RespawnKey) == 0 || s.IsMortal || w.IsEnding || !s.ScreensExplored.Any(c => c.Id == Checks.TownRoom)) return false;
            GlobalShare.InputState.Reset();
            w.SpawnManager.ResetEnemies();
            w.CurrentTransition = TransitionAction.None; // whatever was going on is over
            w.ChangeRoom(w.OverWorldManager.RoomInstances[Checks.TownRoom]);
            w.roomChangeSpawnPoint = new Vector2(878f, 168f); // where the Warp Scroll lands
            waking = true;
            Log.Write("Died in room " + w.CurrentRoom.Id + ", back to town");
            return true;
        }
        // Runs when the town loads, right after the game put the player there
        public static void WakeUp(RoomInstance room)
        {
            if (!waking) return;
            waking = false;
            foreach (var r in GlobalShare.World.OverWorldManager.RoomInstances.Values)
            {
                var b = r.RoomBehavior as BossRoom;
                if (b != null) BossStep.SetValue(b, Enum.ToObject(BossStep.FieldType, 0)); // a half finished victory must not go on later
            }
            var p = GlobalShare.LocalPlayer;
            p.Refill();
            p.LockMoveState = false;
            p.IsVisible = true;
            GlobalShare.FreezeWorld = false;
            GlobalShare.FreezeHazards = false;
            p.UnlockControls();
            if (p.Movement != MovementState.Standing) p.ChangeState(MovementState.Standing);
            nextWakeText = true;
        }
        static bool nextWakeText;

        // Coins and money bags. Everything else hands gold over exactly where the player stands.
        static int goldBefore, goldAfter;
        public static int Gold(int amount, Vector2 position)
        {
            goldBefore = 0;
            int percent = Setting(GoldKey);
            if (percent <= 0 || amount <= 0 || position == GlobalShare.LocalPlayer.Position) return amount;
            goldBefore = amount;
            return goldAfter = (int)Math.Max(1L, (long)amount * percent / 100);
        }
        // The game shows the amount right after handing it over.
        public static int GoldShown(int amount) { bool same = goldBefore != 0 && goldBefore == amount; goldBefore = 0; return same ? goldAfter : amount; }

        // Extra tries when an enemy dropped nothing. 250% = one more try, and half of the time another one.
        static readonly Random Luck = new Random();
        public static int ExtraDropTries()
        {
            int percent = Setting(DropKey);
            if (percent <= 100) return 0;
            return percent / 100 - 1 + (Luck.Next(100) < percent % 100 ? 1 : 0);
        }

        // ---- Kade and Grant want items that only enemies drop. After talking to them, say which enemies.
        public static void QuestHint(NPC npc)
        {
            var s = GlobalShare.WorldSaveState;
            string id = npc == null ? null : npc.NPCId, item, flag; int need;
            if (id == "Kade") { item = "food_venison"; flag = "hunter_meat"; need = 4; }
            else if (id == "Grant") { item = "ing_Platinum"; flag = "grant_platinum"; need = 3; }
            else return;
            if (!IsApSave(s) || Read(s, QuestKey) == 0 || Read(s, flag) != 0) return;
            var en = GlobalShare.LocalPlayer.GetItemEnumerator(); int have = 0;
            while (en.MoveNext()) if (en.Current != null && en.Current.ID == item) have += en.Current.Count;
            if (have >= need) return;
            // The same cut as the logic: only drops common enough to go hunting for.
            var from = new List<KeyValuePair<int, string>>();
            foreach (var k in Database.EnemySpawnInfo)
            {
                string name; var d = k.Value;
                if (!ApTables.FarmedEnemies.TryGetValue(k.Key.Name, out name)) continue;
                int rate = Math.Min(d.UncommonDrop == item && d.UncommonDropRate > 0 ? d.UncommonDropRate : 99, d.RareDrop == item && d.RareDropRate > 0 ? d.RareDropRate : 99);
                if (rate <= 2) from.Add(new KeyValuePair<int, string>(rate, name));
            }
            if (from.Count == 0) return;
            var show = from.OrderBy(k => k.Key).ThenBy(k => k.Value).Take(3).Select(k => k.Value).ToList();
            string what = Database.GetItem(item).Name;
            Log.Write("Quest hint: " + what + " from " + string.Join(", ", show));
            foreach (var name in show) Session.Say(what + " drops from: " + name, false);
        }

        // ---- blue and yellow gear. 0 = older seed, 1 = normal, 2 = often, 3 = always, 4 = always yellow
        public static int GearQuality { get { return Setting(GearKey); } }
        // Gear from the multiworld gets the same roll as gear from a chest.
        static readonly System.Reflection.MethodInfo AddRolled = HarmonyLib.AccessTools.Method(typeof(Player), "AddItem", new[] { typeof(Item) });
        static void RollQuality(Item item)
        {
            if (GearQuality == 0 || Required.Contains(item.ID) || !GlobalShare.LocalPlayer.RareDropRoll()) return;
            item.MakeRare(Luck.Next(5) == 0 ? ItemRarity.Legendary : ItemRarity.Unique, GlobalShare.LocalPlayer.Stats.Level);
        }

        static bool IsTimed(Potion p) { return p != null && p.Duration > 0 && (p.PotionType == PotionType.Fury || p.PotionType == PotionType.Shield || p.PotionType == PotionType.SlowTime || p.PotionType == PotionType.Sight || p.PotionType == PotionType.Speed); }
        public static int PotionTime(Potion p) { int percent = Setting(PotionKey); return percent > 0 && IsTimed(p) ? p.Duration * percent / 100 : p.Duration; }
        // The description names the seconds
        static void Describe(Item i)
        {
            var p = i as Potion;
            if (IsTimed(p) && p.Description != null) p.Description = System.Text.RegularExpressions.Regex.Replace(p.Description, @"\d+", PotionTime(p).ToString());
        }
        // The game refreshes a running strength buff in the wrong slot when other effects run too, and can overwrite one of them.
        public static bool RefreshBuff(StatusEffectManager m, int duration, int str, int inte, int con, int lck)
        {
            if (!IsApSave(GlobalShare.WorldSaveState)) return true;
            var all = (StatusEffect[])AllEffects.GetValue(m);
            foreach (int i in (List<int>)ActiveEffects.GetValue(m))
                if (all[i].EffectType == StatusEffectType.StatBuff) { all[i].Initialize(duration, str, inte, con, lck); return false; }
            return true;
        }

        // ---- MP that comes back by itself. Only runs while the player does, so not in menus.
        static float regen;
        public static void Regen(Player p, float elapsed)
        {
            int perMinute = IsApSave(GlobalShare.WorldSaveState) ? Read(GlobalShare.WorldSaveState, RegenKey) : 0;
            if (perMinute <= 0 || !p.IsAlive || p.MPCurrent >= p.MPMax) { regen = 0f; return; }
            regen += elapsed * perMinute / 60f;
            if (regen < 1f) return;
            int whole = (int)regen;
            regen -= whole;
            p.MPCurrent = Math.Min(p.MPMax, p.MPCurrent + whole);
        }

        // ---- blessings and traps
        // A reloaded save gets its missing items again. Effects are over by then, so they only ever happen once per seed.
        // How far they got is kept in a small file next to the mod, because the save itself was rolled back.
        public static string EffectFile;
        static int effectsDone = -1, effectsFor;
        static bool FirstTime(int index)
        {
            if (effectsDone < 0 || effectsFor != Client.GameHash)
            {
                effectsDone = 0; effectsFor = Client.GameHash;
                try
                {
                    foreach (var line in System.IO.File.ReadAllLines(EffectFile))
                    { var p = line.Split(new[] { ' ' }); if (p.Length == 2 && p[0] == effectsFor.ToString()) effectsDone = int.Parse(p[1]); }
                }
                catch { }
            }
            if (index < effectsDone) return false;
            effectsDone = index + 1;
            try
            {
                var keep = System.IO.File.Exists(EffectFile) ? System.IO.File.ReadAllLines(EffectFile).Where(l => !l.StartsWith(effectsFor + " ")).ToList() : new List<string>();
                keep.Add(effectsFor + " " + effectsDone);
                System.IO.File.WriteAllLines(EffectFile, keep.ToArray());
            }
            catch { }
            return true;
        }

        static readonly FieldInfo AllEffects = typeof(StatusEffectManager).GetField("effects", BindingFlags.Instance | BindingFlags.NonPublic),
            ActiveEffects = typeof(StatusEffectManager).GetField("effectIndicesActive", BindingFlags.Instance | BindingFlags.NonPublic);
        // Changes the time left on a running buff. false = it is not running
        static bool Retime(StatusEffectManager m, StatusEffectType type, Func<int, int> change)
        {
            var all = (StatusEffect[])AllEffects.GetValue(m);
            foreach (int i in (List<int>)ActiveEffects.GetValue(m))
            {
                if (all[i].EffectType != type) continue;
                all[i].Duration = change((int)Math.Ceiling(all[i].Duration - all[i].LifetimeElapsed));
                all[i].LifetimeElapsed = 0f;
                return true;
            }
            return false;
        }
        static int WithWristlet(int seconds) { return GlobalShare.LocalPlayer.HasACC("accessory_ritualwristlet") ? seconds + seconds / 5 : seconds; }
        // Blessings of the same kind add up. Returns the time left as text.
        static string Bless(StatusEffectType type)
        {
            var m = GlobalShare.LocalPlayer.StatusEffects;
            int time = Client.BlessingSeconds, left = WithWristlet(time);
            if (!Retime(m, type, rest => left = rest + WithWristlet(time))) m.Add(type, time);
            return left / 60 + ":" + (left % 60).ToString("00");
        }
        // A shrine restarts a running buff at full time, but must never shorten one that has longer left. false = done here
        public static bool ShrineBuff(StatusEffectManager m, StatusEffectType type, int duration)
        {
            if (type != StatusEffectType.Fortune && type != StatusEffectType.Experience && type != StatusEffectType.Protection) return true;
            if (!IsApSave(GlobalShare.WorldSaveState)) return true;
            return !Retime(m, type, rest => Math.Max(rest, WithWristlet(duration)));
        }

        static void Effect(string what, string from)
        {
            var p = GlobalShare.LocalPlayer;
            switch (what)
            {
                case "fortune": Session.Say("You feel fortunate (" + Bless(StatusEffectType.Fortune) + ")" + from); break;
                case "xp": Session.Say("You feel open to learning (" + Bless(StatusEffectType.Experience) + ")" + from); break;
                case "protection": Session.Say("You feel protected (" + Bless(StatusEffectType.Protection) + ")" + from); break;
                case "poison":
                    // One damage every three seconds, for at most a third of the current health, so it can't kill by itself.
                    p.StatusEffects.Add(StatusEffectType.Poison, Math.Max(2, Math.Min(90, p.HPCurrent / 3 * 3 + 1)));
                    Session.Say("Poison Trap!" + from); break;
                case "web":
                    p.StatusEffects.Add(StatusEffectType.Stunned);
                    p.ChangeState(MovementState.Tangled);
                    Session.Say("Web Trap!" + from); break;
                case "weakness":
                    p.StatusEffects.AddBuff(60, -Math.Max(1, p.Stats.STR / 3), 0, 0, 0);
                    Session.Say("Weakness Trap!" + from); break;
                case "curse":
                    p.StatusEffects.Add(StatusEffectType.Cursed, 60);
                    Session.Say(Cursed ? "Curse Trap! You can't heal" + from : "The Elven Necklace blocked a curse" + from); break;
                case "warp":
                    Session.Say("Warp Trap!" + from);
                    if (GlobalShare.World.CurrentRoom.Id != Checks.TownRoom) p.ChangeState(MovementState.Warping);
                    break;
            }
        }

        // The game has a Cursed status with an icon and a label, but it never got an effect. Here it stops all healing.
        static bool Cursed { get { var p = GlobalShare.LocalPlayer; return p != null && p.StatusEffects != null && p.StatusEffects.Contains(StatusEffectType.Cursed); } }
        static int cursedHp = -1;
        static void HoldHealth()
        {
            var p = GlobalShare.LocalPlayer;
            if (!Cursed) { cursedHp = -1; return; }
            // Covers everything that raises health directly: hot springs, weapons, level ups.
            if (cursedHp >= 0 && p.HPCurrent > cursedHp) p.HPCurrent = cursedHp;
            cursedHp = p.HPCurrent;
        }
        public static bool HealBlocked() { return Cursed; }
        static readonly MethodInfo CureOne = typeof(StatusEffectManager).GetMethod("Cure", BindingFlags.Instance | BindingFlags.NonPublic, null, new[] { typeof(StatusEffectType) }, null);
        public static void LiftCurse()
        {
            if (!Cursed) return;
            CureOne.Invoke(GlobalShare.LocalPlayer.StatusEffects, new object[] { StatusEffectType.Cursed });
            cursedHp = -1;
            Session.Say("The curse is lifted");
        }
        // The menu has already taken the item when it is used, so it goes back. false = not used
        public static bool MayUse(Item item)
        {
            if (!Cursed) return true;
            var potion = item as Potion;
            if (item.Type != ItemType.Food && (potion == null || potion.PotionType != PotionType.Health)) return true;
            GlobalShare.LocalPlayer.AddItem(item.ID, 1);
            SoundHelper.Play(SoundHelper.SoundEffectType.Menu_Error);
            Session.Say("You are cursed and can't heal");
            return false;
        }

        // ---- enemy drops
        static Dictionary<Type, EnemySpawnData> normalDrops;
        static void SetDrops(Dictionary<string, object[]> drops)
        {
            if (normalDrops == null)
            {
                if (drops == null) return;
                normalDrops = Database.EnemySpawnInfo.ToDictionary(k => k.Key, k => new EnemySpawnData { UncommonDrop = k.Value.UncommonDrop, UncommonDropRate = k.Value.UncommonDropRate, RareDrop = k.Value.RareDrop, RareDropRate = k.Value.RareDropRate });
            }
            int n = 0;
            foreach (var k in Database.EnemySpawnInfo)
            {
                EnemySpawnData o;
                if (!normalDrops.TryGetValue(k.Key, out o)) continue;
                k.Value.UncommonDrop = o.UncommonDrop; k.Value.UncommonDropRate = o.UncommonDropRate;
                k.Value.RareDrop = o.RareDrop; k.Value.RareDropRate = o.RareDropRate;
                object[] d;
                if (drops == null || !drops.TryGetValue(k.Key.Name, out d) || d.Length != 4) continue;
                string u = Convert.ToString(d[0]), r = Convert.ToString(d[2]);
                int ur = Convert.ToInt32(d[1]), rr = Convert.ToInt32(d[3]);
                if (ur > 0 && Database.GetItemDefinition(u) == null || rr > 0 && Database.GetItemDefinition(r) == null) { Log.Write("Unknown drop for " + k.Key.Name + ": " + u + ", " + r); continue; }
                k.Value.UncommonDrop = u; k.Value.UncommonDropRate = ur; k.Value.RareDrop = r; k.Value.RareDropRate = rr;
                n++;
            }
            Log.Write("  enemy drops: " + (drops == null ? "normal" : n + " enemies changed"));
        }

        // ---- a check was just made
        public static void Checked(string key, string label)
        {
            int id;
            if (key == "boss:ulak") { SendGoal(); Session.Say("You beat Chasm!"); return; }
            if (!ApTables.LocationIds.TryGetValue(key, out id) || !Withhold(key)) return;
            if (!Matches(GlobalShare.WorldSaveState) || !Client.Connected) { Session.Say("Check saved, sent when connected: " + label); return; }
            Client.SendChecks(new[] { id });
            var sc = Client.Scout(id);
            if (sc == null) Session.Say("Check: " + label);
            else if (!sc.Mine) Session.Say("Sent " + sc.Item + " to " + sc.Player);
            Log.Write("  sent " + ApTables.LocationNames[key] + (sc == null ? "" : " = " + sc.Item + " for " + sc.Player));
        }

        static void SendGoal()
        {
            if (!Matches(GlobalShare.WorldSaveState) || !Client.Connected) return;
            Client.SendGoal();
            Log.Write("GOAL sent");
        }

        // ---- every frame
        static int seenGeneration;
        static WorldSaveState seenSave;
        static DateTime nextItem;

        public static void SessionStarted(WorldSaveState s)
        {
            seenSave = null;
            waking = nextWakeText = false;
            SetDrops(Matches(s) ? Client.Drops : null);
            foreach (var id in Required) { var d = Database.GetItemDefinition(id); if (d != null) d.IsUndroppable = true; }
            foreach (var d in Database.GetItemByType<Potion>(ItemType.Potion, false)) Describe(d);
            var e = GlobalShare.LocalPlayer.GetItemEnumerator();
            while (e.MoveNext()) if (e.Current != null) { Describe(e.Current); if (Required.Contains(e.Current.ID)) e.Current.IsUndroppable = true; }

            if (Client == null) { if (IsApSave(s)) Session.Say("Archipelago save, but not connected. Checks are kept for later."); }
            else if (!IsApSave(s)) Session.Say("This is not an Archipelago save. Start a new game for your multiworld.");
            else if (!Matches(s)) Session.Say("This save belongs to a different multiworld or slot.");
            else Session.Say("Archipelago ready: " + Client.SlotName);
            Log.Write("  AP: save " + (IsApSave(s) ? "bound" : "not bound") + ", client " + (Client == null ? "none" : Matches(s) ? "matches" : "does not match") + ", items given " + Read(s, ItemsKey));
        }

        public static void Tick(World w)
        {
            string text;
            HoldHealth();
            if (nextWakeText) { nextWakeText = false; Session.Say("You wake up in town"); }
            ReturnFlags(); // normally done already
            if (Client == null) return;
            while (Client.Notices.TryDequeue(out text)) Session.Say(text);
            var s = GlobalShare.WorldSaveState;
            if (!Matches(s)) { while (Client.Deaths.TryDequeue(out text)) { } return; }

            if (Client.Connected && (seenGeneration != Client.Generation || !ReferenceEquals(seenSave, s)))
            {
                seenGeneration = Client.Generation; seenSave = s;
                // The game fills in the entries of enemies that are not on the map. Those could never be earned, so they count at once.
                foreach (var t in s.EnemiesKilled.Where(k => k.Value.Unlocked).Select(k => k.Key).ToList()) Killed(s, t);
                var missing = ApTables.LocationIds.Where(k => CheckDone(s, k.Key) && Withhold(k.Key) && !Client.ServerHas(k.Value)).Select(k => k.Value).ToList();
                if (missing.Count > 0) { Client.SendChecks(missing); Log.Write("  sent " + missing.Count + " earlier checks"); }
                if (CheckDone(s, "boss:ulak")) SendGoal();
            }

            bool calm = Session.WarpBlockedBy(w, false) == null;
            if (Client.Deaths.TryDequeue(out text) && calm) Die(text);

            int given = Read(s, ItemsKey);
            if (calm && given < Client.ItemCount && DateTime.UtcNow >= nextItem)
            {
                nextItem = DateTime.UtcNow.AddSeconds(Client.ItemCount - given > 8 ? 0.1 : 0.35); // catch up faster after an older save
                var item = Client.ItemAt(given);
                // Counted first: an item that fails must not be tried again every frame.
                s.Variables[ItemsKey] = given + 1;
                if (item != null) Give(item, given);
            }
        }

        public static void Give(ApItem ap, int index)
        {
            string id;
            if (!ApTables.Items.TryGetValue(ap.Id, out id)) { Log.Write("Unknown item id " + ap.Id); return; }
            var p = GlobalShare.LocalPlayer;
            string from = Client.IsMe(ap.Player) ? "" : " from " + Client.PlayerName(ap.Player);
            if (id.StartsWith("villager:"))
            {
                string who = id.Substring(9);
                Log.Write("GOT villager " + who + from);
                MoveIn(who, ApTables.VillagerNames[who], from);
                SoundHelper.Play(SoundHelper.SoundEffectType.PickupItem);
                return;
            }
            if (id.StartsWith("effect:"))
            {
                bool now = FirstTime(index);
                Log.Write("GOT effect " + id.Substring(7) + from + (now ? "" : ", already happened"));
                if (now) Effect(id.Substring(7), from);
                return;
            }
            var item = Database.GetItem(id);
            Log.Write("GOT " + item.Name + " (" + id + ")" + from);
            suppress = null;
            if (id == "elixir_life") { p.Stats.HP += 3; p.HPCurrent = p.HPMax; Session.Say("Got Max HP up" + from); }
            else if (id == "elixir_mana") { p.Stats.MP += 2; p.MPCurrent = p.MPMax; Session.Say("Got Max MP up" + from); }
            else
            {
                if (Required.Contains(id)) item.IsUndroppable = true;
                RollQuality(item);
                AddRolled.Invoke(p, new object[] { item });
                Session.Say("Got " + (item.Rarity == ItemRarity.Legendary ? "yellow " : item.Rarity == ItemRarity.Unique ? "blue " : "") + item.Name + from);
                if (id == "accessory_ulakpendant") Session.Say("Wear the pendant to open the Temple gate");
            }
            if (item.Type != ItemType.PowerUp) SoundHelper.Play(SoundHelper.SoundEffectType.PickupItem);
        }

        // ---- death link
        static bool dying;
        static void Die(string cause)
        {
            Session.Say(cause);
            Log.Write("Death link: " + cause);
            dying = true;
            try { GlobalShare.LocalPlayer.HPCurrent = 0; GlobalShare.LocalPlayer.ChangeState(MovementState.Dead); }
            finally { dying = false; }
        }

        public static void PlayerDied()
        {
            if (dying || !Matches(GlobalShare.WorldSaveState) || !Client.DeathLink) return;
            Client.SendDeath(Client.SlotName + " fell in the Chasm");
            Log.Write("Death link sent");
        }
    }
}
