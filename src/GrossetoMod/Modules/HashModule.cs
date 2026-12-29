using GrossetoMod.Core.Hash;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Game;
using GrossetoMod.UI;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>
/// Scraps from the harvest, the sieve and the presses, hash as a product. Every player works at the sieve and at the
/// manual press on their own PC; the birth of a new kind of hash and the automatic presses go through the host.
/// </summary>
internal sealed class HashModule : IGameModule
{
    private const string DefaultWeed = "ogkush";
    private const int DebugScraps = 10, DebugPieces = 5;
    private const float RefreshSeconds = 4f;

    private readonly MelonLogger.Instance _log;
    private readonly WeedScraps _scraps;
    private readonly HashProducts _products;
    private readonly StationItems _stations;
    private readonly StationScreen _screen;
    private readonly AutoPressing _autoPressing;
    private readonly Session _session;
    private readonly ModConfig _config;
    private bool _running;
    private int _debugQuality = 2;
    private int _refreshes;
    private float _nextRefresh;

    public HashModule(MelonLogger.Instance log, Localizer texts, ModConfig config, Session session)
    {
        _log = log;
        _scraps = new WeedScraps(log, texts);
        _products = new HashProducts(log, texts, config.HashPriceMultiplier);
        _screen = new StationScreen(log, texts, _scraps, _products, config.PressSeconds, config.SieveSwings, Prepare);
        _stations = new StationItems(log, texts, config.SievePrice, config.PressPrice, config.AutoPressPrice, (kind, model) =>
        {
            if (_running) _screen.Open(kind, model);
            else GameApi.Notify(texts.Get("station.unavailable"));
        });
        _session = session;
        _config = config;
        _autoPressing = new AutoPressing(log, texts, config, session, _products, Prepare);
        session.Received += Receive;
        _products.Made += (weed, price) =>
        {
            if (session.HasReadyPeers) session.SendToAll(MessageType.HashNews, new HashNews { Weed = weed, Price = price }.Encode());
        };
    }

    public ModuleId Id => ModuleId.Hash;

    public void RegisterItems(string moment)
    {
        _products.Prepare();
        _scraps.Register(moment);
        _stations.Register(moment);
    }

    public void ForgetPlacedItems() 
    {
        _stations.ForgetPlaced();
        _autoPressing.ForgetPlaced();
    }

    public void OnStart()
    {
        if (!_scraps.Registered) _scraps.Register("late, saved scraps may be missing");
        if (!_stations.Registered) _stations.Register("late, saved stations may be missing");
        _scraps.Start();
        _stations.AddToShops(_session.AllowedModules(_config.EnabledModules) is var allowed && allowed.HasFlag(ModuleId.Shops | ModuleId.Map));
        _autoPressing.Start();
        _running = true;
        _refreshes = 4;
        _nextRefresh = Time.unscaledTime + RefreshSeconds;
        _log.Msg("Module Hash: started");
    }

    public void OnUpdate()
    {
        _stations.Update();
        _screen.Update();
        _autoPressing.Update();
        _products.Update();
        if (_refreshes == 0 || Time.unscaledTime < _nextRefresh) return;
        _refreshes--;
        _nextRefresh = Time.unscaledTime + RefreshSeconds;
        HashProducts.RefreshIcons();
    }

    public void OnStop()
    {
        _running = false;
        _autoPressing.Stop();
        _screen.Close();
        _screen.Forget();
        _products.Forget();
        _scraps.Stop();
        _log.Msg("Module Hash: stopped");
    }

    /// <summary>The host makes the product at once; the others ask for it.</summary>
    private void Prepare(string weed)
    {
        if (_products.Known(weed) != null) return;
        if (GameApi.Role == SessionRole.Client) _session.Send(_session.HostId, MessageType.HashAsk, new HashNews { Weed = weed }.Encode());
        else _products.For(weed, othersToo: _session.HasReadyPeers);
    }

    private void Receive(ulong sender, MessageType type, byte[] payload)
    {
        if (_running) _autoPressing.Receive(sender, type, payload);
        if (!_running || type is not (MessageType.HashAsk or MessageType.HashNews) || !HashNews.TryDecode(payload, out var news)) return;
        if (type == MessageType.HashAsk && GameApi.Role == SessionRole.Host)
        {
            // A new product is announced to everybody as it is made.
            if (_products.Known(news.Weed) is { } known)
                _session.Send(sender, MessageType.HashNews, new HashNews { Weed = news.Weed, Price = (int)known.MarketValue }.Encode());
            else _products.For(news.Weed, othersToo: true);
        }
        else if (type == MessageType.HashNews && GameApi.Role == SessionRole.Client && sender == _session.HostId && _products.Known(news.Weed) == null)
            _products.For(news.Weed, Math.Max(HashFormula.MinPrice, news.Price));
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
        var hash = _products.For(GameApi.WeedInHand() ?? DefaultWeed, othersToo: _session.HasReadyPeers);
        var item = hash == null ? null : HashProducts.Create(hash, DebugPieces, quality);
        var given = item != null && GameApi.TryGiveItem(item);
        _log.Msg($"Debug hash: {(given ? $"{DebugPieces} x {hash!.Name}" : "no hash")}, {(_scraps.Give(DebugScraps, quality) ? $"{DebugScraps} scraps" : "no scraps")}, quality {quality}");
    }
}
