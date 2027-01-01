using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Debugging;
using GrossetoMod.Game;
using GrossetoMod.UI;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>The historic centre of Grosseto. Piazza Dante, the streets around it and the Medicean walls.</summary>
internal sealed class MapModule : IGameModule
{
    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly TownWorld _town;
    private readonly TownTravel _travel = new();
    private readonly FrameMeter _meter;
    private readonly List<EstateDesk> _estates;
    private readonly PhoneMap _phone;
    private readonly CornerMap _corner;
    private readonly TownLitter _litter;
    private int _tour;
    private bool _running;
    private float _nextLook;

    public MapModule(MelonLogger.Instance log, Localizer texts, ModConfig config, Session session, byte[] adverts)
    {
        _log = log;
        _texts = texts;
        _town = new TownWorld(log, adverts, config.GullFlocks);
        _litter = new TownLitter(log, config.LitterMost);
        _estates = TownPlan.ForSale.Select(plan => new EstateDesk(log, texts, plan, config.PriceOf(plan.Deed.Code), config.CapacityOf(plan.Deed.Trade), plan is Flat && config.FlatGift, () => plan.Deed.Trade == Trade.None || BusinessesOpen(), session, config.RenovationPercent, () => RenovationOpen(), _town.Paint)).ToList();
        _phone = new PhoneMap(log, texts, () => _estates.Select(e => (e.Marker, e.Place)), shop => ShopOpen(shop), () => StationOpen(), () => Potential());
        _corner = new CornerMap(log, texts, config, () => _estates.Select(e => (e.Marker, e.Place)), shop => ShopOpen(shop), () => StationOpen(), () => BusinessesOpen());
        _meter = new FrameMeter(log, _town.Show);
    }

    public ModuleId Id => ModuleId.Map;

    /// <summary>Whether a shop has a place on the maps.</summary>
    public Func<string, bool> ShopOpen { get; set; } = _ => false;

    /// <summary>Who could become a customer.</summary>
    public Func<IEnumerable<ClientNpc>> Potential { get; set; } = Enumerable.Empty<ClientNpc>;

    /// <summary>Whether the businesses are for sale.</summary>
    public Func<bool> BusinessesOpen { get; set; } = () => false;

    /// <summary>Whether the rooms can be done again.</summary>
    public Func<bool> RenovationOpen { get; set; } = () => false;

    /// <summary>Whether the police station has a place on the phone's map.</summary>
    public Func<bool> StationOpen { get; set; } = () => false;

    /// <summary>The bus runs, even if nobody has taken it yet.</summary>
    public bool Open => _running;

    /// <summary>What the town is made of. Null until it is there.</summary>
    public (Transform Root, IReadOnlyList<TownWorld.Movable> Movables)? Streets => _running && _town.Root is { } root ? (root, _town.Movables) : null;

    /// <summary>One of the known places of the town. Null until the town is there.</summary>
    public Vector3? Find(string place)
    {
        if (!_town.Built) return null;
        foreach (var (name, at, _) in _town.Places)
            if (name == place) return TownWorld.ToWorld(at);
        return null;
    }

    public void OnStart()
    {
        _travel.AddStop(TownTravel.HylandStop, new Vector3(1.3f, 2.8f, 0.3f), _texts.Get("map.go"), GoToTown);
        foreach (var estate in _estates) estate.Start();
        _phone.Prepare(TownPlan.Layout);
        _corner.Prepare();
        _litter.Start();
        _running = true;
        _log.Msg("Module Map: started");
    }

    private readonly RoofFall _fall = new();
    private float _lookAt;

    public void OnUpdate()
    {
        _travel.Update();
        _phone.Update();
        _corner.Update();
        _meter.Update();
        _litter.Update();
        foreach (var estate in _estates) estate.Update();
        TownAtm.Show(BusinessesOpen());
        if (!_town.Built && (_estates.Any(e => e.NeedsTown) || SomebodyIsThere())) BuildTown();
        if (!_town.Built) return;
        var player = GameApi.PlayerPosition;
        _town.Update(player, GameApi.IsDark);
        if (Time.unscaledTime >= _lookAt && TownWorld.IsInside(player))
        {
            _lookAt = Time.unscaledTime + 0.25f;
            if (_fall.Update(_town.OnRoof(player), player.y < TownWorld.Origin.y + 0.5f, () => TownWorld.HasWayOut(player), Time.unscaledTime))
            {
                GameApi.TeleportPlayer(TownWorld.NearestLadder(player));
                GameApi.Notify(_texts.Get("map.fall"));
            }
        }
        // Nobody should get out of the town, but falling forever would ruin a game.
        if (TownWorld.IsInside(player) && player.y < TownWorld.Origin.y - 4f) GameApi.TeleportPlayer(TownWorld.ToWorld(PiazzaDante.Arrival));
    }

