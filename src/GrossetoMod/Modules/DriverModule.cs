using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Driver;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Game;
using Il2CppScheduleOne.Messaging;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>
/// The driver and his van. The players write to him where to come and where to go; the host decides, and the others see the
/// van, use it and can write too.
/// </summary>
internal sealed class DriverModule : IGameModule, IDriverOutput
{
    /// <summary>First part of the texts and of the reply buttons.</summary>
    private const string Prefix = "driver.";
    private const string Load = Prefix + "go.load:", Send = Prefix + "go.send:", Never = Prefix + "never";
    private const float TickSeconds = 0.5f, AskEvery = 5f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly ModConfig _config;
    private readonly Session _session;
    private readonly Queue<string> _orders = new();
    private readonly TownVan _van;
    private DriverDesk? _desk;
    private DriverNews? _told;
    private IntPtr _talk;
    private string _announced = "";
    private bool _running, _failed;
    private float _nextTick, _nextAsk, _nextDress;

    public DriverModule(MelonLogger.Instance log, Localizer texts, ModConfig config, Session session)
    {
        (_log, _texts, _config, _session) = (log, texts, config, session);
        _van = new TownVan(log);
        session.Received += Receive;
        DriverNpc.ReplyChosen += label => { if (_desk != null) _orders.Enqueue(label); };
    }

    public ModuleId Id => ModuleId.Driver;

    private static bool Guest => GameApi.Role == SessionRole.Client;

    private DriverNews? Now => Guest ? _told : _desk is not { } desk ? null : new DriverNews
    {
        Van = _van.NetworkId, Seen = _van.Seen, Open = _van.AtDock && desk.State.Stage == VanStage.Waiting,
        CanCall = desk.CanCall, CanSend = desk.CanSend, CanDismiss = desk.CanDismiss, CanTell = desk.State.Stage == VanStage.Driving,
    };

    public void OnStart()
    {
        _running = true;
        _told = null;
        _announced = "";
        _nextTick = _nextAsk = 0f;
        _orders.Clear();
        if (!Guest) _desk = new DriverDesk(DriverSave.State, _config.Driver, this);
        _log.Msg($"Module Driver: started, {(Guest ? "the host decides" : Describe())}");
    }

    public void OnUpdate()
    {
        if (_desk is { } desk) _van.Update(desk.State.Loading);
        if (Time.unscaledTime < _nextTick) return;
        _nextTick = Time.unscaledTime + TickSeconds;
        if (Guest && _told == null && Time.unscaledTime >= _nextAsk)
        {
            _nextAsk = Time.unscaledTime + AskEvery;
            _session.Send(_session.HostId, MessageType.DriverAsk, Array.Empty<byte>());
        }
        if (_desk != null) Decide(_desk);
        if (Now is { } news && (Guest ? TownVan.Find(news.Van) : _van.Vehicle) is { } van) TownVan.Show(van, news.Seen, news.Open);
    }

    public void OnStop()
    {
        _running = false;
        if (_desk != null)
        {
            Note();
            if (GameApi.InGame)
            {
                DriverNpc.Find()?.Hide();
                _van.Stop();
            }
            else _van.Forget();
        }
        _desk = null;
        _told = null;
        _log.Msg("Module Driver: stopped");
    }

    /// <summary>What is in the van, into the save. Before the game writes it, and when the van goes.</summary>
    public void Note()
    {
        if (_desk != null && _van.Vehicle != null) _desk.State.Goods = _van.Goods();
    }

    /// <summary>On every PC, with the module on or off: S1API creates the contact either way.</summary>
    public void Dress()
    {
        if (_failed || Time.unscaledTime < _nextDress) return;
        _nextDress = Time.unscaledTime + 1f;
        try
        {
            if (DriverNpc.Find() is not { IsReady: true } driver) return;
            driver.EnsureDressed();
            if (driver.ToS1().MSGConversation is { } talk && talk.Pointer != _talk) Write(talk);
            if (Guest) return;
            if (_van.Vehicle is { } van && _van.Seen) driver.Board(van);
            else driver.Hide();
        }
        catch (Exception e)
        {
            _failed = true;
            _log.Error($"The driver has a problem: {e}");
        }
    }

    private void Write(MSGConversation talk)
    {
        _talk = talk.Pointer;
        foreach (var (key, shown) in new (string, Func<DriverNews, bool>)[] { ("call", n => n.CanCall), ("send", n => n.CanSend), ("dismiss", n => n.CanDismiss), ("tell", n => n.CanTell) })
            DriverNpc.Offer(talk, _texts.Get(Prefix + key), () => _running && Now is { } news && shown(news), () => { if (_desk != null) _orders.Enqueue(key); });
    }

