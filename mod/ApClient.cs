using System;
using System.Collections;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

namespace ChasmAP
{
    class ApItem { public int Id; public int Player; public int Location; }
    class ApScout { public int ItemId; public string Item; public string Player; public bool Mine; }

    // Talks to the Archipelago server on its own threads. The game only touches it through the members below.
    class ApClient
    {
        public const string Game = "Chasm";
        public const int Protocol = 8; // still plays seeds made with 1 to 7

        readonly string host, slotName, password;
        readonly object gate = new object();
        readonly List<ApItem> items = new List<ApItem>();
        readonly HashSet<int> serverChecked = new HashSet<int>();
        readonly Dictionary<int, ApScout> scouts = new Dictionary<int, ApScout>();
        readonly Dictionary<int, string> players = new Dictionary<int, string>();
        readonly Dictionary<int, string> playerGames = new Dictionary<int, string>();
        readonly Dictionary<string, Dictionary<long, string>> itemNames = new Dictionary<string, Dictionary<long, string>>();
        List<Dictionary<string, object>> rawScouts = new List<Dictionary<string, object>>();
        BlockingCollection<string> outbox;
        volatile bool stop, connected;
        int slot;

        public readonly ConcurrentQueue<string> Notices = new ConcurrentQueue<string>();
        public readonly ConcurrentQueue<string> Deaths = new ConcurrentQueue<string>();
        public readonly ManualResetEvent FirstResult = new ManualResetEvent(false);
        public volatile string Error;          // why the first connection failed, null when it worked
        public volatile int Generation;        // goes up with every successful (re)connection
        public bool Connected { get { return connected; } }
        public string SlotName { get { return slotName; } }
        public int MapSeed { get; private set; }
        public bool DeathLink { get; private set; }
        public bool Villagers { get; private set; }  // villagers are items
        public int XpPercent { get; private set; }
        public int BlessingSeconds { get; private set; }
        public int DropPercent { get; private set; }
        public int GoldPercent { get; private set; }
        public int PotionPercent { get; private set; }
        public bool BestiarySpecial { get; private set; }
        public bool TownRespawn { get; private set; }
        public int SpeedPercent { get; private set; }
        public bool HealthBars { get; private set; }
        public int GearQuality { get; private set; }
        public bool SkipIntro { get; private set; }
        public bool RevealMap { get; private set; }
        public bool InstantText { get; private set; }
        public bool NoHardLanding { get; private set; }
        public int MpRegen { get; private set; }     // per minute
        public bool FloorItems { get; private set; }
        public bool BossChests { get; private set; }
        public bool Quests { get; private set; }
        public int ArenaChecks { get; private set; } // the first so many wins, 0 to 4
        public int BestiaryKills { get; private set; } // 0 = entries are not checks
        public Dictionary<string, object[]> Drops { get; private set; } // null = vanilla
        public int GameHash { get; private set; } // identifies multiworld + slot inside a save

        public ApClient(string server, string slotName, string password)
        {
            host = CleanAddress(server);
            this.slotName = slotName.Trim();
            this.password = password ?? "";
        }

        public static string CleanAddress(string s)
        {
            s = (s ?? "").Trim();
            if (s.StartsWith("/connect ", StringComparison.OrdinalIgnoreCase)) s = s.Substring(9).Trim();
            if (s.StartsWith("archipelago://", StringComparison.OrdinalIgnoreCase)) s = s.Substring(14);
            s = s.TrimEnd('/');
            int at = s.LastIndexOf('@');
            if (at >= 0) s = s.Substring(at + 1);
            string scheme = "";
            int i = s.IndexOf("://");
            if (i >= 0) { scheme = s.Substring(0, i + 3); s = s.Substring(i + 3); }
            if (s.Length > 0 && s.IndexOf(':') < 0) s += ":38281";
            return scheme + s;
        }

        public void Start()
        {
            // The game targets an old .NET version, whose default does not include TLS 1.2.
            try { ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; } catch { }
            new Thread(Run) { IsBackground = true, Name = "Archipelago" }.Start();
        }

        public void Stop() { stop = true; var o = outbox; if (o != null) try { o.CompleteAdding(); } catch { } }

        public int ItemCount { get { lock (gate) return items.Count; } }
        public ApItem ItemAt(int i) { lock (gate) return i < items.Count ? items[i] : null; }
        public bool ServerHas(int location) { lock (gate) return serverChecked.Contains(location); }
        public ApScout Scout(int location) { ApScout s; lock (gate) return scouts.TryGetValue(location, out s) ? s : null; }
        public string PlayerName(int p) { string n; lock (gate) return players.TryGetValue(p, out n) ? n : p == 0 ? "the server" : "player " + p; }
        public bool IsMe(int p) { return p == slot; }

