using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Shops;
using GrossetoMod.Game;
using Il2CppScheduleOne.Core.Items.Framework;
using Il2CppScheduleOne.Dialogue;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>
/// The three shops of the town. The screens and the payments are the game's, on every PC; the host moves the clerks and
/// decides what the black market has and when a patrol shuts it.
/// </summary>
internal sealed class ShopsModule : IGameModule
{
    private const float TickSeconds = 1f, AskEvery = 5f, FoundWithin = 7f, UseWithin = 3.5f;
    private const int ForcedMinutes = 6 * 60;

    /// <summary>The Gas-Marts sell one more for each rank and no more: here there are always some, but never many.</summary>
    private const int CansPerDay = 2;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly ModConfig _config;
    private readonly Session _session;
    private readonly ClientsModule _clients;
    private readonly Func<ModuleId> _running;
    private readonly Dictionary<string, Counter> _counters = new();
    private readonly HashSet<string> _notDressable = new();
    private MarketDesk? _desk;
    /// <summary>What the host said last. The host has the save's.</summary>
    private MarketState? _told;
    private float _nextTick, _nextAsk, _nextDressing;
    private bool _started;
    private string _shown = "";

    private sealed class Counter
    {
        public TownShop? Shop;
        public DialogueController.DialogueChoice? Choice;
        /// <summary>The black market only.</summary>
        public Recruiter? Recruiter;
        public UsePrompt? Closed;
        public GameObject? Holder;
        public IntPtr Clerk;
    }

    /// <param name="running">The modules at work: what they sell is no use without them.</param>
    public ShopsModule(MelonLogger.Instance log, Localizer texts, ModConfig config, Session session, ClientsModule clients, Func<ModuleId> running)
    {
        _log = log;
        _texts = texts;
        _config = config;
        _session = session;
        _clients = clients;
        _running = running;
        session.Received += Receive;
    }

    public ModuleId Id => ModuleId.Shops;

    public bool Open => _started;

    private static bool Guest => GameApi.Role == SessionRole.Client;

    private static int Now => GameClock.Absolute(S1API.GameTime.TimeManager.ElapsedDays, S1API.GameTime.TimeManager.CurrentTime);

    private MarketState? Market => Guest ? _told : _desk?.State;

    public void OnStart()
    {
        var on = _running();
        bool Sellable(string id) => TownShop.Item(id) != null && id switch
        {
            StationItems.AutoPressId or StationItems.PressId or StationItems.SieveId or WeedScraps.Id => on.HasFlag(ModuleId.Hash),
            LaptopItem.Id => on.HasFlag(ModuleId.VideoPoker),
            PetItems.FoodId or PetItems.BowlId => on.HasFlag(ModuleId.Pets),
            _ => true,
        };
        foreach (var shop in TownShops.All) _counters[shop] = new Counter();
        // Same goods and same prices as in Hyland Point: the lists are read from its shops.
        var food = TownShop.SoldBy("gas_mart_west", i => i.Category == EItemCategory.Ingredient).Concat(TownShop.SoldBy("gas_mart_central", i => i.Category == EItemCategory.Ingredient))
            .Concat(new[] { PetItems.FoodId, PetItems.BowlId }).Distinct().Where(Sellable);
        var furniture = TownShop.SoldBy("handy_hanks", i => i.Category is EItemCategory.Furniture or EItemCategory.Storage or EItemCategory.Decoration or EItemCategory.Lighting)
            .Where(id => !id.StartsWith("grossetomod:"))
            .Concat(new[] { LaptopItem.Id, StationItems.SieveId, StationItems.PressId }).Distinct().Where(Sellable);
        OpenShop(TownShops.Grocery, "gas_mart_west", false, food.Select(id => new ShopOffer(id)));
        OpenShop(TownShops.Furniture, "handy_hanks", false, furniture.Select(id => new ShopOffer(id)).Concat(new[] { new ShopOffer(GraffitiModule.CanId, null, CansPerDay, Daily: true), new ShopOffer(GraffitiModule.CleanerId) }.Where(o => (_config.EnabledModules & ModuleId.Graffiti) != 0)));
        if (!Guest) _desk = new MarketDesk(MarketSave.State, _config.Market, new System.Random(), Sellable);
        _told = null;
        _shown = "";
        _nextTick = _nextAsk = 0f;
        _started = true;
        _log.Msg($"Module Shops: started, {string.Join(", ", _counters.Where(c => c.Value.Shop != null).Select(c => $"{c.Key} {c.Value.Shop!.Count} goods"))}");
    }

