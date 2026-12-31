using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Chasm;
using Chasm.Gameplay;
using HarmonyLib;
using Microsoft.Xna.Framework.Input;

namespace ChasmAP
{
    static class Patches
    {
        const BindingFlags BF = BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
        static int failed;

        public static void Apply()
        {
            var h = new Harmony("ap.chasm");
            // Tiny functions first. Patching a function compiles it, and .NET may copy a tiny one that is not patched yet right into it.
            One(h, typeof(WorldSaveState), "SetVarible", "FlagBefore", null, typeof(string), typeof(int));
            One(h, typeof(Chasm.Graphics.MessageDisplayer), "AddStatusMessage", "MessageBefore", null, typeof(string));
            One(h, typeof(Chasm.Graphics.MessageDisplayer), "AddStatusMessage", "ShownBefore", null, typeof(string), typeof(bool), typeof(Microsoft.Xna.Framework.Color));
            One(h, typeof(WorldSaveState), "GetValue", "GetValueBefore", null, typeof(string));
            One(h, typeof(WorldSaveState), "GetVarible", "GetValueBefore", null, typeof(string));
            One(h, typeof(WorldSaveState), "GetBoolValue", "GetBoolBefore", null, typeof(string));
            One(h, typeof(WorldSaveState), "GetBoolVarible", "GetBoolBefore", null, typeof(string));
            One(h, typeof(Player), "HasACC", "WornBefore", null, typeof(string));
            One(h, typeof(Player), "AddGold", "GoldBefore", null);
            One(h, typeof(Chasm.Graphics.MessageDisplayer), "AddGoldMessage", "GoldMessageBefore", null);
            // everything else
            One(h, typeof(StatusEffectManager), "AddBuff", "StrengthBefore", null);
            One(h, typeof(Player), "GetAttemptedHorizontalSpeed", null, "SpeedAfter");
            One(h, typeof(Conversation), "Finish", null, "TalkAfter");
            One(h, typeof(Player), "RareDropRoll", null, "RollAfter");
            One(h, typeof(Item), "MakeRare", "RareBefore", null);
            One(h, typeof(Player), "UpdateMovement", null, "FallAfter");
            One(h, typeof(Chasm.Menus.MenuManager), "ShowDied", "DiedBefore", null);
            One(h, typeof(Enemy), "Draw", null, "EnemyDrawn", typeof(Microsoft.Xna.Framework.Graphics.SpriteBatch));
            One(h, typeof(Enemy), "TryDrop", null, "DropAfter");
            One(h, typeof(Chasm.Menus.DialogueMenu), "Update", null, "TextAfter");
            One(h, typeof(Chasm.Menus.MapMenu), "InitializeSubArea", null, "MapAreaAfter");
            One(h, typeof(Chasm.Menus.MapMenu), "DrawBackgrounds", "MapRoomBefore", null);
            One(h, typeof(TreasureChest), "Activated", null, "ChestOpened");
            One(h, typeof(GemChest), "Activated", null, "PropOpened");
            One(h, typeof(GemChest), "SpawnTreasure", "GemReward", null);
            One(h, typeof(Journal), "Activated", null, "PropOpened");
            One(h, typeof(Pickup), "Initialize", null, "PedestalAfter", typeof(PickupType), typeof(Item), typeof(Microsoft.Xna.Framework.Vector2), typeof(Microsoft.Xna.Framework.Vector2), typeof(bool), typeof(string));
            One(h, typeof(Pickup), "PlayerPickup", "PickupBefore", "PickupAfter");
            One(h, typeof(TempleGem), "Update", "GemBefore", "GemAfter");
            One(h, typeof(World), "Update", "WorldTick", null);
            One(h, typeof(bitkid.common.Scripting.Helper.ReflectionHelper), "GetMethodInfoByName", "PickMethod", null);
            // Archipelago
            One(h, typeof(TreasureChest), "SpawnTreasure", "ChestReward", null);
            One(h, typeof(Player), "AddItem", "AddItemBefore", null, typeof(Item), typeof(bool));
            One(h, typeof(Conversation), "Finish", "GiftBefore", "GiftAfter");
            One(h, typeof(RoomInstance), "Activate", "RoomBefore", "RoomAfter");
            One(h, typeof(WorldSaveState), "IntializeWorldData", "NewWorld", null);
            One(h, typeof(Player), "AddExperience", "ExperienceBefore", null, typeof(int), typeof(bool));
            One(h, typeof(Player), "AddHP", "HealBefore", null);
            One(h, typeof(Item), "Use", "UseBefore", null);
            One(h, typeof(Potion), "Use", "PotionBefore", "PotionAfter");
            One(h, typeof(Savepoint), "Activated", "Lift", null);
            One(h, typeof(Fountain), "Activated", "Lift", null);
            One(h, typeof(Shrine), "Activated", "LiftShrine", null);
            One(h, typeof(WorldSaveState), "KilledEnemy", null, "KilledAfter", typeof(Type), typeof(bool));
            One(h, typeof(Player), "Update", null, "PlayerAfter", typeof(float));
            One(h, typeof(BossRoom), "Intialize", null, "BossRoomAfter", typeof(RoomInstance));
            One(h, typeof(BossRoom), "BossKilled", "BossKilledBefore", null, typeof(Boss));
            One(h, typeof(StatusEffectManager), "Add", "BuffBefore", null, typeof(StatusEffectType), typeof(int));
            One(h, typeof(Player), "Kill", null, "Died");
            Log.Write(failed == 0 ? "All 49 patches applied" : failed + " patch(es) FAILED");
        }

