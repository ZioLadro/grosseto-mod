using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Police;
using GrossetoMod.Core.Sting;
using GrossetoMod.Game;
using GrossetoMod.UI;
using Il2CppScheduleOne.Property;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>
/// Messages from numbers never seen before, some of them from the police, and the raid on whoever falls for it.
/// The host decides and seizes; the other players hear the sirens and read the report.
/// </summary>
internal sealed class StingModule : IGameModule, IStingOutput
{
    private const float TickSeconds = 0.5f;
    /// <summary>Containers close on every PC a moment before the seizure.</summary>
    private const float ClosingSeconds = 1.5f;
    private const float StaySeconds = 12f;
    private const float OutboxSeconds = 1.5f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly ModConfig _config;
    private readonly Session _session;
    private readonly ClientsModule _clients;
    private readonly System.Random _random = new();
    private readonly PhoneBook _phone;
    private readonly Queue<(int line, string label)> _replies = new();
    /// <summary>Written but not sent: the others must hear first which number it comes from.</summary>
    private readonly Queue<(float at, Action send)> _outbox = new();
    private readonly Queue<RaidNews> _news = new();
    private readonly RaidReportScreen _screen;
    private readonly RaidCrew _crew;
    private readonly Siren _siren;
    private StingDesk? _desk;
    private RaidReport? _guestReport;
    private bool _guest;
    private bool _warned, _closing, _flashing;
    private RaidClock _clock = new(0f, 0f);
    private float _leaveAt, _seizeAt, _sirenEnds, _nextTick;

    public StingModule(MelonLogger.Instance log, Localizer texts, ModConfig config, Session session, ClientsModule clients, PhoneBook phone)
    {
        _log = log;
        _texts = texts;
        _config = config;
        _session = session;
        _clients = clients;
        _phone = phone;
        _screen = new RaidReportScreen(log, texts);
        _crew = new RaidCrew(log);
        _siren = new Siren(log);
        SpareNpc.DisplayName = texts.Get("sting.name");
        SpareNpc.ReplyChosen += (line, label) => { if (_desk != null) _replies.Enqueue((line, label)); };
        session.Received += (sender, type, payload) =>
        {
            if (_guest && type == MessageType.Raid && sender == session.HostId && RaidNews.TryDecode(payload, out var news)) _news.Enqueue(news);
        };
    }

    public ModuleId Id => ModuleId.PoliceSting;

    /// <summary>On the host, while the module runs.</summary>
    public StingDesk? Desk => _desk;

    /// <summary>The police have just been in this place. Host only.</summary>
    public event Action<string>? Raided;

    public void OnStart()
    {
        _guest = GameApi.Role == SessionRole.Client;
        if (_guest)
        {
            _log.Msg("Module PoliceSting: started, the host decides the raids");
            return;
        }
        var state = StingSave.State;
        _desk = new StingDesk(state, this, _config.Sting, _random.Next)
        {
            Friends = () => ClientBook.Profiles.Count(p => HomeVisits.Comes(ClientsSave.State, p.Id)),
            IsSaved = _phone.IsSaved,
            TakenNumbers = ClientBook.Profiles.Select(p => p.Number).ToList(),
        };
        _clients.Divert = _desk.Divert;
        _log.Msg($"Module PoliceSting: started. {(state.Raid is { } raid ? $"Raid on {raid.PlaceCode} at {GameClock.Format(raid.Minute)}" : "No raid planned")}, "
            + $"contact {(state.Contact == null ? "none" : "open")}, first day {state.FirstMinute / GameClock.Day}");
    }

    public void OnUpdate()
    {
        _screen.Update();
        _siren.Update();
        if (_sirenEnds > 0f && Time.time >= _sirenEnds)
        {
            _sirenEnds = 0f;
            _siren.Stop();
        }
        if (_guest)
        {
            while (_news.TryDequeue(out var news)) Hear(news);
            if (_guestReport is { } heard) _screen.TryOpen(heard, () => _guestReport = null);
            return;
        }
        if (_desk == null) return;
        while (_outbox.TryPeek(out var letter) && Time.time >= letter.at) _outbox.Dequeue().send();
        while (_replies.TryDequeue(out var reply))
        {
            // A button left in the conversation of an older number.
            if (StingSave.State.Contact?.Line != reply.line) continue;
            _log.Msg($"Reply to the unknown number: {reply.label}");
            _desk.Choose(reply.label, ClientsModule.Look());
        }
        _crew.Update();
        if (_leaveAt > 0f && Time.time >= _leaveAt)
        {
            _leaveAt = 0f;
            _crew.Dismiss();
        }
        RunRaid();
        if (Time.unscaledTime < _nextTick) return;
        _nextTick = Time.unscaledTime + TickSeconds;
        _desk.Tick(GameApi.Minute);
        if (_leaveAt == 0f && StingSave.State.Report is { } report) _screen.TryOpen(report, _desk.ReportRead);
    }