    public void OnUpdate()
    {
        if (Guest && _told == null && Time.unscaledTime >= _nextAsk)
        {
            _nextAsk = Time.unscaledTime + AskEvery;
            _session.Send(_session.HostId, MessageType.MarketAsk, new MarketAsk().Encode());
        }
        if (Time.unscaledTime < _nextTick) return;
        _nextTick = Time.unscaledTime + TickSeconds;
        var now = Now;
        if (_desk != null) RunMarket(now);
        LayTable();
        foreach (var (shop, counter) in _counters) Attend(shop, counter, now);
        LookAround();
    }

    public void OnStop()
    {
        _started = false;
        foreach (var counter in _counters.Values)
        {
            counter.Shop?.Discard();
            if (counter.Choice != null) counter.Choice.Enabled = false;
            counter.Recruiter?.Update(false);
            if (counter.Holder != null) UnityEngine.Object.Destroy(counter.Holder);
        }
        _counters.Clear();
        _desk = null;
        _told = null;
        _log.Msg("Module Shops: stopped");
    }

    /// <summary>Clothes are not sent over the network, see <see cref="ClientLook.Dress"/>. Also with the module off.</summary>
    public void Dress()
    {
        if (Time.unscaledTime < _nextDressing) return;
        _nextDressing = Time.unscaledTime + 1f;
        foreach (var shop in TownShops.All)
        {
            if (_notDressable.Contains(shop)) continue;
            try
            {
                if (ClerkNpc.Find(shop) is not { IsReady: true } clerk) continue;
                clerk.EnsureDressed();
                // S1API creates the clerks in any case: without the shops they stay inside.
                if (!_started && !Guest) clerk.Send(false);
            }
            catch (Exception e)
            {
                _notDressable.Add(shop);
                _log.Error($"The clerk of '{shop}' has a problem: {e}");
            }
        }
    }

    private void OpenShop(string shop, string like, bool cash, IEnumerable<ShopOffer> offers) =>
        _counters[shop].Shop = TownShop.Open(shop, _texts.Get($"shop.{shop}.name"), like, cash, offers);

    private void RunMarket(int now)
    {
        var state = _desk!.State;
        // What has been sold since the last look, by whoever: the game keeps the count of all the players.
        if (_counters[TownShops.Market].Shop is { } table && _shown == Goods(state))
            foreach (var (id, stock) in table.Stock())
                if (state.Goods.Find(g => g.Id == id) is { } good) good.Stock = Math.Max(0, stock);
        var place = TownWorld.ToWorld(ClerkNpc.FrontOf(TownShops.Market).Customer);
        var news = _desk.Update(now, GameApi.Rank, Patrols.Near(place, _config.MarketPatrolMeters));
        if (news == MarketNewsKind.Shut) _log.Msg($"Black market: a patrol is near, shut until {GameClock.Format(state.ShutUntil)}");
        if (news == MarketNewsKind.Restocked) _log.Msg($"Black market: new goods for rank {GameApi.Rank}: {string.Join(", ", state.Goods.Select(g => g.Id))}");
        if (news != null) Announce();
        if (!state.Known && _clients.TellWhenFree("blackmouth", _config.MarketTipRelation, "market"))
        {
            state.Known = true;
            Announce();
        }
    }

    private static string Goods(MarketState state) => state.Since + ":" + string.Join(",", state.Goods.Select(g => g.Id));

    /// <summary>A new screen when the goods change: the game builds the list only once.</summary>
    private void LayTable()
    {
        if (Market is not { Goods.Count: > 0 } state || Goods(state) == _shown) return;
        var counter = _counters[TownShops.Market];
        counter.Shop?.Discard();
        counter.Shop = null;
        _shown = Goods(state);
        // First what comes and goes, then all that the black market of Hyland Point has: Oscar's things and Stan's weapons.
        var today = state.Goods.Select(g => new ShopOffer(g.Id, _config.Market.Price(NormalPrice(g.Id)), g.Stock)).ToList();
        var usual = new[] { "oscars_store", "arms_dealer" }.SelectMany(code => TownShop.CopyOf(code, _config.Market.Price)).Where(o => today.All(t => t.ItemId != o.ItemId));
        OpenShop(TownShops.Market, "oscars_store", true, today.Concat(usual));
    }

    /// <summary>Scraps cost next to nothing in the game's own list, because no shop sells them.</summary>
    private float NormalPrice(string id) => id == WeedScraps.Id ? _config.MarketScrapPrice : TownShop.Item(id)?.BasePurchasePrice ?? 1f;