        static void One(Harmony h, Type t, string name, string pre, string post, params Type[] sig)
        {
            try
            {
                var m = sig.Length > 0 ? t.GetMethod(name, BF, null, sig, null) : t.GetMethod(name, BF);
                if (m == null) throw new MissingMethodException(t.Name, name);
                h.Patch(m, Mine(pre), Mine(post));
            }
            catch (Exception e) { failed++; Log.Write("PATCH FAILED " + t.Name + "." + name + ": " + e); }
        }

        static HarmonyMethod Mine(string n) { return n == null ? null : new HarmonyMethod(typeof(Patches).GetMethod(n, BF)); }

        // A mistake in the mod must never stop the game, so every hook is guarded.
        static readonly HashSet<string> Reported = new HashSet<string>();
        static void Safe(string where, Action a)
        {
            try { a(); }
            catch (Exception e) { string t = "ERROR in " + where + ": " + e; if (Reported.Add(t)) Log.Write(t); }
        }

        // The game's scripts look a method up by name and take the first match, relying on .NET listing methods in
        // the order they were written. Harmony's own lookups can reorder that list, so the wrong overload gets picked
        // (Camera2D.CameraShake crashed new games). This restores the original order.
        static bool PickMethod(Type t, string name, ref MethodInfo __result)
        {
            try { __result = Pick(t.GetMethods(), t, name); return false; }
            catch (Exception e) { Log.Write("ERROR in method lookup: " + e); return true; }
        }

        public static MethodInfo Pick(MethodInfo[] all, Type t, string name)
        {
            for (var level = t; level != null; level = level.BaseType)
            {
                MethodInfo best = null;
                foreach (var m in all)
                    if (m.Name == name && m.DeclaringType == level && (best == null || m.MetadataToken < best.MetadataToken)) best = m;
                if (best != null) return best;
            }
            foreach (var m in all) if (m.Name == name) return m;
            return null;
        }

        static void ChestOpened(TreasureChest __instance)
        {
            Safe("chest", () => Checks.Found(Checks.ChestKey(__instance), "gave " + (__instance.ItemDrop == null ? "nothing" : __instance.ItemDrop.ID)));
        }

        static void PropOpened(GenericProp __instance)
        {
            Safe("prop", () => Checks.Found(Checks.PropKey(__instance is Journal ? "journal" : "gem", __instance), null));
        }

        static void PickupBefore(Pickup __instance, Item ___item, ref string ___saveKey, out string __state)
        {
            string key = null, saveKey = ___saveKey;
            Safe("pickup", () =>
            {
                if (!__instance.Active || ___item == null || string.IsNullOrEmpty(saveKey)) return;
                if (___item.Type == ItemType.PowerUp || ___item.Type == ItemType.Key || ___item.Type == ItemType.Spell) key = "upgrade:" + ___item.ID;
                else if (saveKey == "familiardropped" && ApGame.Withhold("floor:birdhat")) key = "floor:birdhat"; // brown or blue, one check
                else key = "item:" + GlobalShare.World.CurrentRoom.Id + ":" + ___item.ID;
            });
            __state = key;
            // The save key of an upgrade is the ability itself, so it must not be set here.
            if (key != null && ApGame.Withhold(key)) { ApGame.Suppress(___item.ID); if (!key.StartsWith("floor:")) ___saveKey = null; }
        }

