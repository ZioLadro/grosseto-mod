using GrossetoMod.Core.Driver;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Police;
using Il2CppFishNet;
using Il2CppScheduleOne.Delivery;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.ItemFramework;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.Persistence;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Property;
using Il2CppScheduleOne.Storage;
using Il2CppScheduleOne.Vehicles;
using MelonLoader;
using UnityEngine;
using Flat = System.Numerics.Vector2;

namespace GrossetoMod.Game;

/// <summary>
/// The van of the driver: one of those that the game sells, owned by nobody, so that the game neither saves it nor lets
/// anybody drive it. It stands at the loading docks like the vans of the shops. In Grosseto it is also seen on the road;
/// in Hyland Point it appears in its place, as those do. Everything here on the host, except <see cref="Show"/>.
/// </summary>
internal sealed class TownVan
{
    private const string Model = "veeper";
    private const float Speed = 9f, LookSeconds = 0.15f, Patience = 5f, NearTown = 260f;
    private static readonly Vector3 Nowhere = new(0f, -100f, 0f);
    private static IntPtr _ours;

    private readonly MelonLogger.Instance _log;
    private readonly Dictionary<string, VanRoute> _routes = new();
    private readonly List<Transform> _near = new();
    private LandVehicle? _van;
    private LoadingDock? _dock;
    private VanRoute? _route;
    private Drive? _drive;
    private Leg _leg;
    private string _place = "";
    private Vector3 _pivot;
    private float _clear = float.MaxValue, _nextLook, _nextNear, _held, _ignoreUntil, _steered;

    private enum Leg { Away, Coming, There, Backing, Leaving }

    public TownVan(MelonLogger.Instance log) => _log = log;

    public static bool IsOurs(LandVehicle van) => _ours != IntPtr.Zero && van.Pointer == _ours;

    public LandVehicle? Vehicle => _van != null ? _van : null;
    public int NetworkId => Vehicle is { } van && van.IsSpawned ? van.NetworkObject.ObjectId : -1;
    public bool Seen => _leg != Leg.Away;
    public bool AtDock => _leg == Leg.There && _dock != null;
    private StorageEntity Storage => _van!.Storage;

    public int Loaded => Vehicle == null ? 0 : Storage.ItemCount;

    /// <summary>False until the game can make vehicles.</summary>
    public bool Start(IEnumerable<string> goods)
    {
        if (Vehicle != null) return true;
        if (!NetworkSingleton<VehicleManager>.InstanceExists || !InstanceFinder.IsServer) return false;
        var van = NetworkSingleton<VehicleManager>.Instance.SpawnAndReturnVehicle(Model, Nowhere, Quaternion.identity, false);
        if (van == null) throw new InvalidOperationException($"the game has no {Model}");
        _van = van;
        _ours = van.Pointer;
        (_leg, _drive, _dock, _place) = (Leg.Away, null, null, "");
        Measure();
        Hide();
        var slots = Storage.ItemSlots;
        var at = 0;
        foreach (var text in goods)
            if (at < slots.Count && ItemDeserializer.LoadItem(text) is { } item) slots[at++].SetStoredItem(item, false);
        return true;
    }

    /// <summary>What it carries, one text of the game for each slot in use.</summary>
    public List<string> Goods()
    {
        var goods = new List<string>();
        if (Vehicle == null) return goods;
        foreach (var slot in Storage.ItemSlots)
            if (slot.ItemInstance != null) goods.Add(slot.ItemInstance.GetItemData().GetJson(false));
        return goods;
    }

    /// <summary>Out of the world. The goods must have been noted before.</summary>
    public void Stop()
    {
        if (Vehicle is { } van)
        {
            LeaveDock();
            if (van.IsSpawned) van.DestroyVehicle();
        }
        Forget();
    }

    public void Forget()
    {
        (_van, _dock, _drive, _route, _leg, _place) = (null, null, null, null, Leg.Away, "");
        _ours = IntPtr.Zero;
        _near.Clear();
    }

    private static Property? PropertyOf(string code)
    {
        var all = Property.Properties;
        for (var i = 0; i < all.Count; i++)
            if (all[i] != null && all[i].PropertyCode == code) return all[i];
        return null;
    }

