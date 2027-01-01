using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Shops;
using GrossetoMod.Game;
using Il2CppScheduleOne.Core.Items.Framework;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>
/// The shops of the town that sell goods. The screens and the payments are the game's, on every PC; the host moves the clerks and
/// decides what the black market has and when a patrol shuts it.
/// </summary>
internal sealed class ShopsModule : IGameModule
{
    private const float TickSeconds = 1f, AskEvery = 5f, FoundWithin = 7f;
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
    private readonly ClerkWardrobe _wardrobe;
    private MarketDesk? _desk;
    /// <summary>What the host said last. The host has the save's.</summary>
    private MarketState? _told;
    private float _nextTick, _nextAsk;
    private bool _started;
    private string _shown = "";

    private sealed class Counter
    {
        public ShopCounter Desk = null!;
        public TownShop? Shop;
        /// <summary>The black market only.</summary>
        public Recruiter? Recruiter;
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
        _wardrobe = new ClerkWardrobe(log, TownShops.Goods);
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
            StationItems.PillPressId => on.HasFlag(ModuleId.Pills),
            _ when Core.Pills.BaseGrade.Of(DrugBase.Pills, id) != null => on.HasFlag(ModuleId.Pills),
            Core.Phone.Powerbank.Id => on.HasFlag(ModuleId.Battery),
            Core.Gear.Suction.Id => on.HasFlag(ModuleId.Vacuum),
            LaptopItem.Id => on.HasFlag(ModuleId.VideoPoker),
            PetItems.FoodId or PetItems.BowlId => on.HasFlag(ModuleId.Pets),
            _ => true,
        };
        foreach (var shop in TownShops.Goods) _counters[shop] = NewCounter(shop);
        // Same goods and same prices as in Hyland Point: the lists are read from its shops.
        var food = TownShop.SoldBy("gas_mart_west", i => i.Category == EItemCategory.Ingredient).Concat(TownShop.SoldBy("gas_mart_central", i => i.Category == EItemCategory.Ingredient))
            .Concat(new[] { PetItems.FoodId, PetItems.BowlId, Core.Phone.Powerbank.Id }).Distinct().Where(Sellable);
        var furniture = TownShop.SoldBy("handy_hanks", i => i.Category is EItemCategory.Furniture or EItemCategory.Storage or EItemCategory.Decoration or EItemCategory.Lighting)
            .Where(id => !id.StartsWith("grossetomod:"))
            .Concat(new[] { LaptopItem.Id, Core.Gear.Suction.Id, StationItems.SieveId, StationItems.PressId, StationItems.PillPressId }).Distinct().Where(Sellable);
        // All that the two hardware shops of Hyland Point have and the junk dealer has not, with Oscar's pots and lamps.
        bool Grows(Il2CppScheduleOne.ItemFramework.StorableItemDefinition i) => i.Category is EItemCategory.Agriculture or EItemCategory.Packaging || i.ID.EndsWith("growlight") || i.ID is "suspensionrack" or "dryingrack";
        var garden = new[] { "handy_hanks", "dans_hardware" }.SelectMany(code => TownShop.CopyOf(code, p => p).Where(o => TownShop.Item(o.ItemId)!.Category is EItemCategory.Agriculture or EItemCategory.Packaging or EItemCategory.Tools or EItemCategory.Equipment))
            .Concat(TownShop.CopyOf("oscars_store", p => p).Where(o => Grows(TownShop.Item(o.ItemId)!))).DistinctBy(o => o.ItemId).Select(o => o with { Price = null }).OrderBy(o => TownShop.Item(o.ItemId)!.Name, StringComparer.Ordinal);
        OpenShop(TownShops.Grocery, "gas_mart_west", false, food.Select(id => new ShopOffer(id)));
        OpenShop(TownShops.Furniture, "handy_hanks", false, furniture.Select(id => new ShopOffer(id)).Concat(new[] { new ShopOffer(GraffitiModule.CanId, null, CansPerDay, Daily: true), new ShopOffer(GraffitiModule.CleanerId) }.Where(o => (_config.EnabledModules & ModuleId.Graffiti) != 0)));
        OpenShop(TownShops.Garden, "handy_hanks", false, garden);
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
            counter.Desk.Leave();
            counter.Recruiter?.Update(false);
        }
        _counters.Clear();
        _desk = null;
        _told = null;
        _log.Msg("Module Shops: stopped");
    }

    public void Dress() => _wardrobe.Dress(_started);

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
        var usual = new[] { "oscars_store", "arms_dealer" }.SelectMany(code => TownShop.CopyOf(code, _config.Market.Price)).Concat(Ours()).Where(o => today.All(t => t.ItemId != o.ItemId));
        OpenShop(TownShops.Market, "oscars_store", true, today.Concat(usual));
    }

    /// <summary>Among Stan's weapons: always in sight, and locked until the right rank, as his are.</summary>
    private IEnumerable<ShopOffer> Ours() => new[] { Core.Gear.BurstGun.Id, Core.Gear.BurstGun.MagazineId }
        .Where(id => _running().HasFlag(ModuleId.Smg) && TownShop.Item(id) != null).Select(id => new ShopOffer(id, _config.Market.Price(NormalPrice(id))));

    /// <summary>Scraps cost next to nothing in the game's own list, because no shop sells them.</summary>
    private float NormalPrice(string id) => id == WeedScraps.Id ? _config.MarketScrapPrice : TownShop.Item(id)?.BasePurchasePrice ?? 1f;

    private bool IsOpen(string shop, int now) => shop == TownShops.Market ? Market is { } state && MarketDesk.IsOpen(state, now) : TownShops.HoursOf(shop).IsOpen(now);

    private void Attend(string shop, Counter counter, int now)
    {
        var open = IsOpen(shop, now);
        counter.Desk.Attend(open);
        counter.Recruiter?.Update(open);
        if (!open) counter.Shop?.Hide();
    }

    private Counter NewCounter(string shop)
    {
        var counter = new Counter();
        counter.Desk = new ShopCounter(_log, _texts, shop, "shop.buy", shop == TownShops.Market ? "shop.market.closed" : "shop.closed", () => counter.Shop?.Show())
        {
            Met = clerk =>
            {
                if (shop == TownShops.Market) counter.Recruiter = Recruiter.Hire(clerk, _texts.Get("shop.market.hire"));
            },
        };
        return counter;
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