    private void Decide(DriverDesk desk)
    {
        var state = desk.State;
        // Without his conversation the messages would be lost.
        if (DriverNpc.Find() is not { IsReady: true } driver || driver.ToS1().MSGConversation == null) return;
        if (_van.Vehicle == null && !_van.Start(state.Goods)) return;
        var now = GameApi.Minute;
        while (_orders.TryDequeue(out var order)) Obey(desk, order, now);
        if (state.Stage == VanStage.Driving) _van.Approach(state.Place, Math.Max(0, state.Arrive - now));
        // A save can be loaded with the van at a dock.
        else if (state.Stage == VanStage.Waiting && !_van.AtDock) _van.Arrive(state.Place);
        var before = state.Stage;
        desk.Update(now, GameApi.Rank, GameApi.OwnedPlaces().Any(p => EstateProperty.IsOurs(p.PropertyCode) && p.LoadingDocks is { Length: > 0 }));
        if (state.Stage == VanStage.Free && before != VanStage.Free) _van.Depart();
        if (state.Stage != before) _log.Msg($"Driver: {Describe()}");
        Announce();
    }

    private void Obey(DriverDesk desk, string order, int now)
    {
        var state = desk.State;
        switch (order)
        {
            case "call" when desk.CanCall:
                Ask("ask.load", Load, Places().Where(p => !(state.Stage == VanStage.Waiting && state.Loading && state.Place == p)));
                return;
            case "send" when desk.CanSend:
                Ask("ask.send", Send, Places().Where(p => !(state.Stage == VanStage.Waiting && state.Place == p)).Concat(PortOpen ? new[] { DriverDesk.Port } : Array.Empty<string>()));
                return;
            case "dismiss":
                if (desk.Dismiss()) _van.Depart();
                return;
            case "tell":
                desk.Tell();
                return;
        }
        var load = order.StartsWith(Load, StringComparison.Ordinal);
        if (!load && !order.StartsWith(Send, StringComparison.Ordinal)) return;
        var place = order[(load ? Load : Send).Length..];
        // The button may be an old one, from a save.
        if (place == DriverDesk.Port ? !PortOpen : !Places().Contains(place)) return;
        var stood = state.Stage == VanStage.Waiting;
        if (!desk.Order(load, place, now)) return;
        if (stood && state.Stage == VanStage.Driving) _van.Depart();
        _log.Msg($"Driver: {(load ? "called to" : "sent to")} {place}, {Describe()}");
    }

    private bool PortOpen => _config.EnabledModules.HasFlag(ModuleId.Export);

    /// <summary>Only where there is a loading dock, as for the shops that deliver.</summary>
    private static List<string> Places() => GameApi.OwnedPlaces().Where(p => p.LoadingDocks is { Length: > 0 }).Select(p => p.PropertyCode).ToList();

    private void Ask(string textKey, string label, IEnumerable<string> places)
    {
        if (DriverNpc.Find() is not { } driver) return;
        var all = places.ToList();
        if (all.Count == 0)
        {
            ((IDriverOutput)this).Say("nowhere");
            return;
        }
        driver.SendTextMessage(_texts.Get(Prefix + textKey), all.Select(p => driver.Reply(label + p, NameOf(p))).Append(driver.Reply(Never, _texts.Get(Never))).ToArray());
    }

    private string NameOf(string place) => place == DriverDesk.Port ? _texts.Get(Prefix + "port") : GameApi.OwnedPlaces().FirstOrDefault(p => p.PropertyCode == place)?.PropertyName ?? place;

    private void Announce()
    {
        var news = Now!.Encode();
        var text = Convert.ToBase64String(news);
        if (text == _announced) return;
        _announced = text;
        if (_session.HasReadyPeers) _session.SendToAll(MessageType.Driver, news);
    }

    private void Receive(ulong sender, MessageType type, byte[] payload)
    {
        if (!_running) return;
        if (type == MessageType.DriverAsk && _desk != null) _session.Send(sender, MessageType.Driver, Now!.Encode());
        else if (type == MessageType.Driver && Guest && sender == _session.HostId && DriverNews.TryDecode(payload, out var news)) _told = news;
    }

    void IDriverOutput.Say(string textKey, params object[] args)
    {
        // Where there is a place in the text it comes first.
        if (args.Length > 0 && args[0] is string place) args[0] = NameOf(place);
        _log.Msg($"Driver: {textKey} [{string.Join(", ", args)}]");
        DriverNpc.Find()?.SendTextMessage(GameApi.Green(_texts.Get(Prefix + textKey, args)));
    }

    bool IDriverOutput.TryPay(int dollars)
    {
        if (GameApi.BankBalance < dollars) return false;
        if (dollars > 0) GameApi.PayFromBank(DriverNpc.Look.Name, dollars);
        return true;
    }

    int IDriverOutput.Loaded => _van.Loaded;

    VanArrival IDriverOutput.Arrive(string place) => _van.Arrive(place);

    bool IDriverOutput.Unload() => _van.TryUnload();

    public string Describe()
    {
        if (_desk?.State is not { } s) return "no desk";
        return $"{s.Stage} {s.Place}{(s.Loading ? " to load" : "")}{(s.Stage == VanStage.Driving ? $" until {GameClock.Format(s.Arrive)} on day {GameClock.DayOf(s.Arrive)}" : "")}, paid for day {s.PaidDay}, {(_van.Vehicle == null ? $"{s.Goods.Count} slots noted" : _van.Describe())}";
    }
}
