using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Shops;
using GrossetoMod.Game;
using GrossetoMod.UI;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>A new face, by day and with an account in the bank. What is done stays, also with the module off: it is in the game's own save.</summary>
internal sealed class SurgeonModule : IGameModule
{
    private const float TickSeconds = 1f, Patience = 2f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly ClerkWardrobe _wardrobe;
    private readonly SurgeryScreen _screen;
    private ShopCounter? _counter;
    private float _nextTick, _wantedUntil;

    public SurgeonModule(MelonLogger.Instance log, Localizer texts, ModConfig config)
    {
        _log = log;
        _texts = texts;
        _wardrobe = new ClerkWardrobe(log, new[] { TownShops.Surgeon });
        _screen = new SurgeryScreen(log, texts, () => config.SurgeryPercent);
    }

    public ModuleId Id => ModuleId.Surgeon;

    public bool Open { get; private set; }

    public void OnStart()
    {
        _counter = new ShopCounter(_log, _texts, TownShops.Surgeon, "shop.surgeon.ask", "shop.closed", () => _wantedUntil = Time.unscaledTime + Patience);
        _nextTick = 0f;
        Open = true;
        _log.Msg("Module Surgeon: started");
    }

    public void OnUpdate()
    {
        // The conversation is still on the screen when the answer arrives.
        if (_wantedUntil > Time.unscaledTime && _screen.TryOpen()) _wantedUntil = 0f;
        _screen.Update();
        if (Time.unscaledTime < _nextTick) return;
        _nextTick = Time.unscaledTime + TickSeconds;
        _counter?.Attend(TownShops.HoursOf(TownShops.Surgeon).IsOpen(GameClock.Absolute(S1API.GameTime.TimeManager.ElapsedDays, S1API.GameTime.TimeManager.CurrentTime)));
    }

    public void OnStop()
    {
        Open = false;
        _screen.CloseNow();
        _counter?.Leave();
        _counter = null;
        _log.Msg("Module Surgeon: stopped");
    }

    public void Dress() => _wardrobe.Dress(Open);
}