        // only the picture changes, the pickup itself stays what it was
        static void PedestalAfter(Item item, bool droppedByPlayer, string saveStateKey, ref bitkid.common.Graphics.AtlasTexture ___texture, ref Microsoft.Xna.Framework.Rectangle ___sourceRect)
        {
            if (droppedByPlayer || item == null || string.IsNullOrEmpty(saveStateKey)) return;
            if (item.Type != ItemType.PowerUp && item.Type != ItemType.Key && item.Type != ItemType.Spell && saveStateKey != "familiardropped") return;
            Item look = null;
            Safe("pedestal", () => look = ApGame.OnPedestal(item));
            if (look == null) return;
            ___texture = look.Texture;
            ___sourceRect = look.SourceRectangle;
        }

        static void PickupAfter(Pickup __instance, string __state)
        {
            ApGame.Suppress(null);
            if (__state == null || __instance.Active) return;
            Safe("pickup", () => Checks.Found(__state, "picked up from the floor"));
        }

        static void GemBefore(bool ___pickedUp, out bool __state)
        {
            __state = ___pickedUp;
            if (!___pickedUp && ApGame.Withhold("upgrade:key_shadowgem")) ApGame.Suppress("key_shadowgem");
        }
        static void GemAfter(bool ___pickedUp, bool __state)
        {
            if (!__state) ApGame.Suppress(null);
            if (___pickedUp && !__state) Safe("shadow gem", () => Checks.Found("upgrade:key_shadowgem", null));
        }

        // false = no gems, the player holds up what the check held instead
        static bool GemReward(GemChest __instance)
        {
            bool normal = true;
            Safe("gem chest", () =>
            {
                string key = Checks.PropKey("gem", __instance);
                if (!ApGame.Withhold(key)) return;
                normal = false;
                ApGame.HoldUp(key);
            });
            return normal;
        }

        // false = the chest keeps its normal item to itself
        static bool ChestReward(TreasureChest __instance)
        {
            bool normal = true;
            Safe("chest reward", () =>
            {
                string key = Checks.ChestKey(__instance);
                if (ApGame.SwapPrize(key)) __instance.ItemDrop = Database.GetItem("potion_elixir");
                if (!ApGame.Withhold(key)) return;
                normal = false;
                ApGame.HoldUp(key);
            });
            return normal;
        }

        static bool AddItemBefore(Item item, ref bool __result)
        {
            if (!ApGame.BlockItem(item)) return true;
            __result = true;
            return false;
        }

        static bool ShownBefore(string message) { return message != ApGame.Silent && !ApGame.BlockMessage(message); }
        static bool MessageBefore(string message) { return !ApGame.BlockMessage(message); }

        // quest flag -> who, and the unique reward that is in the item pool instead
        static readonly Dictionary<string, string[]> Quests = new Dictionary<string, string[]>
        {
            {"blacksmith_hammer",new[]{"Dom",null}},{"crone_crystalball",new[]{"Narina",null}},{"innkeeper_flour",new[]{"Ethel",null}},{"wynn_cards",new[]{"Wynn",null}},
            {"duncan_stashes",new[]{"Duncan",null}},{"rupert_toy",new[]{"Rupert","accessory_rupertsring"}},{"ash_recipes",new[]{"Ash",null}},{"jinx_thieves",new[]{"Jinx","accessory_luckycharm"}},
            {"hunter_meat",new[]{"Kade","sword_hunting"}},{"grant_platinum",new[]{"Grant","accessory_detector"}},{"minemanager_allrescued",new[]{"J.Q.","accessory_lionring"}},
        };
        static void GiftBefore(Conversation __instance, out string __state)
        {
            string key = null;
            Safe("gift", () =>
            {
                if (__instance.GiveItem != null && __instance.GiveItem.Contains("shovel")) { key = "gift:shovel"; if (ApGame.Withhold(key)) ApGame.Suppress("shovel"); return; }
                string quest = __instance.SetWorldVariables == null ? null : __instance.SetWorldVariables.FirstOrDefault(v => Quests.ContainsKey(v));
                if (quest == null || !ApGame.Withhold("quest:" + quest)) return;
                key = "quest:" + quest;
                ApGame.Suppress(Quests[quest][1]);
            });
            __state = key;
        }
        static void GiftAfter(string __state)
        {
            if (__state == null) return;
            ApGame.Suppress(null);
            Safe("gift", () => Checks.Found(__state, null, __state == "gift:shovel" ? "Duncan's gift" : Quests[__state.Substring(6)][0] + "'s quest"));
        }

