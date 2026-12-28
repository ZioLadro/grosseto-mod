using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Game;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>Scraps from the harvest and hash as a product. The stations that turn one into the other are not here yet.</summary>
internal sealed class HashModule : IGameModule
{
    private const string DefaultWeed = "ogkush";
    private const int DebugScraps = 10, DebugPieces = 5;
    private const float RefreshSeconds = 4f;

    private readonly MelonLogger.Instance _log;
    private readonly WeedScraps _scraps;
    private readonly HashProducts _products;
    private int _debugQuality = 2;
    private int _refreshes;
    private float _nextRefresh;

    public HashModule(MelonLogger.Instance log, Localizer texts, ModConfig config)
    {
        _log = log;
        _scraps = new WeedScraps(log, texts);
        _products = new HashProducts(log, texts, config.HashPriceMultiplier);
    }

    public ModuleId Id => ModuleId.Hash;

    public void RegisterItems(string moment)
    {
        _products.Prepare();
        _scraps.Register(moment);
    }

    public void OnStart()
    {
        if (!_scraps.Registered) _scraps.Register("late, saved scraps may be missing");
        _scraps.Start();
        _refreshes = 4;
        _nextRefresh = Time.unscaledTime + RefreshSeconds;
        _log.Msg("Module Hash: started");
    }

    public void OnUpdate()
    {
        if (_refreshes == 0 || Time.unscaledTime < _nextRefresh) return;
        _refreshes--;
        _nextRefresh = Time.unscaledTime + RefreshSeconds;
        HashProducts.RefreshIcons();
    }

    public void OnStop()
    {
        _scraps.Stop();
        _log.Msg("Module Hash: stopped");
    }

    /// <summary>Scraps and hash of one quality, the next one at each press. From the weed in hand, or OG Kush.</summary>
    public void DebugGive()
    {
        if (GameApi.Role == SessionRole.Client)
        {
            _log.Msg("Debug hash: only the host can create products");
            return;
        }
        var quality = _debugQuality;
        _debugQuality = (_debugQuality + 1) % 5;
        var hash = _products.For(GameApi.WeedInHand() ?? DefaultWeed);
        var item = hash == null ? null : HashProducts.Create(hash, DebugPieces, quality);
        var given = item != null && GameApi.TryGiveItem(item);
        _log.Msg($"Debug hash: {(given ? $"{DebugPieces} x {hash!.Name}" : "no hash")}, {(_scraps.Give(DebugScraps, quality) ? $"{DebugScraps} scraps" : "no scraps")}, quality {quality}");
    }
}