        public void SendChecks(IEnumerable<int> ids)
        {
            var l = ids.ToList();
            if (l.Count > 0) Send(new Dictionary<string, object> { { "cmd", "LocationChecks" }, { "locations", l } });
        }
        public void SendGoal() { Send(new Dictionary<string, object> { { "cmd", "StatusUpdate" }, { "status", 30 } }); }
        public void SendDeath(string cause)
        {
            Send(new Dictionary<string, object> { { "cmd", "Bounce" }, { "tags", new[] { "DeathLink" } },
                { "data", new Dictionary<string, object> { { "time", (DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds }, { "cause", cause }, { "source", slotName } } } });
        }

        static JavaScriptSerializer Json() { return new JavaScriptSerializer { MaxJsonLength = int.MaxValue, RecursionLimit = 200 }; }

        void Send(params object[] packets)
        {
            var o = outbox;
            if (o == null) return;
            try { o.Add(Json().Serialize(packets)); } catch (InvalidOperationException) { }
        }

        void Run()
        {
            bool first = true;
            while (!stop)
            {
                string error = null;
                try { Session(); }
                catch (Exception e)
                {
                    var b = e is AggregateException ? ((AggregateException)e).Flatten().InnerExceptions[0] : e;
                    error = b.GetBaseException().Message;
                    Log.Write("AP connection ended: " + b.GetType().Name + " " + error);
                }
                bool was = connected;
                connected = false;
                if (first && !was)
                {
                    Error = Error ?? "Could not reach " + host + ".\n" + (error ?? "The server closed the connection.");
                    FirstResult.Set();
                    return; // the dialog asks again
                }
                first = false;
                if (was) Notices.Enqueue("Lost connection to Archipelago, retrying");
                for (int i = 0; i < 50 && !stop; i++) Thread.Sleep(100);
            }
        }

        void Session()
        {
            string[] tries = host.Contains("://") ? new[] { host }
                : IsLocal(host) ? new[] { "ws://" + host, "wss://" + host } : new[] { "wss://" + host, "ws://" + host };
            ClientWebSocket ws = null;
            Exception last = null;
            foreach (var url in tries)
            {
                ws = new ClientWebSocket();
                try
                {
                    var cts = new CancellationTokenSource(10000);
                    if (!ws.ConnectAsync(new Uri(url), cts.Token).Wait(11000)) throw new TimeoutException("Timed out.");
                    Log.Write("AP socket open: " + url);
                    last = null;
                    break;
                }
                catch (Exception e) { last = e; ws.Dispose(); ws = null; }
            }
            if (ws == null) throw last;

            var box = new BlockingCollection<string>();
            outbox = box;
            var sender = new Thread(() =>
            {
                try
                {
                    foreach (var msg in box.GetConsumingEnumerable())
                        ws.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(msg)), WebSocketMessageType.Text, true, CancellationToken.None).Wait();
                }
                catch (Exception e) { Log.Write("AP send failed: " + e.GetBaseException().Message); try { ws.Abort(); } catch { } }
            }) { IsBackground = true, Name = "Archipelago send" };
            sender.Start();
            try
            {
                var buffer = new byte[65536];
                while (!stop && ws.State == WebSocketState.Open)
                {
                    var ms = new MemoryStream();
                    WebSocketReceiveResult r;
                    do
                    {
                        r = ws.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None).Result;
                        if (r.MessageType == WebSocketMessageType.Close) return;
                        ms.Write(buffer, 0, r.Count);
                    } while (!r.EndOfMessage);
                    var packets = Json().DeserializeObject(Encoding.UTF8.GetString(ms.GetBuffer(), 0, (int)ms.Length)) as object[];
                    if (packets == null) continue;
                    foreach (var p in packets)
                        if (!Handle((Dictionary<string, object>)p)) return;
                }
            }
            finally
            {
                box.CompleteAdding();
                outbox = null;
                try { ws.Abort(); ws.Dispose(); } catch { }
            }
        }

        static bool IsLocal(string h)
        {
            string n = h.Split(':')[0];
            return n == "localhost" || n.StartsWith("127.") || n.StartsWith("192.168.") || n.StartsWith("10.");
        }

        static int Int(object o) { return Convert.ToInt32(o); }
        static object Get(Dictionary<string, object> d, string k) { object v; return d.TryGetValue(k, out v) ? v : null; }
        static IEnumerable<object> List(object o) { return o is object[] ? (object[])o : o is ArrayList ? ((ArrayList)o).Cast<object>() : new object[0]; }

        string seedName = "";

        // false = give up on this connection
        bool Handle(Dictionary<string, object> p)
        {
            switch ((string)p["cmd"])
            {
                case "RoomInfo":
                    seedName = Convert.ToString(Get(p, "seed_name"));
                    Send(new Dictionary<string, object> {
                        { "cmd", "Connect" }, { "password", password }, { "game", Game }, { "name", slotName }, { "uuid", "chasm-ap" },
                        { "version", new Dictionary<string, object> { { "major", 0 }, { "minor", 6 }, { "build", 4 }, { "class", "Version" } } },
                        { "items_handling", 7 }, { "tags", new string[0] }, { "slot_data", true } });
                    break;
                case "ConnectionRefused":
                    Error = Explain(List(Get(p, "errors")).Select(Convert.ToString).ToList());
                    Log.Write("AP refused: " + Error);
                    if (Generation > 0) { Notices.Enqueue("Archipelago refused the connection"); stop = true; }
                    return false;
                case "Connected":
                    return OnConnected(p);
                case "DataPackage":
                    var games = (Dictionary<string, object>)((Dictionary<string, object>)p["data"])["games"];
                    lock (gate)
                    {
                        foreach (var g in games)
                        {
                            var names = new Dictionary<long, string>();
                            foreach (var kv in (Dictionary<string, object>)((Dictionary<string, object>)g.Value)["item_name_to_id"]) names[Convert.ToInt64(kv.Value)] = kv.Key;
                            itemNames[g.Key] = names;
                        }
                        NameScouts();
                    }
                    break;
                case "LocationInfo":
                    lock (gate) { rawScouts = List(p["locations"]).Cast<Dictionary<string, object>>().ToList(); NameScouts(); }
                    break;
                case "ReceivedItems":
                    lock (gate)
                    {
                        int index = Int(p["index"]);
                        if (index == 0) items.Clear();
                        if (index != items.Count) { Send(new Dictionary<string, object> { { "cmd", "Sync" } }); break; }
                        foreach (Dictionary<string, object> i in List(p["items"]))
                            items.Add(new ApItem { Id = SmallId(i["item"]), Player = Int(i["player"]), Location = SmallId(i["location"]) });
                    }
                    break;
                case "RoomUpdate":
                    lock (gate) foreach (var l in List(Get(p, "checked_locations"))) serverChecked.Add(SmallId(l));
                    break;
                case "Bounced":
                    if (DeathLink && List(Get(p, "tags")).Any(t => Convert.ToString(t) == "DeathLink"))
                    {
                        var d = Get(p, "data") as Dictionary<string, object>;
                        string src = d == null ? "" : Convert.ToString(Get(d, "source"));
                        if (src == slotName) break;
                        string cause = d == null ? "" : Convert.ToString(Get(d, "cause"));
                        Deaths.Enqueue(string.IsNullOrEmpty(cause) ? src + " died" : cause);
                    }
                    break;
            }
            return true;
        }

        // Ids from other games can be larger than an int. Ours never are.
        static int SmallId(object o) { long l = Convert.ToInt64(o); return l > int.MaxValue || l < int.MinValue ? 0 : (int)l; }

        bool OnConnected(Dictionary<string, object> p)
        {
            var data = Get(p, "slot_data") as Dictionary<string, object> ?? new Dictionary<string, object>();
            object proto = Get(data, "protocol");
            if (proto == null || Int(proto) < 1 || Int(proto) > Protocol)
            {
                Error = "This multiworld was made with a different version of the Chasm world. Use the mod version that matches it.";
                stop = true;
                return false;
            }
            var wanted = new List<string>();
            lock (gate)
            {
                slot = Int(p["slot"]);
                MapSeed = Int(data["map_seed"]);
                DeathLink = Convert.ToBoolean(Get(data, "death_link") ?? false);
                Villagers = Convert.ToBoolean(Get(data, "villagers") ?? false);
                XpPercent = Int(Get(data, "xp_percent") ?? 100);
                DropPercent = Int(Get(data, "drop_percent") ?? 100);
                GoldPercent = Int(Get(data, "gold_percent") ?? 100);
                PotionPercent = Int(Get(data, "potion_percent") ?? 100);
                BestiarySpecial = Convert.ToBoolean(Get(data, "bestiary_special") ?? false);
                TownRespawn = Convert.ToBoolean(Get(data, "respawn_in_town") ?? false);
                SpeedPercent = Int(Get(data, "speed_percent") ?? 100);
                HealthBars = Convert.ToBoolean(Get(data, "enemy_health_bars") ?? false);
                GearQuality = Int(Get(data, "gear_quality") ?? -1); // -1: a seed from before this option
                SkipIntro = Convert.ToBoolean(Get(data, "skip_intro") ?? false);
                RevealMap = Convert.ToBoolean(Get(data, "reveal_map") ?? false);
                InstantText = Convert.ToBoolean(Get(data, "instant_text") ?? false);
                NoHardLanding = Convert.ToBoolean(Get(data, "no_hard_landing") ?? false);
                MpRegen = Int(Get(data, "mp_regen") ?? 0);
                BlessingSeconds = Int(Get(data, "blessing_seconds") ?? 120);
                ArenaChecks = Math.Max(0, Math.Min(4, Int(Get(data, "arena_checks") ?? 4)));
                Quests = Convert.ToBoolean(Get(data, "quest_checks") ?? false);
                FloorItems = Int(proto) >= 8;
                BossChests = Convert.ToBoolean(Get(data, "boss_chests") ?? false);
                BestiaryKills = Int(Get(data, "bestiary_kills") ?? 0);
                var dr = Get(data, "drops") as Dictionary<string, object>;
                Drops = dr == null || dr.Count == 0 ? null : dr.ToDictionary(k => k.Key, k => List(k.Value).ToArray());
                GameHash = Hash(seedName + "\n" + Int(p["team"]) + "\n" + slot);
                foreach (Dictionary<string, object> pl in List(p["players"])) if (Int(pl["team"]) == Int(p["team"])) players[Int(pl["slot"])] = Convert.ToString(pl["alias"]);
                foreach (var kv in (Dictionary<string, object>)p["slot_info"]) playerGames[int.Parse(kv.Key)] = Convert.ToString(((Dictionary<string, object>)kv.Value)["game"]);
                serverChecked.Clear();
                foreach (var l in List(p["checked_locations"])) serverChecked.Add(SmallId(l));
                items.Clear();
                wanted.AddRange(playerGames.Values.Distinct().Where(g => !itemNames.ContainsKey(g)));
            }
            if (DeathLink) Send(new Dictionary<string, object> { { "cmd", "ConnectUpdate" }, { "tags", new[] { "DeathLink" } } });
            foreach (var g in wanted) Send(new Dictionary<string, object> { { "cmd", "GetDataPackage" }, { "games", new[] { g } } });
            var all = List(p["checked_locations"]).Concat(List(p["missing_locations"])).ToArray();
            Send(new Dictionary<string, object> { { "cmd", "LocationScouts" }, { "locations", all }, { "create_as_hint", 0 } });
            // Ask for the full item list again, because the first one may have arrived in the same breath.
            Send(new Dictionary<string, object> { { "cmd", "Sync" } });
            connected = true;
            Log.Write("AP connected as " + slotName + ", map seed " + MapSeed + ", death link " + DeathLink);
            if (Generation > 0) Notices.Enqueue("Reconnected to Archipelago");
            Generation++;
            Error = null;
            FirstResult.Set();
            return true;
        }

        void NameScouts()
        {
            foreach (var s in rawScouts)
            {
                int pl = Int(s["player"]);
                string g, n = null;
                Dictionary<long, string> names;
                if (playerGames.TryGetValue(pl, out g) && itemNames.TryGetValue(g, out names)) names.TryGetValue(Convert.ToInt64(s["item"]), out n);
                string who;
                players.TryGetValue(pl, out who);
                scouts[SmallId(s["location"])] = new ApScout { ItemId = SmallId(s["item"]), Item = n ?? "an item", Player = who ?? "player " + pl, Mine = pl == slot };
            }
        }

        static int Hash(string s)
        {
            uint h = 2166136261;
            foreach (byte b in Encoding.UTF8.GetBytes(s)) h = (h ^ b) * 16777619;
            return (int)(h & 0x7fffffff) | 1;
        }

        string Explain(List<string> errors)
        {
            if (errors.Contains("InvalidSlot")) return "There is no slot called \"" + slotName + "\" on this server. Check the spelling and capital letters.";
            if (errors.Contains("InvalidGame")) return "The slot \"" + slotName + "\" is playing a different game, not Chasm.";
            if (errors.Contains("InvalidPassword")) return "The password is wrong.";
            if (errors.Contains("IncompatibleVersion")) return "This server needs a newer version of the mod.";
            return "The server refused the connection: " + string.Join(", ", errors);
        }
    }
}
