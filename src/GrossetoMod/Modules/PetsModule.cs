using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Pets;
using GrossetoMod.Game;
using GrossetoMod.UI;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.Property;
using MelonLoader;
using UnityEngine;

namespace GrossetoMod.Modules;

/// <summary>
/// Two cats to adopt, feed and not lose. The host moves them and keeps count of their hunger; the
/// other players see them, and send what they want to do.
/// </summary>
internal sealed class PetsModule : IGameModule, IPetOutput
{
    private const float TickSeconds = 0.5f, NewsSeconds = 0.2f, HomelessSeconds = 10f;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly ModConfig _config;
    private readonly Session _session;
    private readonly PetItems _items;
    private readonly CatScreen _screen;
    private readonly Dictionary<PetKind, (Cat cat, CatBrain? brain, PetPhase phase, string spot)> _cats = new();
    private readonly Dictionary<PetKind, float> _homelessSince = new();
    private readonly MapModule _map;
    private readonly Queue<(PetNotice notice, Pet pet, int limit)> _toRead = new();
    private PetDesk? _desk;
    private PetNews? _news;
    private bool _running, _guest, _playerWasNear, _announced;
    /// <summary>Null right after loading: the first look is not news.</summary>
    private int? _luck;
    private float _quietUntil;
    private const float QuietSeconds = 20f;
    private float _nextTick, _nextNews;

    public PetsModule(MelonLogger.Instance log, Localizer texts, ModConfig config, Session session, ClientsModule clients, MapModule map)
    {
        _log = log;
        _texts = texts;
        _config = config;
        _session = session;
        _map = map;
        _items = new PetItems(log, texts, config.BowlPrice, config.CatFoodPrice, id => Ask(new PetRequest { Act = PetAct.Fill, Target = id }));
        _screen = new CatScreen(log, texts, Ask);
        session.Received += Receive;
        clients.SomeoneArrived += where => Greet(where);
    }

    public ModuleId Id => ModuleId.Pets;

    public void RegisterItems(string moment) => _items.Register(moment);
    public void ForgetPlacedItems() => _items.ForgetPlaced();

    public void OnStart()
    {
        _running = true;
        _guest = GameApi.Role == SessionRole.Client;
        if (!_items.Registered) _items.Register("late, saved bowls may be missing");
        _items.AddToShops();
        if (!_guest) _desk = new PetDesk(PetsSave.State, this, _config.Pets);
        _log.Msg($"Module Pets: started. {(_guest ? "The host keeps the cats" : string.Join("; ", PetsSave.State.Pets.Select(p => $"{p.Kind} {p.Phase} {p.PlaceCode} food {p.Food:0}")))}");
    }

    public void OnUpdate()
    {
        _items.Update(id => PortionsIn(id) / (float)PetDesk.BowlSize, _desk == null ? null : _desk.ForgetBowl);
        _screen.Update();
        if (_toRead.TryPeek(out var news))
            _screen.TryOpenNews(_texts.Get($"pets.{news.notice}.title", news.pet.Name), TextOf(news.notice, news.pet, news.limit), () => _toRead.TryDequeue(out _));
        if (_guest)
        {
            FollowHost();
            return;
        }
        if (_desk == null) return;
        if (Time.unscaledTime >= _nextTick)
        {
            _nextTick = Time.unscaledTime + TickSeconds;
            _desk.Tick(GameApi.Minute, _items.BowlsIn);
            foreach (var pet in PetsSave.State.Pets) Prepare(pet);
            Cheer(_desk.SomebodyHome(Owned) ? _config.CatsSalesPercent : 0);
            Announce();
        }
        foreach (var (kind, (cat, brain, _, _)) in _cats)
        {
            var pet = _desk.Get(kind);
            var followed = pet.FollowId.Length == 0 ? null : GameApi.PlayerWithId(pet.FollowId);
            brain!.Update(pet, HomeOf(pet), followed);
        }
        GreetPlayer();
        if (Time.unscaledTime < _nextNews) return;
        _nextNews = Time.unscaledTime + NewsSeconds;
        if (_session.HasReadyPeers) _session.SendToAll(MessageType.Pets, Snapshot().Encode());
    }