        static void RoomBefore(RoomInstance __instance)
        {
            Safe("room", () =>
            {
                if (!ApGame.IsApSave(GlobalShare.WorldSaveState)) return;
                ApGame.WakeUp(__instance);
                ApGame.Spawning(true);
                ApGame.LendFlags(__instance);
                ApGame.Loading(__instance);
                foreach (var p in (__instance.GenericProps ?? new List<GenericProp>()).Concat(__instance.RandomProps ?? new List<GenericProp>()))
                { var c = p as TreasureChest; if (c != null) c.IsMagicallyHidden = false; }
            });
        }
        static void RoomAfter() { ApGame.ReturnFlags(); ApGame.Spawning(false); ApGame.Loading(null); }

        static bool GetValueBefore(WorldSaveState __instance, string name, ref int __result)
        {
            int v;
            string check;
            if (ApGame.AboutCage(__instance, name, out check)) { __result = ApGame.CheckDone(__instance, check) ? 1 : -1; return false; }
            if (name == null || !ApGame.PickupTaken(__instance, name, out v)) return true;
            __result = v;
            return false;
        }

        static bool GetBoolBefore(WorldSaveState __instance, string name, ref bool __result)
        {
            string check;
            if (!ApGame.AboutCage(__instance, name, out check)) return true;
            __result = ApGame.CheckDone(__instance, check);
            return false;
        }

        static void NewWorld(WorldSaveState worldData) { Safe("new world", () => ApGame.NewWorld(worldData)); }
        // showFx is only off when the game sets a level directly
        static void ExperienceBefore(ref int xp, bool showFx)
        {
            int v = xp;
            if (showFx) Safe("experience", () => v = ApGame.Experience(v));
            xp = v;
        }
        static bool HealBefore(ref int __result) { if (!ApGame.HealBlocked()) return true; __result = 0; return false; }
        static bool UseBefore(Item __instance) { bool ok = true; Safe("use", () => ok = ApGame.MayUse(__instance)); return ok; }
        static bool PotionBefore(Potion __instance, out int __state)
        {
            int time = __state = __instance.Duration;
            if (!UseBefore(__instance)) return false;
            Safe("potion", () => time = ApGame.PotionTime(__instance));
            __instance.Duration = time;
            return true;
        }
        static bool WornBefore(string id, ref bool __result) { if (id != "accessory_featherwristlet" || !ApGame.SoftLanding) return true; __result = true; return false; }
        static void GoldBefore(ref int amount, Microsoft.Xna.Framework.Vector2 position) { int v = amount; Safe("gold", () => v = ApGame.Gold(v, position)); amount = v; }
        static void GoldMessageBefore(ref int val) { val = ApGame.GoldShown(val); }
        static bool StrengthBefore(StatusEffectManager __instance, int duration, int str, int inte, int con, int lck) { bool go = true; Safe("strength", () => go = ApGame.RefreshBuff(__instance, duration, str, inte, con, lck)); return go; }

        static void SpeedAfter(Player __instance, ref float __result) { float v = __result; if (v == 0f) return; Safe("speed", () => v = ApGame.Speed(__instance, v)); __result = v; }
        // Falling -> Falling is the one case where the game has just set the speed itself
        static void FallAfter(Player __instance, MovementState __result)
        {
            if (__result != MovementState.Falling || __instance.Movement != MovementState.Falling) return;
            float v = __instance.Velocity.X;
            Safe("fall speed", () => v = ApGame.FallSpeed(__instance, v));
            __instance.Velocity.X = v;
        }
        static bool DiedBefore() { bool back = false; Safe("respawn", () => back = ApGame.Respawn()); return !back; }

