using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Game;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.UI;
using MelonLoader;

namespace GrossetoMod.Modules;

/// <summary>Fanny pack, backpack and duffel bag: worn like clothes, opened with a key like the game's containers.</summary>
internal sealed class BagsModule : IGameModule
{
    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly ModConfig _config;
    private readonly BagItems _items;
    private bool _open;

    public BagsModule(MelonLogger.Instance log, Localizer texts, ModConfig config)
    {
        (_log, _texts, _config) = (log, texts, config);
        _items = new BagItems(log, texts, config);
    }

    public ModuleId Id => ModuleId.Bags;

    public void RegisterItems(string moment) => _items.Register(moment);

    public void OnStart()
    {
        if (!_items.Registered) _items.Register("late, saved bags may be missing");
        BagSlots.Active = true;
        BagSlots.Tell();
        _log.Msg($"Module Bags: started, wearing {BagSlots.Worn?.Key ?? "none"}, {BagSlots.Mine.Count(s => s.ItemInstance != null)} slots in use");
    }

    public void OnUpdate()
    {
        if (!Singleton<StorageMenu>.InstanceExists) return;
        var menu = Singleton<StorageMenu>.Instance;
        if (_open && !menu.IsOpen) _open = false;
        if (!GameApi.KeyPressed(_config.BagKey)) return;
        if (_open) menu.Close();
        else if (PlayerSingleton<PlayerCamera>.Instance.ActiveUIElementCount == 0 && !GameApi.PlayerIncapacitated && BagSlots.Open > 0)
        {
            BagSlots.Show(_texts.Get(BagSlots.Worn is { } bag ? bag.Key + ".name" : "bag.lost"), _texts.Get("bag.close", _config.BagKey));
            _open = true;
        }
    }

    public void OnStop()
    {
        if (_open && Singleton<StorageMenu>.InstanceExists && Singleton<StorageMenu>.Instance.IsOpen) Singleton<StorageMenu>.Instance.Close();
        _open = false;
        BagSlots.Active = false;
        _log.Msg("Module Bags: stopped");
    }
}