    public void OnStop()
    {
        _running = false;
        _screen.Close();
        foreach (var (cat, _, _, _) in _cats.Values) cat.Destroy();
        _cats.Clear();
        _toRead.Clear();
        _homelessSince.Clear();
        _desk = null;
        _news = null;
        _luck = null;
        Sales.Luck = 0;
        _guest = _playerWasNear = _announced = false;
        _log.Msg("Module Pets: stopped");
    }

    /// <summary>First press: to the first cat not at home yet, with food and a bowl. Otherwise to the first one at home.</summary>
    public void DebugVisit()
    {
        if (_desk == null) return;
        _log.Msg($"Debug: food and bowl given {_items.Give(5, 1)}");
        var pet = PetsSave.State.Pets.OrderBy(p => p.Phase == PetPhase.Home).FirstOrDefault(p => _cats.ContainsKey(p.Kind));
        if (pet == null || !CatPlaces.TryWalkable(_cats[pet.Kind].cat.Transform.position + _cats[pet.Kind].cat.Transform.forward * 1.6f, 2f, out var beside)) return;
        GameApi.TeleportPlayer(CatPlaces.Connected(_cats[pet.Kind].cat.Transform.position, beside) ? beside : _cats[pet.Kind].cat.Transform.position + Vector3.up * 0.1f);
        GameApi.LookAt(_cats[pet.Kind].cat.Transform.position + Vector3.up * 0.25f);
    }

    /// <summary>To a bowl if there is one, otherwise into the first property to place it.</summary>
    public void DebugGoHome()
    {
        var home = GameApi.OwnedPlaces().FirstOrDefault();
        if (home != null && _items.BowlsIn(home.PropertyCode).FirstOrDefault() is { } id && _items.PositionOf(id) is { } bowl)
        {
            var aside = (home.InteriorSpawnPoint.position - bowl) with { y = 0f };
            GameApi.TeleportPlayer(bowl + aside.normalized * 1.3f);
            GameApi.LookAt(bowl);
            _log.Msg($"Debug: on the way to the bowl: {GameApi.InTheWay(bowl + Vector3.up * 0.04f)}");
        }
        else if (home != null && home.InteriorSpawnPoint != null) GameApi.TeleportPlayer(home.InteriorSpawnPoint.position);
    }

    /// <summary>Six hours of hunger at once.</summary>
    public void DebugHunger()
    {
        if (_desk == null) return;
        _desk.Advance(360, _items.BowlsIn);
        var state = string.Join("; ", PetsSave.State.Pets.Select(p => $"{p.Kind} {p.Phase} food {p.Food:0} empty {p.EmptyMinutes}"));
        _log.Msg($"Debug: six hours of hunger. {state}. Bowls {string.Join(", ", PetsSave.State.Bowls.Values)}");
    }

    void IPetOutput.Notice(Pet pet, PetNotice notice)
    {
        _log.Msg($"{pet.Kind}: {notice}");
        // The spot is chosen here, so the message can name it.
        if (notice == PetNotice.RanAway) ChooseSpot(pet);
        var limit = notice switch { PetNotice.Weak => _config.Pets.RunAwayHours, _ => 0 };
        Hear(notice, pet, limit);
        _session.SendToAll(MessageType.PetWarning, new PetWarning { Notice = notice, Pet = pet, Limit = limit }.Encode());
    }

    void IPetOutput.Ate(Pet pet, string bowlId)
    {
        _log.Msg($"{pet.Kind}: ate, food {pet.Food:0}, {_desk?.Portions(bowlId)} portions left");
        if (_cats.TryGetValue(pet.Kind, out var entry) && _items.PositionOf(bowlId) is { } bowl) entry.brain?.EatAt(bowl);
    }

    private void Hear(PetNotice notice, Pet pet, int limit)
    {
        if (notice == PetNotice.RanAway) _toRead.Enqueue((notice, pet, limit));
        else GameApi.Notify(TextOf(notice, pet, limit));
    }

    private string TextOf(PetNotice notice, Pet pet, int limit) => _texts.Get($"pets.{notice}", pet.Name, NameOf(pet.Spot), limit);

    private static string NameOf(string spot) =>
        TownSpots.IsTown(spot) ? "Grosseto, " + TownSpots.NameOf(spot) : CatPlaces.TrySpot(spot, out var place, out _) ? place : "?";