    private static (LoadingDock Dock, int Index)? Free(string place)
    {
        if (PropertyOf(place)?.LoadingDocks is not { } docks) return null;
        for (var i = 0; i < docks.Length; i++)
            if (docks[i] != null && !docks[i].IsInUse) return (docks[i], i);
        return null;
    }

    private static bool Watched(Vector3 at, float within) => GameApi.AnyPlayer(p => Vector3.Distance(p, at) < within);

    private static bool SomebodyInTown => GameApi.AnyPlayer(p => Vector3.Distance(p, TownWorld.Origin) < NearTown + OldTown.Reach);

    /// <summary>On its way to a place of the town: on the road in time, if there is somebody to see it.</summary>
    public void Approach(string place, int minutesLeft)
    {
        if (Vehicle == null || _leg is Leg.Coming or Leg.There && _place == place || !DriverDesk.InTown(place) || !SomebodyInTown) return;
        if (_leg != Leg.Away && minutesLeft > 0) return;
        if (RouteTo(place) is not { } found || Drive.Lasting(found.Route.In, Speed, VanRoads.Wheelbase) < minutesLeft) return;
        if (_leg != Leg.Away) Hide();
        (_dock, _route, _place) = (found.Dock, found.Route, place);
        // Nobody else takes the place meanwhile.
        if (_dock != null) _dock.SetStaticOccupant(_van);
        _drive = new Drive(_route.In, Speed, VanRoads.Wheelbase);
        _leg = Leg.Coming;
        _clear = float.MaxValue;
        Place();
        _van!.SetVisible(true);
    }

    private (LoadingDock? Dock, VanRoute Route)? RouteTo(string place)
    {
        if (place == DriverDesk.Port) return (null, Route(place, () => TownPlan.VanRoads.Past(Ground(DropBox.Port.At))));
        if (Free(place) is not { } free || TownPlan.ForSale.FirstOrDefault(e => e.Deed.Code == place) is not { } estate || free.Index >= estate.Docks.Count) return null;
        var (at, outwards) = (estate.Docks[free.Index], estate.Front.Out);
        return (free.Dock, Route($"{place} {free.Index}", () => TownPlan.VanRoads.ToDock(new Flat(at.X, at.Z), new Flat(outwards.X, outwards.Z))));
    }

    private VanRoute Route(string key, Func<VanRoute> make) => _routes.TryGetValue(key, out var known) ? known : _routes[key] = make();

    /// <summary>See <see cref="IDriverOutput.Arrive"/>.</summary>
    public VanArrival Arrive(string place)
    {
        if (Vehicle == null) return VanArrival.OnTheWay;
        if (_place == place && _leg == Leg.There) return VanArrival.There;
        if (_place == place && _leg == Leg.Coming && !_drive!.Arrived) return VanArrival.OnTheWay;
        if (_leg != Leg.Coming || _place != place)
        {
            // Nobody has seen it coming.
            if (_leg != Leg.Away) Hide();
            if (place != DriverDesk.Port)
            {
                if (Free(place) is not { } free) return VanArrival.NoRoom;
                _dock = free.Dock;
            }
            _place = place;
            _route = DriverDesk.InTown(place) && SomebodyInTown && place == DriverDesk.Port ? RouteTo(place)!.Value.Route : null;
        }
        _leg = Leg.There;
        if (_dock is { } dock)
        {
            dock.SetStaticOccupant(_van);
            _van!.SetVisible(true);
            _van.Park(null, new ParkData { lotGUID = dock.Parking.GUID, spotIndex = 0, alignment = dock.Parking.ParkingSpots[0].Alignment }, true);
        }
        return VanArrival.There;
    }