    private bool IsOpen(string shop, int now) => shop == TownShops.Market ? Market is { } state && MarketDesk.IsOpen(state, now) : TownShops.HoursOf(shop).IsOpen(now);

    private void Attend(string shop, Counter counter, int now)
    {
        var open = IsOpen(shop, now);
        var clerk = ClerkNpc.Find(shop);
        if (clerk is { IsReady: true })
        {
            if (counter.Clerk != clerk.gameObject.Pointer)
            {
                counter.Clerk = clerk.gameObject.Pointer;
                counter.Choice = clerk.AddChoice(_texts.Get("shop.buy"), _texts.Get($"shop.{shop}.hello"), () => _counters.GetValueOrDefault(shop)?.Shop?.Show());
                if (shop == TownShops.Market) counter.Recruiter = Recruiter.Hire(clerk, _texts.Get("shop.market.hire"));
                _log.Msg($"Shop {shop}: {clerk.Look.Name} is there, {(counter.Choice == null ? "but cannot talk" : "ready")}");
            }
            if (!Guest) clerk.Send(open);
        }
        if (counter.Choice != null) counter.Choice.Enabled = open;
        counter.Recruiter?.Update(open);
        if (!open) counter.Shop?.Hide();
        // At the counter of a closed shop: when it opens.
        var front = ClerkNpc.FrontOf(shop);
        var at = TownWorld.ToWorld(front.Counter);
        var near = Vector3.Distance(GameApi.PlayerPosition, at) < 12f;
        if (!near)
        {
            if (counter.Holder != null) UnityEngine.Object.Destroy(counter.Holder);
            counter.Holder = null;
            counter.Closed = null;
            return;
        }
        if (counter.Holder == null)
        {
            counter.Holder = new GameObject("GrossetoMod_Closed_" + shop);
            counter.Holder.SetActive(false);
            counter.Holder.transform.SetPositionAndRotation(at, Quaternion.Euler(0f, front.Degrees, 0f));
            var box = counter.Holder.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(2.4f, 1.6f, 0.3f);
            counter.Closed = new UsePrompt(counter.Holder, "", UseWithin, null, () => GameApi.Notify(Hours(shop)));
        }
        counter.Closed!.SetText(Hours(shop));
        if (counter.Holder.activeSelf == open) counter.Holder.SetActive(!open);
    }

    private string Hours(string shop)
    {
        var hours = TownShops.HoursOf(shop);
        return _texts.Get(shop == TownShops.Market ? "shop.market.closed" : "shop.closed", GameClock.Format(hours.Open), GameClock.Format(hours.Close));
    }

    /// <summary>Whoever stands in front of the open table has found it.</summary>
    private void LookAround()
    {
        if (Market is not { Known: false } state || ClerkNpc.Find(TownShops.Market) is not { AtWork: true }) return;
        if (Vector3.Distance(GameApi.PlayerPosition, TownWorld.ToWorld(ClerkNpc.FrontOf(TownShops.Market).Customer)) > FoundWithin) return;
        state.Known = true;
        GameApi.Notify(_texts.Get("shop.market.found"));
        if (Guest) _session.Send(_session.HostId, MessageType.MarketAsk, new MarketAsk { Found = true }.Encode());
        else Announce();
    }

    private void Announce()
    {
        if (_session.HasReadyPeers) _session.SendToAll(MessageType.Market, new MarketNews { State = _desk!.State }.Encode());
    }

    private void Receive(ulong sender, MessageType type, byte[] payload)
    {
        if (!_started) return;
        if (type == MessageType.MarketAsk && _desk != null && MarketAsk.TryDecode(payload, out var ask))
        {
            if (ask.Found) _desk.State.Known = true;
            _session.Send(sender, MessageType.Market, new MarketNews { State = _desk.State }.Encode());
        }
        else if (type == MessageType.Market && Guest && sender == _session.HostId && MarketNews.TryDecode(payload, out var news))
        {
            _told = news.State;
            LayTable();
            foreach (var good in news.State.Goods) _counters[TownShops.Market].Shop?.SetStock(good.Id, good.Stock);
        }
    }

    /// <summary>The black market opens at once, for some hours, and you are there.</summary>
    public void DebugMarket()
    {
        if (!_started || _desk == null)
        {
            _log.Msg("Debug market: only the host, with the shops on");
            return;
        }
        _desk.Force(Now, ForcedMinutes);
        Announce();
        _log.Msg("Debug market: open");
    }
}
