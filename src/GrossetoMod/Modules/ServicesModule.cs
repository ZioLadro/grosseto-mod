using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Shops;
using GrossetoMod.Game;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>
/// Barber, clothes and tattoos. The screens, the prices and the payments are the game's, on every PC; the host only moves the clerks.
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
    private TownShop? _clothes;
    private float _nextTick;

    public ServicesModule(MelonLogger.Instance log, Localizer texts)
    {
        _log = log;
        _texts = texts;
        _wardrobe = new ClerkWardrobe(log, TownShops.Services);
    }

    public ModuleId Id => ModuleId.Services;

    public bool Open { get; private set; }

    public void OnStart()
    {
        _clothes = TownShop.Open(TownShops.Clothes, _texts.Get("shop.clothes.name"), Boutique, null, TownShop.CopyOf(Boutique, price => price));
        Add(TownShops.Barber, "shop.barber.ask", () => Look(LooksScreen.OpenBarber()));
        Add(TownShops.Clothes, "shop.buy", () => _clothes?.Show());
        Add(TownShops.Tattoo, "shop.tattoo.ask", () => Look(LooksScreen.OpenTattoos()));
        _nextTick = 0f;
        Open = true;
        _log.Msg($"Module Services: started, {_clothes.Count} clothes");
    }

    public void OnUpdate()
    {
        if (Time.unscaledTime < _nextTick) return;
        _nextTick = Time.unscaledTime + TickSeconds;
        var now = GameClock.Absolute(S1API.GameTime.TimeManager.ElapsedDays, S1API.GameTime.TimeManager.CurrentTime);
        foreach (var (shop, counter) in _counters)
        {
            var open = TownShops.HoursOf(shop).IsOpen(now);
            counter.Attend(open);
            if (!open && shop == TownShops.Clothes) _clothes?.Hide();
        }
    }

    public void OnStop()
    {
        Open = false;
        _clothes?.Discard();
        _clothes = null;
        foreach (var counter in _counters.Values) counter.Leave();
        _counters.Clear();
        _log.Msg("Module Services: stopped");
    }

    public void Dress() => _wardrobe.Dress(Open);

    private void Add(string shop, string question, Action served) => _counters[shop] = new ShopCounter(_log, _texts, shop, question, "shop.closed", served);

    private void Look(bool opened)
    {
        if (!opened) _log.Warning("The game has no screen for this service, or it is already open");
    }
}