    /// <summary>It goes, on the road if there is somebody to see it.</summary>
    public void Depart()
    {
        if (Vehicle == null || _leg is not Leg.There) return;
        var dock = _dock;
        LeaveDock();
        if (!DriverDesk.InTown(_place) || !SomebodyInTown)
        {
            Hide();
            return;
        }
        if (_route == null && dock != null)
        {
            var index = PropertyOf(_place)!.LoadingDocks.ToList().FindIndex(d => d.Pointer == dock.Pointer);
            var estate = TownPlan.ForSale.First(e => e.Deed.Code == _place);
            var (at, outwards) = (estate.Docks[index], estate.Front.Out);
            _route = Route($"{_place} {index}", () => TownPlan.VanRoads.ToDock(new Flat(at.X, at.Z), new Flat(outwards.X, outwards.Z)));
        }
        if (_route is not { } route || _place == DriverDesk.Port && _drive == null)
        {
            Hide();
            return;
        }
        (_leg, _drive) = route.Back is { } back
            ? (Leg.Backing, new Drive(back, Speed, VanRoads.Wheelbase, back.Length - VanRoads.Wheelbase, route.To, true))
            : (Leg.Leaving, new Drive(route.Out, Speed, VanRoads.Wheelbase));
        _clear = float.MaxValue;
    }

    /// <summary>Every frame.</summary>
    /// <param name="loading">The workers put goods in the van, instead of taking them out.</param>
    public void Update(bool loading)
    {
        if (Vehicle == null) return;
        if (AtDock) Serve(loading);
        if (_drive == null || _leg is Leg.Away or Leg.There || Time.deltaTime <= 0f) return;
        Look();
        _drive.Advance(Time.deltaTime, _clear);
        Place();
        if (!_drive.Arrived) return;
        if (_leg == Leg.Backing) (_leg, _drive) = (Leg.Leaving, new Drive(_route!.Out, Speed, VanRoads.Wheelbase));
        else if (_leg == Leg.Leaving) Hide();
    }

    /// <summary>
    /// The docks of the game only let the workers take goods out of a van. While this one is being loaded it is the other
    /// way round, with the same routes of the clipboard: the dock as the destination.
    /// </summary>
    private void Serve(bool loading)
    {
        var dock = _dock!;
        if (dock.DynamicOccupant == null || dock.DynamicOccupant.Pointer != _van!.Pointer) return;
        var (used, unused) = loading ? (dock.InputSlots, dock.OutputSlots) : (dock.OutputSlots, dock.InputSlots);
        if (unused.Count > 0) unused.Clear();
        if (used.Count > 0) return;
        foreach (var slot in Storage.ItemSlots) used.Add(slot);
    }

    private void LeaveDock()
    {
        if (_dock == null) return;
        _dock.InputSlots.Clear();
        _dock.OutputSlots.Clear();
        _dock.SetStaticOccupant(null);
        _dock = null;
        if (_van!.isParked) _van.ExitPark_Networked(null, false);
    }

    private void Hide()
    {
        LeaveDock();
        (_leg, _drive, _route, _place) = (Leg.Away, null, null, "");
        _van!.SetVisible(false);
        _van.transform.SetPositionAndRotation(Nowhere, Quaternion.identity);
        Lights(false);
    }

    /// <summary>On every PC: what the game does not send.</summary>
    public static void Show(LandVehicle van, bool seen, bool open)
    {
        if (van.IsVisible != seen) van.SetVisible(seen);
        van.Storage.AccessSettings = open ? StorageEntity.EAccessSettings.Full : StorageEntity.EAccessSettings.Closed;
        if (van.GetComponentInChildren<StorageDoorAnimation>(true) is { } doors && doors.IsOpen != open) doors.OverrideState(open);
    }

    public static LandVehicle? Find(int networkId)
    {
        if (networkId < 0 || !NetworkSingleton<VehicleManager>.InstanceExists) return null;
        var all = NetworkSingleton<VehicleManager>.Instance.AllVehicles;
        for (var i = 0; i < all.Count; i++)
            if (all[i] != null && all[i].IsSpawned && all[i].NetworkObject.ObjectId == networkId) return all[i];
        return null;
    }

    private static Flat Ground(Vector3 at) => new(at.x - TownWorld.Origin.x, at.z - TownWorld.Origin.z);

    /// <summary>The game's cars have the pivot where it suits them.</summary>
    private void Measure()
    {
        var root = _van!.transform;
        Vector3 sum = default;
        float front = float.MinValue, back = float.MaxValue, low = float.MaxValue;
        var wheels = _van.GetComponentsInChildren<Wheel>(true);
        foreach (var wheel in wheels)
        {
            var at = root.InverseTransformPoint(wheel.transform.position);
            sum += at;
            (front, back) = (Math.Max(front, at.z), Math.Min(back, at.z));
            foreach (var part in wheel.GetComponentsInChildren<MeshRenderer>(true)) low = Math.Min(low, root.InverseTransformPoint(part.bounds.min).y);
        }
        if (wheels.Length > 0) sum /= wheels.Length;
        if (low == float.MaxValue) low = 0f;
        _pivot = new Vector3(-sum.x, -low, -sum.z);
        _log.Msg($"Driver: van with {Storage.ItemSlots.Count} slots, {front - back:0.00} m between the axles, pivot {_pivot}");
    }

