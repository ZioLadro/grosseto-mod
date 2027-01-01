using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Pills;
using GrossetoMod.Game;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>The heroin. Every PC makes the same product by itself; the stations, the chemists and the mixes are the game's.</summary>
internal sealed class HeroinModule : IGameModule
{
    private const float TickSeconds = 1f, RefreshSeconds = 4f;

    private readonly MelonLogger.Instance _log;
    private readonly DrugBase _base;
    private readonly HeroinProducts _products;
    private readonly PoppyItems _poppy;
    private int _refreshes;
    private float _nextTick, _nextRefresh;

    public HeroinModule(MelonLogger.Instance log, Localizer texts, ModConfig config)
    {
        _log = log;
        _base = new DrugBase(log, texts, HeroinId.Base, "heroinbase", config.HeroinBasePrice, new Color(0.62f, 0.45f, 0.3f), new Color(0.2f, 0.2f, 0.22f));
        _products = new HeroinProducts(log, texts, config, new NewProducts(log));
        _poppy = new PoppyItems(log, texts, config.PoppySeedPrice);
    }

    public ModuleId Id => ModuleId.Heroin;

    public void RegisterItems(string moment)
    {
        _products.Prepare(moment);
        _base.Register(moment);
        _products.Teach();
        _poppy.Register(moment);
    }

    public void OnStart()
    {
        if (!_base.Registered) _base.Register("late, saved base may be missing");
        _products.Open = PoppyWorks.Open = true;
        PoppyItems.Offer();
        _products.Create();
        _products.LookForBase();
        StationRecipes.Update();
        NewProducts.SetLegalStatuses();
        NewProducts.Rename(_products.NameOf);
        _refreshes = 4;
        _nextRefresh = Time.unscaledTime + RefreshSeconds;
        _log.Msg("Module Heroin: started");
    }

    public void OnUpdate()
    {
        if (Time.unscaledTime < _nextTick) return;
        _nextTick = Time.unscaledTime + TickSeconds;
        StationRecipes.Update();
        _products.Discover();
        if (_refreshes == 0 || Time.unscaledTime < _nextRefresh) return;
        _refreshes--;
        _nextRefresh = Time.unscaledTime + RefreshSeconds;
        NewProducts.RefreshIcons();
        // On a guest the shelves fill up a moment later.
        _products.LookForBase();
    }

    public void OnStop()
    {
        _products.Open = PoppyWorks.Open = false;
        _products.ForgetBase();
        StationRecipes.Update();
        _log.Msg("Module Heroin: stopped");
    }

    internal bool DebugGive(int quantity, int grade) => _base.Give(quantity, grade);
}