    /// <summary>False also while the town is not built: nobody is there to see the cat.</summary>
    private bool TryPosition(string spot, out Vector3 position)
    {
        if (!TownSpots.IsTown(spot)) return CatPlaces.TrySpot(spot, out _, out position);
        position = _map.Find(TownSpots.NameOf(spot)) ?? default;
        if (position == default) return false;
        CatPlaces.TryWalkable(position, 2f, out position);
        return true;
    }

    /// <summary>To the host, which on the host's own PC is right here.</summary>
    private void Ask(PetRequest request)
    {
        if (!_running) return;
        if (request.UsesFood && !GameApi.TryTakeItem(PetItems.FoodId))
        {
            GameApi.Notify(_texts.Get("pets.noFood"));
            return;
        }
        if (_guest) _session.Send(_session.HostId, MessageType.PetAct, request.Encode());
        else Answered(request, Do(request, GameApi.PlayerId));
    }

    private void Answered(PetRequest request, bool ok)
    {
        if (!ok && request.UsesFood && !_items.GiveFood(1)) _log.Warning("A can of cat food could not be given back: no room");
        var text = request.Act switch
        {
            PetAct.Fill => ok ? "bowl.filled" : "bowl.full",
            PetAct.Feed when !ok => "pets.notHungry",
            _ => ok ? "" : "pets.refused",
        };
        if (text.Length > 0) GameApi.Notify(_texts.Get(text));
    }

    private bool Do(PetRequest request, string playerId)
    {
        if (_desk == null) return false;
        var brain = _cats.TryGetValue(request.Kind, out var entry) ? entry.brain : null;
        switch (request.Act)
        {
            case PetAct.Adopt: return Owned(request.Target) && _desk.Adopt(request.Kind, request.Target, request.Name);
            case PetAct.Settle:
                if (!Owned(request.Target) || !_desk.Settle(request.Kind, request.Target, request.Name)) return false;
                entry.cat?.SetPrompt(PromptOf(_desk.Get(request.Kind)));
                return true;
            case PetAct.Follow: return _desk.Follow(request.Kind, playerId);
            case PetAct.Stay: return _desk.Follow(request.Kind, "");
            case PetAct.Lure: return _desk.Lure(request.Kind, playerId);
            case PetAct.Fill: return _items.PositionOf(request.Target) != null && _desk.Fill(request.Target);
            case PetAct.Pet:
                brain?.Pet();
                return brain != null;
            case PetAct.Feed:
                if (!_desk.Feed(request.Kind)) return false;
                brain?.EatHere();
                return true;
            default: return false;
        }
    }

    /// <summary>The strays are the prize of the last mission. Without the gang nobody keeps them.</summary>
    private bool Locked => GangModule.HasTheCats && (_config.EnabledModules & (ModuleId.Gang | ModuleId.Map)) == (ModuleId.Gang | ModuleId.Map);

    private void Cheer(int luck)
    {
        Sales.Luck = luck;
        if (_luck == luck) return;
        // Right after loading, when the properties may still be on their way, it is not news.
        if (_luck == null) _quietUntil = UnityEngine.Time.time + QuietSeconds;
        else if (UnityEngine.Time.time > _quietUntil) GameApi.Notify(luck > 0 ? _texts.Get("pets.luck.on", luck) : _texts.Get("pets.luck.off"));
        _log.Msg($"Cats: sales are worth {luck}% more");
        _luck = luck;
    }

    /// <summary>Makes the cat in the world match its state.</summary>
    private void Prepare(Pet pet)
    {
        if (pet.Phase == PetPhase.Stray && Locked)
        {
            if (_cats.Remove(pet.Kind, out var hidden)) hidden.cat.Destroy();
            return;
        }
        if (pet.Phase == PetPhase.Home) FindHome(pet);
        else if (TownSpots.IsStale(pet.Phase, pet.Spot, _map.Open)) ChooseSpot(pet);
        var there = _cats.TryGetValue(pet.Kind, out var entry);
        if (there && (!entry.cat.Alive || entry.phase != pet.Phase || entry.spot != pet.Spot))
        {
            // A cat that is adopted or found starts from where it is.
            var from = entry.cat.Alive && pet.Phase == PetPhase.Home ? entry.cat.Transform.position : (Vector3?)null;
            entry.cat.Destroy();
            _cats.Remove(pet.Kind);
            there = false;
            if (from is { } position) Spawn(pet, position);
            return;
        }
        if (there) return;
        if (pet.Phase == PetPhase.Home)
        {
            var home = HomeOf(pet);
            if (home == null) return;
            var (points, _) = CatPlaces.Around(home);
            Spawn(pet, points.Count > 0 ? points[UnityEngine.Random.Range(0, points.Count)] : home.transform.position);
            return;
        }
        if (TryPosition(pet.Spot, out var spot)) Spawn(pet, spot);
    }