    private void Place()
    {
        var (middle, degrees) = _drive!.Pose();
        var turn = Quaternion.Euler(0f, degrees, 0f);
        // Half a hand lower outside the walls, and in the yards as high as the docks.
        var ground = Outline.Contains(TownPlan.Map.Outer, middle) ? 0f : -0.05f;
        _van!.transform.SetPositionAndRotation(TownWorld.Origin + new Vector3(middle.X, ground, middle.Y) + turn * _pivot, turn);
        Lights(GameApi.IsDark);
        var steer = Mathf.Clamp(_drive.Steer(), -35f, 35f);
        if (Mathf.Abs(steer - _steered) < 2f) return;
        _steered = steer;
        _van.SetSteeringAngle(steer);
    }

    private void Lights(bool on)
    {
        if (_van!.lights is { } lights && lights != null && lights.HeadlightsOn != on) lights.HeadlightsOn = on;
    }

    /// <summary>Is somebody in the way? Like the police cars, it waits for a player as long as it takes.</summary>
    private void Look()
    {
        if (Time.time < _nextLook) return;
        _nextLook = Time.time + LookSeconds;
        var here = _van!.transform.position;
        if (Time.time >= _nextNear)
        {
            _nextNear = Time.time + 1f;
            _near.Clear();
            if (Time.time >= _ignoreUntil && Watched(here, 110f))
                foreach (var npc in NPCManager.NPCRegistry)
                    if (npc != null && npc.isVisible && !npc.IsInVehicle && !npc.isInBuilding && (npc.transform.position - here).sqrMagnitude < 900f) _near.Add(npc.transform);
        }
        var clear = float.MaxValue;
        var byPlayer = false;
        foreach (var player in Player.PlayerList)
            if (player != null && player.CurrentVehicle == null) byPlayer |= Meets(GameApi.PositionOf(player), 1.6f, ref clear);
        foreach (var npc in _near)
            if (npc != null) Meets(npc.position, 1.5f, ref clear);
        for (var i = 0; i < CarPlan.Most; i++)
            if (Time.time >= _ignoreUntil && TownCars.Find(i) is { } car) Meets(car.transform.position, 2f, ref clear);
        _clear = clear;
        if (clear > 1f || byPlayer) _held = 0f;
        else if ((_held += LookSeconds) > Patience)
        {
            _held = 0f;
            _near.Clear();
            _ignoreUntil = Time.time + 4f;
        }
    }

    private bool Meets(Vector3 who, float aside, ref float clear)
    {
        const float half = 2.8f, look = 16f;
        var at = Ground(who);
        if (Flat.DistanceSquared(at, Ground(_van!.transform.position)) > (look + 4f) * (look + 4f) || who.y > _van.transform.position.y + 3f) return false;
        for (var d = half; d < look; d += 0.8f)
        {
            if (Flat.DistanceSquared(_drive!.Ahead(d), at) > aside * aside) continue;
            var free = Math.Max(0f, d - half - aside);
            if (free >= clear) return false;
            clear = free;
            return true;
        }
        return false;
    }

    public string Describe() => Vehicle == null ? "no van" : $"van {_leg} {_place} at {_van!.transform.position - TownWorld.Origin} {_van.transform.eulerAngles.y:0}° loaded {Loaded} speed {_drive?.Speed:0.0} clear {(_clear > 99f ? "all" : $"{_clear:0.0}")} parked {_van.isParked} visible {_van.IsVisible} physics {_van.IsPhysicallySimulated} dock in {_dock?.InputSlots.Count} out {_dock?.OutputSlots.Count} dynamic {(_dock?.DynamicOccupant != null)}";

    /// <summary>From the van into the crate for the port.</summary>
    public bool TryUnload() => Vehicle == null || DropBox.Port.Fill(Storage);
}