        // the same bar as the White Mask's
        static void EnemyDrawn(Enemy __instance, Microsoft.Xna.Framework.Graphics.SpriteBatch spriteBatch, int ___MaxHP)
        {
            if (!ApGame.HealthBars) return;
            Safe("health bar", () =>
            {
                int x = (int)__instance.GroundPosition.X - 5, y = (int)(__instance.GroundPosition.Y - __instance.Bounds.Height - 9);
                spriteBatch.Draw(bitkid.common.Utility.WhitePixel, new Microsoft.Xna.Framework.Rectangle(x, y, 11, 1), new Microsoft.Xna.Framework.Color(33, 33, 33) * 0.8f);
                spriteBatch.Draw(bitkid.common.Utility.WhitePixel, new Microsoft.Xna.Framework.Rectangle(x, y, ApGame.BarWidth(__instance.HP, ___MaxHP), 1), ColorPalette.UIRed2 * 0.8f);
            });
        }

        static void TalkAfter(NPC npc) { Safe("quest hint", () => ApGame.QuestHint(npc)); }
        static bool rolling;
        static void RollAfter(Player __instance, ref bool __result)
        {
            int q = ApGame.GearQuality;
            if (__result || rolling || q < 2) return;
            if (q > 2) { __result = true; return; }
            rolling = true;
            try { for (int i = 0; i < 2 && !__result; i++) __result = __instance.RareDropRoll(); }
            finally { rolling = false; }
        }
        static void RareBefore(ref ItemRarity rarity) { if (rarity == ItemRarity.Unique && ApGame.GearQuality == 4) rarity = ItemRarity.Legendary; }

        static bool dropping;
        static void DropAfter(Enemy __instance, DamageInfo info, EnemySpawnData data, bool rare, MethodBase __originalMethod, ref bool __result)
        {
            if (__result || dropping) return;
            bool got = false;
            Safe("drop rate", () =>
            {
                dropping = true;
                try { for (int i = ApGame.ExtraDropTries(); i > 0 && !got; i--) got = (bool)__originalMethod.Invoke(__instance, new object[] { info, data, rare }); }
                finally { dropping = false; }
            });
            __result = got;
        }

        static void TextAfter(ref int ___revealPos, int ___revealLength) { if (___revealPos < ___revealLength && ApGame.TextInstant) ___revealPos = ___revealLength; }

        // ---- rooms on the map that were not visited yet. Only drawn, never marked as explored.
        static void MapAreaAfter(int ___CurrentArea, List<int> ____currentSubAreas)
        {
            Safe("map", () =>
            {
                var s = GlobalShare.WorldSaveState;
                if (!ApGame.MapShown || ___CurrentArea < 0 || ___CurrentArea >= s.AreasExplored.Count) return;
                Area area;
                if (!GlobalShare.World.OverWorldManager.Areas.TryGetValue(s.AreasExplored[___CurrentArea], out area)) return;
                foreach (int id in area.Keys)
                    if (!____currentSubAreas.Contains(id) && area[id].Count > 0 && !area[id][0].ContainsFlag(RoomFlags.Secret)) ____currentSubAreas.Add(id);
            });
        }
        static void MapRoomBefore(Chasm.Menus.MapMenu __instance, Microsoft.Xna.Framework.Graphics.SpriteBatch sb, RoomInstance roomInstance, Microsoft.Xna.Framework.Point location, Microsoft.Xna.Framework.Point centerOffset, int ___cellWidth)
        {
            if (!ApGame.MapShown || roomInstance.Area == "Unknown") return;
            Safe("map room", () =>
            {
                foreach (var r in Unvisited(roomInstance, __instance.TranslateMapToScreen(roomInstance.X, roomInstance.Y, location, centerOffset), ___cellWidth))
                    sb.Draw(bitkid.common.Utility.WhitePixel, r.Key, r.Value);
            });
        }
        public static IEnumerable<KeyValuePair<Microsoft.Xna.Framework.Rectangle, Microsoft.Xna.Framework.Color>> Unvisited(RoomInstance room, Microsoft.Xna.Framework.Point at, int cell)
        {
            var line = new Microsoft.Xna.Framework.Color(96, 96, 108);
            var fill = room.ContainsFlag(RoomFlags.Portal) ? new Microsoft.Xna.Framework.Color(128, 84, 28) : room.ContainsFlag(RoomFlags.CampFire) ? new Microsoft.Xna.Framework.Color(110, 14, 30) : new Microsoft.Xna.Framework.Color(44, 44, 52);
            Func<int, int, int, int, Microsoft.Xna.Framework.Color, KeyValuePair<Microsoft.Xna.Framework.Rectangle, Microsoft.Xna.Framework.Color>> box = (x, y, w, h, c) => new KeyValuePair<Microsoft.Xna.Framework.Rectangle, Microsoft.Xna.Framework.Color>(new Microsoft.Xna.Framework.Rectangle(x, y, w, h), c);
            int wide = room.Template.Width, high = room.Template.Height;
            for (int i = 0; i < wide; i++)
                for (int j = 0; j < high; j++)
                {
                    if (GlobalShare.WorldSaveState.ScreensExplored.Contains(new RoomCordinate(room.Id, i, j))) continue;
                    int x = at.X + (cell + 1) * i, y = at.Y + (cell + 1) * j;
                    yield return box(x - 1, y - 1, cell + 2, cell + 2, fill);
                    if (j == 0) yield return box(x - 1, y - 1, cell + 2, 1, line);
                    if (j == high - 1) yield return box(x - 1, y + cell, cell + 2, 1, line);
                    if (i == 0) yield return box(x - 1, y - 1, 1, cell + 2, line);
                    if (i == wide - 1) yield return box(x + cell, y - 1, 1, cell + 2, line);
                    if (i == 0 && room.LeftDoors.ContainsKey(j)) yield return box(x - 1, y + 2, 1, 1, fill);
                    if (i == wide - 1 && room.RightDoors.ContainsKey(j)) yield return box(x + cell, y + 2, 1, 1, fill);
                }
        }