    /// <summary>A cat whose home is gone, or cannot be reached with the map off, would starve out of sight.</summary>
    private void FindHome(Pet pet)
    {
        if (HomeOf(pet) != null)
        {
            _homelessSince.Remove(pet.Kind);
            return;
        }
        // Not at once: right after loading, the properties may still be on their way.
        if (!_homelessSince.TryGetValue(pet.Kind, out var since)) _homelessSince[pet.Kind] = since = Time.unscaledTime;
        if (Time.unscaledTime - since < HomelessSeconds || GameApi.OwnedPlaces().FirstOrDefault() is not { } place) return;
        _log.Warning($"{pet.Kind}: {pet.PlaceCode} is not there, moved to {place.PropertyCode}");
        if (_desk!.Settle(pet.Kind, place.PropertyCode, pet.Name)) GameApi.Notify(_texts.Get("pets.moved", pet.Name, place.PropertyName));
    }

    private void Spawn(Pet pet, Vector3 position)
    {
        var cat = NewCat(pet, position, UnityEngine.Random.Range(0f, 360f));
        _cats[pet.Kind] = (cat, new CatBrain(_log, cat, pet.Phase == PetPhase.Home), pet.Phase, pet.Spot);
        _log.Msg($"{pet.Kind}: {pet.Phase} at {position}");
    }

    private Cat NewCat(Pet pet, Vector3 position, float yaw)
    {
        var kind = pet.Kind;
        return new Cat(kind, position, yaw, PromptOf(pet), () => Open(kind));
    }

    private string PromptOf(Pet pet) => pet.Name.Length > 0 ? pet.Name : _texts.Get("pets.breed." + pet.Kind);

    /// <summary>In the old town. Without it, strays live in the first district and runaways hide downtown.</summary>
    private void ChooseSpot(Pet pet)
    {
        if (_map.Open)
        {
            pet.Spot = TownSpots.Choose(pet.Kind, pet.Phase, n => UnityEngine.Random.Range(0, n));
            return;
        }
        var spots = CatPlaces.Spots(pet.Phase == PetPhase.Stray ? EMapRegion.Northtown : EMapRegion.Downtown);
        if (spots.Count == 0)
        {
            _log.Warning($"{pet.Kind}: no place to wait");
            return;
        }
        pet.Spot = pet.Phase == PetPhase.Stray ? spots[(int)pet.Kind % spots.Count] : spots[UnityEngine.Random.Range(0, spots.Count)];
    }

    private void Open(PetKind kind)
    {
        if (PetOf(kind) is not { } pet) return;
        var places = GameApi.OwnedPlaces().Select(p => new Place(p.PropertyCode, p.PropertyName)).ToList();
        _screen.OpenCat(pet, pet.FollowId.Length > 0 && pet.FollowId == GameApi.PlayerId, GameApi.CountItem(PetItems.FoodId), places, _config.CatsSalesPercent);
    }

    private Pet? PetOf(PetKind kind) => _desk?.Get(kind) ?? _news?.Pets.FirstOrDefault(v => v.Pet.Kind == kind)?.Pet;

    private int PortionsIn(string bowlId) =>
        _desk?.Portions(bowlId) ?? (_news != null && _news.Bowls.TryGetValue(bowlId, out var portions) ? portions : 0);

    private static bool Owned(string code) => GameApi.OwnedPlaces().Any(p => p.PropertyCode == code);

    private static Property? HomeOf(Pet pet) => GameApi.OwnedPlaces().FirstOrDefault(p => p.PropertyCode == pet.PlaceCode);

