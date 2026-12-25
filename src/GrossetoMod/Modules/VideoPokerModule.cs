using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Game;
using GrossetoMod.UI;
using MelonLoader;

namespace GrossetoMod.Modules;

/// <summary>
/// Hands are computed on the PC of whoever plays, and each player's cash is their own,
/// so co-op needs no messages here.
/// </summary>
internal sealed class VideoPokerModule : IGameModule
{
    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly LaptopItem _laptop;
    private readonly LaptopScreen _screen;
    private bool _running;

    public VideoPokerModule(MelonLogger.Instance log, Localizer texts, ModConfig config)
    {
        _log = log;
        _texts = texts;
        _screen = new LaptopScreen(log, texts);
        _laptop = new LaptopItem(log, texts, config.LaptopPrice, config.DebugMode, OpenLaptop);
    }

    public ModuleId Id => ModuleId.VideoPoker;

    public void RegisterItems(string moment) => _laptop.Register(moment);

    public void ForgetPlacedItems() => _laptop.ForgetPlaced();

    public void OpenLaptop()
    {
        if (_running) _screen.Open();
        else GameApi.Notify(_texts.Get("laptop.unavailable"));
    }

    public void DebugGive()
    {
        var given = _laptop.GiveToPlayer();
        if (given) GameApi.GiveCash(1000);
        _log.Msg($"Debug give: {(given ? "laptop and $1000 added" : "refused, no room or item not registered")}");
        GameApi.Notify(_texts.Get(given ? "laptop.given" : "laptop.full"));
    }

    public void OnStart()
    {
        _running = true;
        if (!_laptop.Registered) _laptop.Register("late, saved laptops may be missing");
        _laptop.AddToShops();
        _log.Msg("Module VideoPoker: started");
    }

    public void OnUpdate()
    {
        _laptop.Update();
        _screen.Update();
    }

    public void OnStop()
    {
        _running = false;
        _screen.Close();
        _log.Msg("Module VideoPoker: stopped");
    }
}