        static void PotionAfter(Potion __instance, int __state) { __instance.Duration = __state; if (__instance.PotionType == PotionType.PoisonAntidote) Safe("cure", ApGame.LiftCurse); }
        static void KilledAfter(WorldSaveState __instance, Type t) { Safe("bestiary", () => ApGame.Killed(__instance, t)); }
        static void PlayerAfter(Player __instance, float elapsedTime) { Safe("regen", () => ApGame.Regen(__instance, elapsedTime)); }
        static void BossRoomAfter(BossRoom __instance, RoomInstance instance) { Safe("boss room", () => ApGame.BossRoomReady(__instance, instance)); }
        static bool BossKilledBefore(BossRoom __instance, Boss enemy) { bool done = false; Safe("boss chest", () => done = ApGame.LeaveChest(__instance, enemy)); return !done; }
        static bool BuffBefore(StatusEffectManager __instance, StatusEffectType effectType, int duration) { bool go = true; Safe("buff", () => go = ApGame.ShrineBuff(__instance, effectType, duration)); return go; }
        static void Lift() { Safe("cure", ApGame.LiftCurse); }
        static void LiftShrine(Shrine __instance) { if (__instance.Type == ShrineType.Healing) Safe("cure", ApGame.LiftCurse); }
        static void Died() { Safe("death", ApGame.PlayerDied); }

        // false = the flag must not be set, because it would move the villager into town
        static bool FlagBefore(WorldSaveState __instance, string name, int variable)
        {
            string check = null;
            bool cage = false;
            Safe("cage", () => cage = ApGame.AboutCage(__instance, name, out check));
            if (cage && variable > 0)
            {
                Safe("rescue", () => Checks.Found(check, null, Checks.Rescues[name.Substring(8)]));
                return false;
            }
            Safe("flag", () =>
            {
                if (variable <= 0 || !ReferenceEquals(__instance, GlobalShare.WorldSaveState)) return;
                if (__instance.GetValue(name) == variable) return;
                if (!ApGame.AboutTown(__instance, name)) Checks.FlagSet(name, variable);
            });
            return true;
        }

        static void WorldTick(World __instance) { Safe("tick", () => Session.Tick(__instance)); }
    }

    static class Session
    {
        static WorldSaveState save;
        static RoomInstance room;

        public static void Tick(World w)
        {
            if (GlobalShare.Game == null || GlobalShare.Game.State != ChasmGame.GameState.Playing || w.CurrentRoom == null) return;
            var s = GlobalShare.WorldSaveState;
            if (s == null) return;
            if (!ReferenceEquals(s, save))
            {
                save = s; room = null;
                Log.Write("--- " + s.Mode + " game, slot " + s.SaveSlot + ", seed " + s.Seed + ", " + s.Difficulty + ", " + Checks.Count(s) + " checks already done");
                if (s.Mode == GameMode.Normal) { Say("F7 = warp to town"); ApGame.SessionStarted(s); }
            }
            if (s.Mode != GameMode.Normal) return;
            if (!ReferenceEquals(room, w.CurrentRoom))
            {
                room = w.CurrentRoom;
                Log.Write("room " + room.Id + " " + (room.Template == null ? "" : room.Template.Name) + " (" + room.Area + ")");
            }
            ApGame.Tick(w);
            if (WarpPressed())
            {
                string why = WarpBlockedBy(w, true);
                if (why != null) { Log.Write("warp refused: " + why); if (why[0] != '-') Say(why); return; }
                Log.Write("warp to town from room " + room.Id);
                // Exactly what the game's own Warp Scroll does.
                w.AddWorldActionToQue(delegate { GlobalShare.LocalPlayer.ChangeState(MovementState.Warping); });
            }
        }

