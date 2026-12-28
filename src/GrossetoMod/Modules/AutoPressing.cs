using GrossetoMod.Core.Hash;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Net;
using GrossetoMod.Game;
using GrossetoMod.UI;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>The automatic presses. The host keeps their contents and the queue; the others ask, and see its news.</summary>
internal sealed class AutoPressing
{
    private const float NewsSeconds = 5f, TickSeconds = 0.5f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly ModConfig _config;
    private readonly Session _session;
    private readonly HashProducts _products;
    private readonly AutoPresses _presses;
    private readonly AutoPressScreen _screen;
    /// <summary>Only on the host.</summary>
    private AutoPressDesk? _desk;
    /// <summary>Only on the others.</summary>
    private PressNews? _news;
    private bool _running;
    private float _nextNews, _nextTick;

    /// <param name="prepare">Makes sure that the hash of a weed exists, now or after the host's answer.</param>
    public AutoPressing(MelonLogger.Instance log, Localizer texts, ModConfig config, Session session, HashProducts products, Action<string> prepare)
    {
        _log = log;
        _texts = texts;
        _config = config;
        _session = session;
        _products = products;
        _presses = new AutoPresses(log, texts, Use, WhyNotRemovable);
        _screen = new AutoPressScreen(log, texts, products, StateOf, MinutesLeft, () => _desk?.MaxQueue ?? _news?.MaxQueue ?? 0, Ask, prepare);
    }

    public void Start()
    {
        _running = true;
        _news = null;
        _desk = GameApi.Role == SessionRole.Client ? null : new AutoPressDesk(AutoPressSave.State.Presses, _config.AutoPressMinutes, _config.AutoPressQueue);
    }

    public void Stop()
    {
        _screen.Close();
        _screen.Forget();
        _running = false;
        _desk = null;
        _news = null;
    }

    public void ForgetPlaced() => _presses.Forget();

    public void Update()
    {
        if (!_running) return;
        _presses.Update(StateOf, MinutesLeft, id =>
        {
            if (_desk != null && _desk.Forget(id)) Tell();
        });
        _screen.Update();
        if (_desk == null || Time.unscaledTime < _nextTick) return;
        _nextTick = Time.unscaledTime + TickSeconds;
        var changed = _desk.Tick(GameApi.Minute);
        changed |= _desk.FreeAbsent(p => p == GameApi.PlayerId || ulong.TryParse(p, out var id) && _session.IsReady(id));
        if (changed || Time.unscaledTime >= _nextNews) Tell();
    }

    public void Receive(ulong sender, MessageType type, byte[] payload)
    {
        if (type == MessageType.PressAct && PressRequest.TryDecode(payload, out var request))
        {
            if (_desk != null)
            {
                request.Ok = Do(request, sender.ToString());
                if (request.Act is PressAct.Open or PressAct.Load) _session.Send(sender, MessageType.PressAct, request.Encode());
            }
            else if (sender == _session.HostId && request.Ok is { } ok) Answered(request, ok);
        }
        else if (type == MessageType.Presses && _desk == null && sender == _session.HostId && PressNews.TryDecode(payload, out var news)) _news = news;
    }

    private void Use(string id)
    {
        if (_running) Ask(new PressRequest { Act = PressAct.Open, Press = id });
        else GameApi.Notify(_texts.Get("station.unavailable"));
    }

    private void Ask(PressRequest request)
    {
        if (_desk == null) _session.Send(_session.HostId, MessageType.PressAct, request.Encode());
        else Answered(request, Do(request, GameApi.PlayerId));
    }

    private bool Do(PressRequest request, string player)
    {
        var ok = false;
        switch (request.Act)
        {
            case PressAct.Open:
                ok = _presses.ModelOf(request.Press) != null && _desk!.Open(request.Press, player);
                break;
            case PressAct.Close:
                _desk!.Close(request.Press, player);
                ok = true;
                break;
            case PressAct.Load:
                // The product first: without it the pieces could not come out.
                ok = (_products.Known(request.Weed) ?? _products.For(request.Weed, othersToo: _session.HasReadyPeers)) != null
                    && _desk!.Load(request.Press, player, request.Weed, request.Quality, request.Count, GameApi.Minute);
                _log.Msg($"Automatic press: {request.Count} cycles of {request.Weed}, quality {request.Quality}, {(ok ? "started" : "refused")}");
                break;
            case PressAct.Take:
                ok = _desk!.Take(request.Press, player, request.Count);
                break;
        }
        if (ok) Tell();
        return ok;
    }

    private void Answered(PressRequest request, bool ok)
    {
        switch (request.Act)
        {
            case PressAct.Open when !ok:
                GameApi.Notify(_texts.Get("autopress.busy"));
                break;
            // The second answer, if E was pressed twice.
            case PressAct.Open when _screen.Shows(request.Press):
                break;
            case PressAct.Open:
                if (_presses.ModelOf(request.Press) is not { } model || !_screen.Open(request.Press, model)) Ask(new PressRequest { Act = PressAct.Close, Press = request.Press });
                break;
            case PressAct.Load:
                _screen.Loaded(ok);
                break;
            case PressAct.Take when !ok:
                _log.Warning($"Automatic press: {request.Count} pieces were not there to take");
                break;
        }
    }

    private void Tell()
    {
        _nextNews = Time.unscaledTime + NewsSeconds;
        if (_desk == null || !_session.HasReadyPeers) return;
        _session.SendToAll(MessageType.Presses, new PressNews
        {
            Presses = new(_desk.Presses), Users = new(_desk.Users), CycleMinutes = _desk.CycleMinutes, MaxQueue = _desk.MaxQueue,
        }.Encode());
    }

    private AutoPress? StateOf(string id)
    {
        if (_desk != null) return _desk.Presses.GetValueOrDefault(id);
        if (_news != null) return _news.Presses.GetValueOrDefault(id);
        // Switched off: what is inside stays there, and stops the press from being picked up.
        return GameApi.Role == SessionRole.Client ? null : AutoPressSave.State.Presses.GetValueOrDefault(id);
    }

    private int MinutesLeft(AutoPress press) =>
        Math.Clamp((_desk?.CycleMinutes ?? _news?.CycleMinutes ?? 0) - (GameApi.Minute - press.Since), 0, _desk?.CycleMinutes ?? _news?.CycleMinutes ?? 0);

    private string? WhyNotRemovable(string id)
    {
        if (StateOf(id) is { Empty: false }) return _texts.Get("autopress.notEmpty");
        return (_desk?.Users ?? _news?.Users)?.ContainsKey(id) == true ? _texts.Get("autopress.busy") : null;
    }
}