    public void OnStop()
    {
        _clients.Divert = null;
        _screen.Close();
        _siren.Stop();
        // The officers are gone with the save, unless only the module is being switched off.
        Hush();
        if (GameApi.InGame) _crew.Finish();
        else _crew.Forget();
        _replies.Clear();
        _outbox.Clear();
        _news.Clear();
        _guestReport = null;
        _desk = null;
        _guest = _warned = _closing = false;
        _leaveAt = _sirenEnds = 0f;
        _log.Msg("Module PoliceSting: stopped");
    }

    /// <summary>First press: a trap message. Then, once accepted: the raid starts.</summary>
    public void DebugTrap()
    {
        if (_desk == null) return;
        if (StingSave.State.Raid is { } raid)
        {
            _desk.ForceRaid(new Place(raid.PlaceCode, raid.PlaceName), GameApi.Minute);
            return;
        }
        var order = _clients.DebugDraft();
        var sent = order != null && _desk.ForceTrap(order, GameApi.Minute);
        GameApi.Notify(_texts.Get(sent ? "sting.forced" : "sting.cannot"));
    }

    /// <summary>10 doses and $500 in a container of the nearest property.</summary>
    public void DebugStock()
    {
        var product = GameApi.ProductsOnSale().FirstOrDefault();
        var done = _desk != null && product.Id != null && NearestPlace() is { } place && Evidence.Stock(place, product.Id, 10, 500);
        GameApi.Notify(_texts.Get(done ? "raid.stocked" : "raid.noRoom"));
    }

    private static Property? NearestPlace() =>
        GameApi.OwnedPlaces().OrderBy(p => Vector3.Distance(p.transform.position, GameApi.PlayerPosition)).FirstOrDefault();

    /// <summary>A raid on the nearest property, without a message.</summary>
    public void DebugRaid()
    {
        if (_desk == null) return;
        if (NearestPlace() is { } nearest) _desk.ForceRaid(new Place(nearest.PropertyCode, nearest.PropertyName), GameApi.Minute);
    }

    private void RunRaid()
    {
        if (_leaveAt > 0f || GameApi.PlayerIncapacitated && !_warned || !_desk!.RaidDue(GameApi.Minute)) return;
        var raid = StingSave.State.Raid!;
        var property = FindPlace(raid.PlaceCode);
        if (property == null)
        {
            _log.Warning($"Raid cancelled: {raid.PlaceCode} is not the player's");
            _desk.CancelRaid();
            _warned = _closing = false;
            return;
        }
        if (!_warned)
        {
            // Not saved: a game closed from here to the seizure starts the raid again from the sirens.
            _warned = true;
            _crew.Send(property);
            _clock = new RaidClock(Time.time, _config.RaidWarningSeconds, _crew.FromTown ? _config.RaidLongestSeconds : null);
            _log.Msg($"Raid on {raid.PlaceCode}: sirens. {Evidence.Describe(property)}");
            Announce(new RaidNews { Step = RaidStep.Warning, PlaceCode = raid.PlaceCode, PlaceName = raid.PlaceName, Seconds = _clock.Expected(_crew.Trip), ByCar = _crew.ByCar });
        }
        if (!_closing && _clock.Due(Time.time + ClosingSeconds, _crew.AtDoor))
        {
            _closing = true;
            _seizeAt = Time.time + ClosingSeconds;
            Announce(new RaidNews { Step = RaidStep.Seizing, PlaceCode = raid.PlaceCode, PlaceName = raid.PlaceName });
        }
        if (!_closing || Time.time < _seizeAt || Evidence.SaveInProgress) return;

        Evidence.CloseContainer();
        _warned = _closing = false;
        _leaveAt = Time.time + StaySeconds;
        // From here to RaidDone nothing may wait: goods and state change in the same frame.
        var cash = 0;
        var goods = new List<LostGoods>();
        try
        {
            (cash, goods) = Evidence.Seize(property, _config.RaidCashShare, _config.RaidGoodsShare);
        }
        catch (Exception e)
        {
            _log.Error($"The seizure stopped halfway: {e}");
        }
        var report = _desk.RaidDone(cash, goods, GameApi.Minute);
        Raided?.Invoke(raid.PlaceCode);
        _log.Msg($"Raid on {raid.PlaceCode}: took ${cash} and {string.Join(", ", report.Goods.Select(g => $"{g.Units} x {g.Name}"))}. Left: {Evidence.Describe(property)}");
        _log.Msg($"Officers: {_crew.Describe()}");
        Hush();
        Tell(new RaidNews { Step = RaidStep.Report, PlaceCode = raid.PlaceCode, PlaceName = raid.PlaceName, Report = report });
    }