        static bool WarpPressed()
        {
            var i = GlobalShare.InputState;
            if (i == null) return false;
            if (i.IsNewKeyPress(Keys.F7)) return true;
            var now = i.CurrentGamePadState.Buttons; var last = i.LastGamePadState.Buttons;
            bool a = now.LeftStick == ButtonState.Pressed && now.RightStick == ButtonState.Pressed;
            bool b = last.LeftStick == ButtonState.Pressed && last.RightStick == ButtonState.Pressed;
            return a && !b;
        }

        // null = fine to warp. A leading '-' means refuse silently.
        public static string WarpBlockedBy(World w, bool warping)
        {
            var p = GlobalShare.LocalPlayer;
            if (p == null || !p.IsAlive) return "-player is dead";
            if (w.IsEnding) return "-ending";
            if (GlobalShare.Menus != null && (GlobalShare.Menus.IsDialogVisible || GlobalShare.Menus.PausingWorld)) return "-menu or dialogue open";
            if (GlobalShare.IgnoreInput) return "-cutscene or animation";
            if (w.CurrentTransition != TransitionAction.None) return "-changing rooms";
            if (p.Movement == MovementState.Warping || p.Movement == MovementState.CanaryTransport) return "-already travelling";
            if (!warping) return null;
            if (w.CurrentRoom.Id == Checks.TownRoom) return "Already in town";
            if (!GlobalShare.WorldSaveState.ScreensExplored.Any(c => c.Id == Checks.TownRoom)) return "Reach the town first";
            return null;
        }

        public static void Say(string text, bool repeat = true)
        {
            // The game's font only has the basic letters, and other players' names and items can hold anything.
            text = new string(text.Select(c => c >= ' ' && c <= '~' ? c : '?').ToArray());
            if (text.Length > 64) text = text.Substring(0, 61) + "...";
            var w = GlobalShare.World;
            if (w != null && w.MessageDisplay != null) w.MessageDisplay.AddStatusMessage(text, repeat, Microsoft.Xna.Framework.Color.White);
        }
    }

    static class Checks
    {
        public const int TownRoom = 24;
        public const string Mark = "ap:";
        static readonly HashSet<string> Seen = new HashSet<string>();

        static readonly Dictionary<string, string> Bosses = new Dictionary<string, string>
        {
            // the names the game itself shows
            {"mines_cavetroll","Cave Troll"},{"wendigo","Wendigo"},{"cata_bonedevil","Bone Devil"},{"Catakiller","Bone Worm"},
            {"gardens_direwasp","Dire Wasp"},{"QueenTrell","Titan"},{"keep_deathknight","Death Knight"},{"trell","King Trell"},
            {"temple_chimera","Chimera"},{"shaman","Shaman"},{"magma_dhole","Lavaworm"},{"ulak","X'uta Ulak"},
        };
        public static readonly Dictionary<string, string> Rescues = new Dictionary<string, string>
        {
            {"ash","Rescued Ash"},{"basden","Rescued Basden"},{"blacksmith","Rescued Dom"},{"crone","Rescued Narina"},{"dog","Rescued Princess"},
            {"duncan","Rescued Duncan"},{"hunter","Rescued Kade"},{"innkeeper","Rescued Ethel"},{"inventor","Rescued Grant"},{"jinx","Rescued Jinx"},
            {"rupert","Rescued Rupert"},{"wynn","Rescued Wynn"},
            {"felix","Found Felix"}, // his cage only holds remains and a watch
        };

        // Ids differ in every seed. The map template's own id for the prop does not.
        static int TemplateId(RoomInstance r, GenericProp p)
        {
            if (r.IdTranslations != null)
                foreach (var k in r.IdTranslations) if (k.Value == p.Id) return k.Key;
            return p.Id > 100000 && p.Id < 2000000000 ? p.Id : 0;
        }