    /// <summary>Once per session, while there is a cat to adopt.</summary>
    private void Announce()
    {
        if (_announced || Locked) return;
        _announced = true;
        foreach (var stray in PetsSave.State.Pets.Where(p => p.Phase == PetPhase.Stray && p.Spot.Length > 0)) GameApi.Notify(_texts.Get("pets.straySeen", _texts.Get("pets.breed." + stray.Kind), NameOf(stray.Spot)));
    }

    private void GreetPlayer()
    {
        if (!_cats.TryGetValue(PetKind.Siamese, out var siamese) || siamese.phase != PetPhase.Home) return;
        var distance = Vector3.Distance(siamese.cat.Transform.position, GameApi.PlayerPosition);
        if (distance < 7f && !_playerWasNear) siamese.brain!.Greet();
        // Two limits, or it would greet again at every step.
        if (distance is < 7f or > 18f) _playerWasNear = distance < 7f;
    }

    private void Greet(Vector3 where)
    {
        if (_cats.TryGetValue(PetKind.Siamese, out var siamese) && siamese.phase == PetPhase.Home
            && Vector3.Distance(siamese.cat.Transform.position, where) < 25f) siamese.brain?.Greet();
    }

    private PetNews Snapshot() => new()
    {
        Bowls = PetsSave.State.Bowls,
        Luck = Sales.Luck,
        Pets = _cats.Select(c => new PetView
        {
            Pet = _desk!.Get(c.Key),
            X = c.Value.cat.Transform.position.x,
            Y = c.Value.cat.Transform.position.y,
            Z = c.Value.cat.Transform.position.z,
            Yaw = c.Value.cat.Transform.eulerAngles.y,
            Pose = c.Value.cat.Pose,
            Meows = c.Value.cat.Meows,
        }).ToList(),
    };

    private void Receive(ulong sender, MessageType type, byte[] payload)
    {
        if (!_running) return;
        if (!_guest)
        {
            if (type != MessageType.PetAct || !PetRequest.TryDecode(payload, out var asked)) return;
            asked.Ok = Do(asked, sender.ToString());
            _session.Send(sender, MessageType.PetAct, asked.Encode());
        }
        else if (sender != _session.HostId) return;
        else if (type == MessageType.Pets && PetNews.TryDecode(payload, out var news)) TakeNews(news);
        else if (type == MessageType.PetWarning && PetWarning.TryDecode(payload, out var warning)) Hear(warning.Notice, warning.Pet, warning.Limit);
        else if (type == MessageType.PetAct && PetRequest.TryDecode(payload, out var answer) && answer.Ok is { } ok) Answered(answer, ok);
    }

    private void TakeNews(PetNews news)
    {
        foreach (var view in news.Pets)
        {
            var before = _news?.Pets.FirstOrDefault(v => v.Pet.Kind == view.Pet.Kind);
            if (before != null && view.Meows > before.Meows && _cats.TryGetValue(view.Pet.Kind, out var entry)) entry.cat.Meow();
        }
        _news = news;
        Cheer(news.Luck);
    }

    private void FollowHost()
    {
        if (_news == null) return;
        foreach (var kind in _cats.Keys.Where(k => !_cats[k].cat.Alive || _news.Pets.All(v => v.Pet.Kind != k)).ToList())
        {
            _cats[kind].cat.Destroy();
            _cats.Remove(kind);
        }
        foreach (var view in _news.Pets)
        {
            var position = new Vector3(view.X, view.Y, view.Z);
            if (!_cats.TryGetValue(view.Pet.Kind, out var entry))
                _cats[view.Pet.Kind] = entry = (NewCat(view.Pet, position, view.Yaw), null, view.Pet.Phase, view.Pet.Name);
            if (entry.spot != view.Pet.Name)
            {
                entry.cat.SetPrompt(PromptOf(view.Pet));
                _cats[view.Pet.Kind] = entry with { spot = view.Pet.Name };
            }
            var body = entry.cat.Transform;
            var blend = Vector3.Distance(body.position, position) > 5f ? 1f : 1f - Mathf.Exp(-8f * Time.deltaTime);
            body.position = Vector3.Lerp(body.position, position, blend);
            body.rotation = Quaternion.Slerp(body.rotation, Quaternion.Euler(0f, view.Yaw, 0f), blend);
            entry.cat.Animate(view.Pose);
        }
    }
}
