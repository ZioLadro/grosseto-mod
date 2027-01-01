using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Shops;
using GrossetoMod.Game;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>
/// Barber, clothes, tattoos, skateboards, pawn shop and body shop. The screens, the prices and the payments are the game's, on every PC; the host only moves the clerks.
/// </summary>
internal sealed class ServicesModule : IGameModule
{
    private const float TickSeconds = 1f;

    /// <summary>The clothes shop of Hyland Point.</summary>
    private const string Boutique = "thrifty_threads";

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly ClerkWardrobe _wardrobe;
    private readonly Dictionary<string, ShopCounter> _counters = new();
    private readonly Func<ModuleId> _running;
    private TownShop? _clothes;
    private float _nextTick;
    private (string Shop, string Text, float At)? _line;

    public ServicesModule(MelonLogger.Instance log, Localizer texts, Func<ModuleId> running)
    {
        _log = log;
        _texts = texts;
        _running = running;
        _wardrobe = new ClerkWardrobe(log, TownShops.Services);
    }

    public ModuleId Id => ModuleId.Services;

    public bool Open { get; private set; }

    public void OnStart()
    {
        _clothes = TownShop.Open(TownShops.Clothes, _texts.Get("shop.clothes.name"), Boutique, null, TownShop.CopyOf(Boutique, price => price).Concat(_running().HasFlag(ModuleId.Bags) ? Core.Gear.Bags.All.Select(b => new ShopOffer(b.Id)) : Array.Empty<ShopOffer>()));
        Add(TownShops.Barber, "shop.barber.ask", () => Look(LooksScreen.OpenBarber()));
        Add(TownShops.Clothes, "shop.buy", () => _clothes?.Show());
        _counters[TownShops.Skate] = new ShopCounter(_log, _texts, TownShops.Skate, "shop.skate.ask", "shop.closed", () => { }) { Met = clerk => SkateSeller.Teach(clerk, _log) };
        Add(TownShops.Tattoo, "shop.tattoo.ask", () => Look(LooksScreen.OpenTattoos()));
        Add(TownShops.Pawn, "shop.pawn.ask", Pawn);
        Add(TownShops.Paint, "shop.paint.ask", Paint, ("shop.paint.fetch", Fetch, () => PaintYard.Here() == null && PaintYard.Away() != null), ("shop.paint.back", SendBack, () => PaintYard.Here() != null));
        _nextTick = 0f;
        Open = true;
        _log.Msg($"Module Services: started, {_clothes.Count} clothes");
    }

    public void OnUpdate()
    {
        PawnDesk.Update();
        if (PaintYard.Update()) Say(TownShops.Paint, "shop.paint.done");
        if (_line is { } line && Time.unscaledTime >= line.At)
        {
            _line = null;
            if (ClerkNpc.Find(line.Shop) is { IsReady: true } clerk) clerk.ToS1().DialogueHandler.ShowRawWorldspaceText(line.Text, 6f);
        }
        if (Time.unscaledTime < _nextTick) return;
        _nextTick = Time.unscaledTime + TickSeconds;
        var now = GameClock.Absolute(S1API.GameTime.TimeManager.ElapsedDays, S1API.GameTime.TimeManager.CurrentTime);
        foreach (var (shop, counter) in _counters)
        {
            var open = TownShops.HoursOf(shop).IsOpen(now);
            counter.Attend(open);
            if (!open && shop == TownShops.Clothes) _clothes?.Hide();
            if (!open && shop == TownShops.Pawn) PawnDesk.Shut();
        }
    }

    public void OnStop()
    {
        Open = false;
        _line = null;
        PawnDesk.Stop();
        PaintYard.Stop();
        _clothes?.Discard();
        _clothes = null;
        foreach (var counter in _counters.Values) counter.Leave();
        _counters.Clear();
        _log.Msg("Module Services: stopped");
    }

    public void Dress() => _wardrobe.Dress(Open);

    private void Add(string shop, string question, Action served, params (string, Action, Func<bool>)[] also) =>
        _counters[shop] = new ShopCounter(_log, _texts, shop, question, "shop.closed", served) { Also = also };

    /// <summary>A moment later: the end of the conversation takes away whatever is being said.</summary>
    private void Say(string shop, string text) => _line = (shop, _texts.Get(text), Time.unscaledTime + 0.6f);

    private void Pawn()
    {
        if (PawnDesk.Offended) Say(TownShops.Pawn, "shop.pawn.angry");
        else Look(ClerkNpc.Find(TownShops.Pawn) is { IsReady: true } clerk && PawnDesk.Open(clerk.ToS1()));
    }

    private void Paint()
    {
        if (PaintYard.Here() is not { } car) Say(TownShops.Paint, PaintYard.Away() == null ? "shop.paint.none" : "shop.paint.far");
        else if (car.IsOccupied) Say(TownShops.Paint, "shop.paint.busy");
        else Look(PaintYard.Paint(car));
    }

    private void Fetch()
    {
        if (PaintYard.Away() is not { } car) return;
        if (car.IsOccupied)
        {
            Say(TownShops.Paint, "shop.paint.busy");
            return;
        }
        PaintYard.Fetch(car);
        Say(TownShops.Paint, "shop.paint.fetched");
    }

    private void SendBack()
    {
        if (PaintYard.Here() is not { } car) return;
        if (car.IsOccupied) Say(TownShops.Paint, "shop.paint.busy");
        else if (PaintYard.SendBack(car)) Say(TownShops.Paint, "shop.paint.sent");
    }

    private void Look(bool opened)
    {
        if (!opened) _log.Warning("The game has no screen for this service, or it is already open");
    }
}