        public static string ChestKey(TreasureChest c)
        {
            var r = GlobalShare.World.CurrentRoom;
            var arena = r.RoomBehavior as ArenaRoom;
            if (arena != null && ReferenceEquals(arena.Chest, c))
            {
                string id = c.ItemDrop == null ? "" : c.ItemDrop.ID;
                return "arena:" + (id == "head_gladiator" ? 1 : id == "armor_gladiator" ? 2 : id == "sword_gladius" ? 3 : 4);
            }
            if (r.Id > 0 && TemplateId(r, c) == 0) return "chest:" + r.Id + ":drop";
            return PropKey("chest", c);
        }

        public static string PropKey(string kind, GenericProp p)
        {
            var r = GlobalShare.World.CurrentRoom;
            if (r.Id > 0)
            {
                int t = TemplateId(r, p);
                return kind + ":" + r.Id + ":" + (t != 0 ? t.ToString() : (int)p.Position.X + "," + (int)p.Position.Y);
            }
            string n = r.Template.Name ?? "";
            bool special = n.Contains("platf") || n.Contains("lockhint") || n.Contains("story") || n.Contains("throw");
            return kind + ":s" + Stretch(r) + ":" + (special ? "special" : "main");
        }

        // Generated rooms move around inside a stretch, but the fixed rooms at its ends never change.
        public static int Stretch(RoomInstance start)
        {
            var rooms = GlobalShare.World.OverWorldManager.RoomInstances;
            var seen = new HashSet<int> { start.Id };
            var ends = new HashSet<int>();
            var todo = new Stack<RoomInstance>();
            todo.Push(start);
            while (todo.Count > 0)
            {
                var r = todo.Pop();
                foreach (var d in r.LeftDoors.Values.Concat(r.RightDoors.Values))
                {
                    int id = d.DestinationRoomId;
                    if (id > 0) ends.Add(id);
                    else if (id < -1 && seen.Add(id)) { RoomInstance n; if (rooms.TryGetValue(id, out n)) todo.Push(n); }
                }
            }
            foreach (var s in Tables.Stretches) if (ends.SetEquals(s.Value)) return s.Key;
            return 0;
        }

        public static void FlagSet(string name, int value)
        {
            if (name.StartsWith(Mark) || name.StartsWith("chest_") || name.StartsWith("desk_") || name.StartsWith("crate", StringComparison.OrdinalIgnoreCase)) return;
            string boss;
            if (value == 1 && Bosses.TryGetValue(name, out boss)) { Found("boss:" + name, null, "Defeated " + boss); return; }
            string who;
            if (value == 1 && name.StartsWith("rescued_") && Rescues.TryGetValue(name.Substring(8), out who)) { Found("rescue:" + name.Substring(8), null, who); return; }
            if (Seen.Add(name + "=" + value)) Log.Write("  flag " + name + " = " + value);
        }

        public static int Count(WorldSaveState s) { return s.Variables.Keys.Count(k => k.StartsWith(Mark)); }

        public static void Found(string key, string extra, string label = null)
        {
            var s = GlobalShare.WorldSaveState;
            if (s == null || s.Mode != GameMode.Normal) return;
            if (s.Variables.ContainsKey(Mark + key)) { Log.Write("again " + key); return; }
            string type = key.Substring(0, key.IndexOf(':'));
            bool known = Tables.Known.ContainsKey(key) || type == "boss" || type == "rescue" || type == "upgrade" || type == "arena" || type == "gift" || type == "floor" || type == "quest" || type == "bestiary";
            if (label == null && !Tables.Known.TryGetValue(key, out label))
            {
                if (type == "floor") label = "Bird Hat"; else if (type == "upgrade") { var it = Database.GetItem(key.Substring(8)); label = it == null ? key.Substring(8) : it.Name; }
                else label = key;
            }
            if (type == "item") { Log.Write("  floor item " + key); return; }
            s.Variables[Mark + key] = 1;
            Log.Write((known ? "CHECK " : "UNKNOWN CHECK ") + key + " = " + label + (extra == null ? "" : ", " + extra) + " (" + Count(s) + " done)");
            if (ApGame.IsApSave(s)) ApGame.Checked(key, label);
            else Session.Say((known ? "Check: " : "Unknown check: ") + label);
        }
    }
}
