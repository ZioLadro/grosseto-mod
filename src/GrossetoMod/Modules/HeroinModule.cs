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
    private int _refreshes;
    private float _nextTick, _nextRefresh;

    public HeroinModule(MelonLogger.Instance log, Localizer texts, ModConfig config)
    {
        _log = log;
        _base = new DrugBase(log, texts, HeroinId.Base, "heroinbase", config.HeroinBasePrice, new Color(0.62f, 0.45f, 0.3f), new Color(0.2f, 0.2f, 0.22f));
        _products = new HeroinProducts(log, texts, config, new NewProducts(log));
    }

    public ModuleId Id => ModuleId.Heroin;

    public void RegisterItems(string moment)
    {
        _products.Prepare(moment);
        _base.Register(moment);
        _products.Teach();
    }

    public void OnStart()
    {
        if (!_base.Registered) _base.Register("late, saved base may be missing");
        _products.Open = true;
        _products.Create();
        StationRecipes.Update();
        NewProducts.SetLegalStatuses();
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
    }

    public void OnStop()
    {
        _products.Open = false;
        StationRecipes.Update();
        _log.Msg("Module Heroin: stopped");
    }

    internal bool DebugGive(int quantity, int grade) => _base.Give(quantity, grade);
}