    public void OnStop()
    {
        _running = false;
        _litter.Stop();
        if (GameApi.InGame && TownWorld.IsInside(GameApi.PlayerPosition)) GameApi.TeleportPlayer(TownTravel.HylandArrival);
        foreach (var estate in _estates) estate.Stop();
        _phone.Discard();
        _corner.Discard();
        _travel.Discard();
        CurfewBoards.Remove();
        _town.Discard();
        _log.Msg("Module Map: stopped");
    }

    /// <summary>
    /// The world is there, the save is about to fill it. The clients live in the town and the game sends them around
    /// also when nobody looks, so ground, houses and meeting places are there from the start; what is only seen is not.
    /// </summary>
    public void PrepareWorld()
    {
        foreach (var estate in _estates) estate.CreateProperty();
        try
        {
            _town.LayGround();
            TownPeople.Create(_log, _texts);
            TownOfficers.Prepare(_log, _texts);
        }
        catch (Exception e)
        {
            _log.Error($"The town has no ground, its clients cannot move: {e}");
        }
        try
        {
            HomeDoors.Prepare(_log, _texts);
        }
        catch (Exception e)
        {
            _log.Error($"No client can come home: {e}");
        }
        try
        {
            TownDrops.Prepare(_log, _texts);
        }
        catch (Exception e)
        {
            _log.Error($"The town has no dead drops: {e}");
        }
        try
        {
            TownAtm.Prepare(_log);
        }
        catch (Exception e)
        {
            _log.Error($"The town has no cash machine: {e}");
        }
        try
        {
            TownWalls.Prepare(_log);
        }
        catch (Exception e)
        {
            _log.Error($"The town has no walls to paint: {e}");
        }
        try
        {
            TownRecyclers.Prepare(_log);
        }
        catch (Exception e)
        {
            _log.Error($"The town has no recyclers: {e}");
        }
    }

    /// <summary>The world is gone.</summary>
    public void ForgetWorld()
    {
        _town.ForgetGround();
        TownPeople.Forget();
        HomeDoors.Forget();
        TownOfficers.Forget();
        TownDrops.Forget();
        TownAtm.Forget();
        TownWalls.Forget();
        TownRecyclers.Forget();
    }

    /// <summary>There and back, from anywhere.</summary>
    public void DebugTravel()
    {
        // A stopped module would never lift the black screen.
        if (!_running) return;
        if (TownWorld.IsInside(GameApi.PlayerPosition)) GoHome();
        else GoToTown();
    }

    /// <summary>From one known spot to the next.</summary>
    public void DebugTour()
    {
        if (!_town.Built) return;
        if (_tour == 0) _town.CheckPaths();
        var place = _town.Places[_tour++ % _town.Places.Count];
        _log.Msg($"Tour: {place.Name}");
        _travel.Go(TownWorld.ToWorld(place.At), place.Degrees, () => { });
    }

    public void DebugGo(string place)
    {
        if (!_running) return;
        var (_, at, degrees) = TownPlan.Map.Places.First(p => p.Name == place);
        _travel.Go(TownWorld.ToWorld(at), degrees, BuildTown);
    }

    public void DebugMeasure() => _meter.Start();

    /// <summary>The host moves the cats, so it needs the town as soon as another player goes there.</summary>
    private bool SomebodyIsThere()
    {
        if (GameApi.Role != SessionRole.Host || Time.unscaledTime < _nextLook) return false;
        _nextLook = Time.unscaledTime + 1f;
        return GameApi.AnyPlayer(TownWorld.IsInside);
    }

    private void GoToTown() => _travel.Go(TownWorld.ToWorld(PiazzaDante.Arrival), PiazzaDante.ArrivalDegrees, BuildTown);

    private void BuildTown()
    {
        if (_town.Built) return;
        _town.Build();
        _travel.AddStop(TownWorld.ToWorld(PiazzaDante.BusStop), new Vector3(0.8f, 2.8f, 0.8f), _texts.Get("map.back"), GoHome);
        CurfewBoards.Create(_log);
    }

    private void GoHome() => _travel.Go(TownTravel.HylandArrival, 0f, () => { });
}
