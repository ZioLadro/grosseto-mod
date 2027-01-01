using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Police;
using GrossetoMod.Core.Sting;
using GrossetoMod.Game;
using GrossetoMod.UI;
using Il2CppScheduleOne.Law;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Property;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>
/// The raids: sirens, officers at the door, seizure, arrest of whoever is there, report. The host decides and seizes; the
/// other players hear the sirens and read the report.
/// </summary>
internal sealed class StingModule : IGameModule
{
    private const float TickSeconds = 0.5f;
    /// <summary>Containers close on every PC a moment before the seizure.</summary>
    private const float ClosingSeconds = 1.5f;
    private const float StaySeconds = 12f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly ModConfig _config;
    private readonly Session _session;
    private readonly Queue<RaidNews> _news = new();
    private readonly RaidReportScreen _screen;
    private readonly RaidCrew _crew;
    private Cornered? _cornered;
    private float _corneredFrom;
    private readonly Siren _siren;
    private StingDesk? _desk;
    private RaidReport? _guestReport;
    private bool _guest;
    private bool _warned, _closing, _flashing;
    private RaidClock _clock = new(0f, 0f);
    private float _leaveAt, _seizeAt, _sirenEnds, _nextTick;

    public StingModule(MelonLogger.Instance log, Localizer texts, ModConfig config, Session session)
    {
        _log = log;
        _texts = texts;
        _config = config;
        _session = session;
        _screen = new RaidReportScreen(log, texts);
        _crew = new RaidCrew(log);
        _siren = new Siren(log);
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
        _desk = new StingDesk(state, _config.DaysBetweenRaids);
        _log.Msg($"Module PoliceSting: started. {(state.Raid is { } raid ? $"Raid on {raid.PlaceCode} at {GameClock.Format(raid.Minute)}" : "No raid planned")}");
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
        // The pursuit begins on the host and takes a moment to get here.
        if (_cornered != null && Time.time > _corneredFrom && !_cornered.Update()) _cornered = null;
        if (_guest)
        {
            while (_news.TryDequeue(out var news)) Hear(news);
            if (!Hunted && _guestReport is { } heard) _screen.TryOpen(heard, () => _guestReport = null);
            return;
        }
        if (_desk == null) return;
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
        if (_leaveAt == 0f && !Hunted && StingSave.State.Report is { } report) _screen.TryOpen(report, _desk.ReportRead);
    }

    /// <summary>No report to read while running away.</summary>
    private static bool Hunted => Player.Local.CrimeData.CurrentPursuitLevel != EPursuitLevel.None || Player.Local.CrimeData.BodySearchPending;

    public void OnStop()
    {
        _screen.Close();
        _siren.Stop();
        // The officers are gone with the save, unless only the module is being switched off.
        Hush();
        if (GameApi.InGame) _crew.Finish();
        else _crew.Forget();
        _news.Clear();
        _guestReport = null;
        _cornered = null;
        _desk = null;
        _guest = _warned = _closing = false;
        _leaveAt = _sirenEnds = 0f;
        _log.Msg("Module PoliceSting: stopped");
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
        var found = cash > 0 || report.Goods.Count > 0;
        var caught = _crew.Arrest(property, found);
        if (caught > 0) _log.Msg($"Raid: {caught} players at the place, {(found ? "to be arrested" : "to be searched")}");
        Hush();
        var last = new RaidNews { Step = RaidStep.Report, PlaceCode = raid.PlaceCode, PlaceName = raid.PlaceName, Report = report };
        Accuse(last);
        Tell(last);
    }

    /// <summary>What the player of this PC will have to pay for if caught: the game keeps the crimes on the PC of who did them.</summary>
    private void Accuse(RaidNews news)
    {
        var units = news.Report!.Goods.Sum(g => g.Units);
        if (units == 0 && news.Report.Cash == 0 || FindPlace(news.PlaceCode) is not { } place || !RaidCrew.IsAt(place, Player.Local)) return;
        Player.Local.CrimeData.AddCrime(new DrugTrafficking());
        if (units > 0) Player.Local.CrimeData.AddCrime(new PossessingControlledSubstances(), units);
        (_cornered, _corneredFrom) = (new Cornered(place), Time.time + 2f);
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
                Accuse(news);
                _guestReport = news.Report;
                break;
        }
    }

    private void Hush()
    {
        if (_flashing) TownCars.Flash(false);
        _flashing = false;
    }

    private static Property? FindPlace(string code) => GameApi.OwnedPlaces().FirstOrDefault(p => p.PropertyCode == code);
}