    /// <summary>To everybody, this PC included.</summary>
    private void Announce(RaidNews news)
    {
        Hear(news);
        Tell(news);
    }

    private void Tell(RaidNews news) => _session.SendToAll(MessageType.Raid, news.Encode());

    private void Hear(RaidNews news)
    {
        switch (news.Step)
        {
            case RaidStep.Warning:
                GameApi.Notify(_texts.Get("raid.warning", news.PlaceName, news.Seconds));
                if (FindPlace(news.PlaceCode) is { } place)
                {
                    // The car has its own, and really comes closer.
                    _flashing = news.ByCar && TownCars.Flash(true);
                    if (!_flashing) _siren.Start(place.SpawnPoint != null ? place.SpawnPoint.position : place.transform.position, news.Seconds);
                    _sirenEnds = Time.time + news.Seconds + 4f;
                }
                break;
            case RaidStep.Seizing:
                Evidence.CloseContainer();
                break;
            case RaidStep.Report:
                Hush();
                _guestReport = news.Report;
                break;
        }
    }

    private void Hush()
    {
        if (_flashing) TownCars.Flash(false);
        _flashing = false;
    }

    void IStingOutput.NewNumber(int line) => _phone.Refresh();

    string IStingOutput.Say(int line, IReadOnlyList<Line> lines, IReadOnlyList<Choice> choices)
    {
        var text = string.Join(" ", lines.Select(l => _texts.Get(l.Key, l.Args.Select(Named).ToArray())));
        if (_session.HasReadyPeers || _outbox.Count > 0) _outbox.Enqueue((Time.time + OutboxSeconds, () => Send(line, text, choices)));
        else Send(line, text, choices);
        return text;
    }

    private void Send(int line, string text, IReadOnlyList<Choice> choices)
    {
        if (SpareNpc.Find(line) is not { } npc)
        {
            _log.Warning($"Spare number {line} is not in this save");
            return;
        }
        var replies = choices.Select(c => npc.Reply(c.Label, c.TextKey.Length > 0 ? _texts.Get(c.TextKey) : c.Text)).ToArray();
        npc.SendTextMessage(GameApi.Green(text), replies.Length > 0 ? replies : null);
        // The log must not give the police away to a player who reads it.
        _log.Msg("The unknown number wrote");
    }

    void IStingOutput.ClearChoices(int line) => SpareNpc.Find(line)?.ToS1().MSGConversation?.ClearResponses(true);

    void IStingOutput.Reported(string clientId, bool police)
    {
        if (police) S1API.Leveling.LevelManager.AddXP(_config.ReportReward);
        else ClientNpc.Find(clientId)?.Relationship.Add(-0.3f);
        GameApi.Notify(police ? _texts.Get("sting.reportedPolice", _config.ReportReward) : _texts.Get("sting.reportedClient"));
    }

    bool IStingOutput.Book(Order order, Place place) => _clients.Book(order, place);

    private static object Named(object arg) => arg is string { Length: > 1 } text && text[0] == '@' ? ClientBook.Of(text[1..]).Number : arg;

    private static Property? FindPlace(string code) => GameApi.OwnedPlaces().FirstOrDefault(p => p.PropertyCode == code);
}
