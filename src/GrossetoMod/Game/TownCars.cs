using GrossetoMod.Core.Map;
using GrossetoMod.Core.Police;
using HarmonyLib;
using Il2CppFishNet;
using Il2CppFishNet.Managing.Object;
using Il2CppFishNet.Object;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Lighting;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Police;
using Il2CppScheduleOne.Vehicles;
using MelonLoader;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;
using Flat = System.Numerics.Vector2;

namespace GrossetoMod.Game;

/// <summary>
/// The cars of the station of Grosseto, copied from those of Hyland Point. The roads the game knows are all in Hyland
/// Point, so the host moves them along lines of ours. A driver who sees a wanted player stops, gets out and goes on
/// foot: from there on everything is the game's. Not owned by a player, so the game does not save them.
/// </summary>
internal sealed class TownCars
{
    private const string NameStart = "GrossetoMod_PoliceCar";
    private const float PatrolSpeed = 9f, RaidSpeed = 11f;
    private const float SettleSeconds = 5f, LookSeconds = 0.15f, NearSeconds = 1f, BoardSeconds = 12f, CalmSeconds = 4f;
    /// <summary>Further than this from everybody a car can appear in the yard or leave it.</summary>
    private const float SeenWithin = 110f;
    /// <summary>Somebody who stands in the road and is not a player holds a car up for this long.</summary>
    private const float Patience = 5f;

    private static readonly List<NetworkObject> Models = new();
    private static readonly LandVehicle?[] Known = new LandVehicle?[CarPlan.Most];
    private static TownCars? _current;
    private static float _nextFind;

    private readonly MelonLogger.Instance _log;
    private readonly List<Car> _cars = new();
    private float _ready;

    private enum Stage { Parked, Boarding, Leaving, Patrol, Entering, Stopping, Chasing, ToRaid, AtRaid, FromRaid }

    private sealed class Car(LandVehicle vehicle, int index)
    {
        public readonly LandVehicle Vehicle = vehicle;
        public readonly int Index = index;
        public PoliceOfficer? Driver;
        public Stage Stage, Before;
        public Drive? Drive;
        /// <summary>From the middle of the axles to the pivot, seen from the car.</summary>
        public Vector3 Pivot;
        public float Height, Since, Clear = float.MaxValue, NextLook, NextNear, Held, IgnoreUntil, DeafUntil, Steered;
        public readonly List<Transform> Near = new();
        /// <summary>It is a player that stands in the way.</summary>
        public bool ByPlayer;
        /// <summary>The door of the raid.</summary>
        public Vector3 Goal;
        public string? Wanted;
        public List<PoliceOfficer> Crew = new();
        public (Track Track, float Joined)? WayOut;

        public Flat At => Drive != null ? Drive.Pose().Middle : new Flat(Vehicle.transform.position.x - TownWorld.Origin.x, Vehicle.transform.position.z - TownWorld.Origin.z);
    }

    public TownCars(MelonLogger.Instance log) => _log = log;

    public static bool IsOurs(LandVehicle car) => car.gameObject.name.StartsWith(NameStart, StringComparison.Ordinal);

    /// <summary>The model of the cars, on every PC, right after the officers.</summary>
    public static void Prepare(MelonLogger.Instance log, PrefabObjects collection, Transform shelf)
    {
        LandVehicle? from = null;
        if (PoliceStation.PoliceStations is { Count: > 0 } stations && stations[0].PoliceVehicles is { Length: > 0 } cars) from = cars[0];
        if (from == null)
        {
            log.Warning("Town: the game has no police car to copy");
            return;
        }
        for (var i = 0; i < CarPlan.Most; i++)
        {
            var model = Object.Instantiate(from.gameObject, shelf);
            model.name = NameStart + (i + 1);
            model.SetActive(true);
            var thing = model.GetComponent<NetworkObject>();
            thing.SceneId = 0;
            collection.AddObject(thing, false);
            Models.Add(thing);
        }
        log.Msg($"Town: {Models.Count} police cars can be called");
    }

    public static void Forget()
    {
        Models.Clear();
        Array.Clear(Known);
        _nextFind = 0f;
    }

    /// <summary>On every PC: the car with that number, if there is one.</summary>
    public static LandVehicle? Find(int index)
    {
        if (Time.unscaledTime >= _nextFind && NetworkSingleton<VehicleManager>.InstanceExists)
        {
            _nextFind = Time.unscaledTime + 2f;
            Array.Clear(Known);
            var all = NetworkSingleton<VehicleManager>.Instance.AllVehicles;
            for (var i = 0; i < all.Count; i++)
                if (all[i] != null && IsOurs(all[i]))
                    for (var k = 0; k < Known.Length; k++)
                        if (all[i].gameObject.name.StartsWith(NameStart + (k + 1), StringComparison.Ordinal)) Known[k] = all[i];
            // The one it was copied from is hidden until somebody needs it. Not sent over the network.
            foreach (var known in Known)
                if (known != null && !known.IsVisible) known.SetVisible(true);
        }
        return Known[index] is { } car && car != null ? car : null;
    }

    /// <summary>Blue lights and siren of the car that goes to the raids. Not sent over the network: every PC does it.</summary>
    public static bool Flash(bool on)
    {
        if (Find(CarPlan.RaidCar) is not { } car || car.GetComponentInChildren<PoliceLight>(true) is not { } light) return false;
        light.SetIsOn(on);
        return true;
    }

    /// <summary>Drivers with nothing to drive.</summary>
    public static IEnumerable<PoliceOfficer> Resting() => _current == null ? Enumerable.Empty<PoliceOfficer>()
        : _current._cars.Where(c => c.Stage == Stage.Parked && c.Driver != null).Select(c => c.Driver!);

    /// <summary>Host only.</summary>
    public void Start(int count)
    {
        _current = this;
        _cars.RemoveAll(c => c.Vehicle == null);
        if (_cars.Count > 0 || TownPlan.Map.Station == null) return;
        var network = InstanceFinder.NetworkManager;
        for (var i = 0; i < Math.Min(count, Models.Count); i++)
        {
            var (middle, degrees) = new Drive(TownPlan.Roads.Leave(i), PatrolSpeed, PoliceRoads.Wheelbase).Pose();
            var at = TownWorld.ToWorld(new System.Numerics.Vector3(middle.X, TownPlan.Map.Station.Parking[i].Y, middle.Y));
            var made = network.GetPooledInstantiated(Models[i], at + Vector3.up * 0.6f, Quaternion.Euler(0f, degrees, 0f), true);
            network.ServerManager.Spawn(made, null, default);
            var car = new Car(made.GetComponent<LandVehicle>(), i) { Driver = TownOfficers.CallDriver(i), Height = TownPlan.Map.Station.Parking[i].Y };
            Measure(car);
            _cars.Add(car);
            Park(car);
        }
        _ready = Time.unscaledTime + SettleSeconds;
        if (_cars.Count > 0) _log.Msg($"Police: {_cars.Count} cars in Grosseto");
    }

    /// <summary>All in the yard, without waiting.</summary>
    public void Stop()
    {
        if (_current == this) _current = null;
        foreach (var car in _cars.Where(c => c.Vehicle != null)) Park(car);
    }

    public void Update(int minute)
    {
        if (_current != this || Time.unscaledTime < _ready || Time.deltaTime <= 0f) return;
        foreach (var car in _cars)
        {
            if (car.Vehicle == null || !car.Vehicle.IsSpawned) continue;
            Think(car, minute);
            if (car.Drive != null && car.Stage is not (Stage.Boarding or Stage.Chasing or Stage.AtRaid)) Move(car);
        }
    }

    private void Think(Car car, int minute)
    {
        if (car.Driver is not { } driver || driver == null || !driver.IsSpawned) return;
        TownOfficers.Untie(driver);
        // After a raid straight home, with the others on board.
        var wanted = CarPlan.IsOut(car.Index, minute) && car.Crew.Count == 0;
        switch (car.Stage)
        {
            case Stage.Parked:
                if (!driver.IsConscious || TownOfficers.IsBusy(driver)) return;
                if (!wanted) TownOfficers.GoHome(driver);
                else
                {
                    car.Drive = new Drive(TownPlan.Roads.Leave(car.Index), PatrolSpeed, PoliceRoads.Wheelbase);
                    Enter(car, Stage.Boarding, Stage.Leaving);
                }
                break;
            case Stage.Boarding:
                if (Board(car)) Enter(car, car.Before);
                break;
            case Stage.Leaving when car.Drive!.Arrived:
                Patrol(car, TownPlan.Roads.Joined(car.Index));
                break;
            case Stage.Patrol:
                if (wanted)
                {
                    if (car.Drive!.Stop != null) Patrol(car, car.Drive.At);
                }
                else if (Unwatched(car)) Park(car);
                else if (car.Drive!.Stop == null) car.Drive.StopAt(TownPlan.Roads.Joined(car.Index));
                else if (car.Drive.Arrived)
                {
                    var leave = TownPlan.Roads.Leave(car.Index);
                    car.Drive = new Drive(leave, PatrolSpeed, PoliceRoads.Wheelbase, leave.Length - PoliceRoads.Wheelbase, 0f, true);
                    Enter(car, Stage.Entering);
                }
                break;
            case Stage.Entering when car.Drive!.Arrived:
                Park(car);
                break;
            case Stage.Stopping when car.Drive!.Speed < 0.05f:
                Alight(car);
                break;
            case Stage.Chasing:
                if (!driver.IsConscious || TownOfficers.IsBusy(driver)) car.Since = Time.time;
                else if (Time.time > car.Since + CalmSeconds) Enter(car, Stage.Boarding, car.Before);
                // Knocked out, or far away: tomorrow the car is in its place again.
                if (!wanted && Unwatched(car)) Park(car);
                break;
            case Stage.FromRaid when car.Drive!.Arrived:
                Patrol(car, car.WayOut!.Value.Joined);
                break;
        }
    }

    private static void Enter(Car car, Stage stage, Stage? then = null)
    {
        car.Stage = stage;
        if (then is { } next) car.Before = next;
        car.Since = Time.time;
    }

    private static void Patrol(Car car, float from)
    {
        var speed = car.Drive?.Speed ?? 0f;
        car.Drive = new Drive(TownPlan.Roads.Ring, PatrolSpeed, PoliceRoads.Wheelbase, from, null, false, speed);
        Enter(car, Stage.Patrol);
    }

    /// <summary>The driver walks to the car and gets in. True once inside.</summary>
    private static bool Board(Car car)
    {
        var driver = car.Driver!;
        if (driver.IsInVehicle) return Time.time > car.Since + 1f;
        if (driver.isInBuilding && driver.CurrentBuilding != null)
        {
            driver.ExitBuilding(driver.CurrentBuilding);
            return false;
        }
        var door = Door(car);
        if (Vector3.Distance(driver.Movement.FootPosition, door) < 1.8f || Time.time > car.Since + BoardSeconds || !driver.IsVisibleToAnyPlayer(false))
        {
            driver.EnterVehicle(null, car.Vehicle);
            car.Since = Time.time;
        }
        else if (!driver.Movement.IsMoving) driver.Movement.SetDestination(door);
        return false;
    }

    private static Vector3 Door(Car car)
    {
        var entry = car.Vehicle.driverEntryPoint;
        var at = entry != null ? entry.position : car.Vehicle.transform.position - car.Vehicle.transform.right * 1.6f;
        return OnStreet(car, at);
    }

    /// <summary>
    /// In a narrow street the door of the car is beyond the wall, and inside the houses there is ground as well, with no
    /// way out: the nearest place from where one can walk to the car.
    /// </summary>
    /// <param name="goal">Where they go next. A car that stands still closes a narrow street: on its far side they would walk around the houses.</param>
    private static Vector3 OnStreet(Car car, Vector3 wanted, Vector3? goal = null)
    {
        if (!NavMesh.SamplePosition(car.Vehicle.transform.position, out var middle, 3f, NavMesh.AllAreas)) return wanted;
        var path = new NavMeshPath();
        bool Joined(Vector3 at, float reach, out Vector3 found)
        {
            var ground = NavMesh.SamplePosition(at, out var hit, reach, NavMesh.AllAreas);
            found = hit.position;
            return ground && NavMesh.CalculatePath(found, middle.position, NavMesh.AllAreas, path) && path.status == NavMeshPathStatus.PathComplete;
        }
        if (Joined(wanted, 1.5f, out var best) && goal == null) return best;
        best = middle.position;
        var nearest = float.MaxValue;
        // Ahead and behind there is always room: 3.4 m is just beyond the bumpers.
        foreach (var distance in new[] { 1.6f, 2.4f, 3.4f })
            for (var i = 0; i < 12; i++)
            {
                if (!Joined(middle.position + Quaternion.Euler(0f, i * 30f, 0f) * car.Vehicle.transform.forward * distance, 0.5f, out var at)) continue;
                float away;
                if (goal is { } next)
                {
                    if (!NavMesh.CalculatePath(at, next, NavMesh.AllAreas, path) || path.status != NavMeshPathStatus.PathComplete) continue;
                    away = Doorstep.LengthOf(path);
                }
                else away = Vector3.Distance(at, wanted);
                if (away >= nearest) continue;
                (best, nearest) = (at, away);
            }
        return best;
    }

    /// <summary>The driver has seen somebody the police are looking for.</summary>
    private void Sighted(PoliceOfficer driver, string player)
    {
        if (_cars.FirstOrDefault(c => c.Driver != null && c.Driver.Pointer == driver.Pointer) is not { } car || Time.time < car.DeafUntil) return;
        if (car.Stage is not (Stage.Patrol or Stage.Leaving or Stage.Entering)) return;
        car.Wanted = player;
        car.DeafUntil = Time.time + 20f;
        // Where nobody can walk the driver only calls the others.
        if (!CanWalk(car.Vehicle.transform.position))
        {
            _log.Msg("Police: a car calls the officers on foot");
            foreach (var wanted in Player.PlayerList)
                if (wanted != null && wanted.PlayerCode == player) TownOfficers.Radio(wanted, 2);
            return;
        }
        Enter(car, Stage.Stopping, car.Stage);
        _log.Msg("Police: a car stops for a wanted player");
    }

    private void Alight(Car car)
    {
        var driver = car.Driver!;
        LeaveCar(car, driver);
        ToStreet(car, driver);
        if (car.Wanted is { } wanted) driver.BeginFootPursuit_Networked(wanted, false);
        car.Wanted = null;
        Enter(car, Stage.Chasing);
    }

    private static bool CanWalk(Vector3 at) => NavMesh.SamplePosition(at, out _, 3f, NavMesh.AllAreas);

    private static void LeaveCar(Car car, PoliceOfficer officer)
    {
        if (!officer.IsInVehicle) return;
        officer.ExitVehicle();
    }

    private static void ToStreet(Car car, PoliceOfficer officer, Vector3? goal = null)
    {
        var feet = officer.Movement.FootPosition;
        var street = OnStreet(car, feet, goal);
        if (Vector3.Distance(street, feet) > 0.5f) officer.Movement.Warp(street);
    }

    /// <summary>In the yard and empty, from wherever it is.</summary>
    private static void Park(Car car)
    {
        car.Drive = new Drive(TownPlan.Roads.Leave(car.Index), PatrolSpeed, PoliceRoads.Wheelbase);
        car.Height = TownPlan.Map.Station!.Parking[car.Index].Y;
        Place(car);
        SetLights(car, false);
        foreach (var officer in car.Crew.Append(car.Driver).Where(o => o != null && o.IsSpawned)) LeaveCar(car, officer!);
        car.Drive = null;
        car.Wanted = null;
        car.WayOut = null;
        car.Crew.Clear();
        Enter(car, Stage.Parked);
    }

    /// <summary>The game's cars have the pivot where it suits them.</summary>
    private void Measure(Car car)
    {
        var root = car.Vehicle.transform;
        Vector3 sum = default;
        float front = float.MinValue, back = float.MaxValue, low = float.MaxValue;
        var wheels = car.Vehicle.GetComponentsInChildren<Wheel>(true);
        foreach (var wheel in wheels)
        {
            var at = root.InverseTransformPoint(wheel.transform.position);
            sum += at;
            (front, back) = (Math.Max(front, at.z), Math.Min(back, at.z));
            foreach (var part in wheel.GetComponentsInChildren<MeshRenderer>(true)) low = Math.Min(low, root.InverseTransformPoint(part.bounds.min).y);
        }
        if (wheels.Length > 0) sum /= wheels.Length;
        if (low == float.MaxValue) low = 0f;
        car.Pivot = new Vector3(-sum.x, -low, -sum.z);
        _log.Msg($"Police: car {car.Index + 1}, {front - back:0.00} m between the axles, pivot {car.Pivot}");
    }

    private void Move(Car car)
    {
        var drive = car.Drive!;
        Look(car);
        drive.Advance(Time.deltaTime, car.Stage == Stage.Stopping ? 0f : car.Clear);
        // Half a hand lower outside the walls.
        var ground = Outline.Contains(TownPlan.Map.Outer, car.At) ? 0f : -0.05f;
        car.Height = Mathf.MoveTowards(car.Height, ground, Time.deltaTime * 0.1f);
        Place(car);
        SetLights(car, S1API.GameTime.TimeManager.CurrentTime is >= 1830 or < 630);
        var steer = Mathf.Clamp(drive.Steer(), -35f, 35f);
        if (Mathf.Abs(steer - car.Steered) < 2f) return;
        car.Steered = steer;
        car.Vehicle.SetSteeringAngle(steer);
    }

    private static void Place(Car car)
    {
        var (middle, degrees) = car.Drive!.Pose();
        var turn = Quaternion.Euler(0f, degrees, 0f);
        car.Vehicle.transform.SetPositionAndRotation(TownWorld.Origin + new Vector3(middle.X, car.Height, middle.Y) + turn * car.Pivot, turn);
    }

    private static void SetLights(Car car, bool on)
    {
        if (car.Vehicle.lights is { } lights && lights != null && lights.HeadlightsOn != on) lights.HeadlightsOn = on;
    }

    /// <summary>Is somebody in the way?</summary>
    private void Look(Car car)
    {
        if (Time.time < car.NextLook) return;
        car.NextLook = Time.time + LookSeconds;
        var here = car.Vehicle.transform.position;
        if (Time.time >= car.NextNear)
        {
            car.NextNear = Time.time + NearSeconds;
            car.Near.Clear();
            if (Time.time >= car.IgnoreUntil && Seen(car.At))
                foreach (var npc in NPCManager.NPCRegistry)
                    if (npc != null && npc.isVisible && !npc.IsInVehicle && !npc.isInBuilding && (npc.transform.position - here).sqrMagnitude < 900f) car.Near.Add(npc.transform);
        }
        var clear = float.MaxValue;
        var byPlayer = false;
        foreach (var player in Player.PlayerList)
            if (player != null && player.CurrentVehicle == null) byPlayer |= Meets(car, GameApi.PositionOf(player), 1.5f, ref clear);
        foreach (var npc in car.Near)
            if (npc != null) Meets(car, npc.position, 1.4f, ref clear);
        foreach (var other in _cars)
            if (other != car && other.Vehicle != null) Meets(car, other.Vehicle.transform.position, 2f, ref clear);
        car.Clear = clear;
        car.ByPlayer = byPlayer;
        if (clear > 1f || byPlayer) car.Held = byPlayer && clear <= 1f ? car.Held + LookSeconds : 0f;
        else if ((car.Held += LookSeconds) > Patience)
        {
            // It goes on. Only a player can make the officers get out, see RaidStops.
            car.Held = 0f;
            car.Near.Clear();
            car.IgnoreUntil = Time.time + 4f;
        }
    }

    private static bool Meets(Car car, Vector3 who, float aside, ref float clear)
    {
        const float half = 2.4f, look = 16f;
        var at = new Flat(who.x - TownWorld.Origin.x, who.z - TownWorld.Origin.z);
        if (Flat.DistanceSquared(at, car.At) > (look + 4f) * (look + 4f) || who.y > car.Vehicle.transform.position.y + 3f) return false;
        for (var d = half; d < look; d += 0.8f)
        {
            if (Flat.DistanceSquared(car.Drive!.Ahead(d), at) > aside * aside) continue;
            var free = Math.Max(0f, d - half - aside);
            if (free >= clear) return false;
            clear = free;
            return true;
        }
        return false;
    }

    private static bool Seen(Flat at)
    {
        var spot = TownWorld.Origin + new Vector3(at.X, 0f, at.Y);
        foreach (var player in Player.PlayerList)
            if (player != null && Vector3.Distance(GameApi.PositionOf(player), spot) < SeenWithin) return true;
        return false;
    }

    /// <summary>Nobody would see it vanish here and appear in the yard.</summary>
    private static bool Unwatched(Car car)
    {
        var yard = TownPlan.Map.Station!.Parking[car.Index];
        return !Seen(car.At) && !Seen(new Flat(yard.X, yard.Z));
    }

    /// <summary>The first car takes officers from the station to a raid.</summary>
    /// <param name="crew">Filled with who is on board, the driver first.</param>
    /// <param name="seconds">How long the trip should take.</param>
    /// <returns>False if the car or its driver is not at the station.</returns>
    public static bool Raid(Vector3 door, List<PoliceOfficer> crew, int size, out float seconds)
    {
        seconds = 0f;
        if (_current is not { } cars || cars._cars.FirstOrDefault(c => c.Index == CarPlan.RaidCar) is not { } car || car.Vehicle == null || Time.unscaledTime < cars._ready) return false;
        // On patrol where nobody looks it might as well have been in the yard.
        if (car.Stage is Stage.Patrol or Stage.Leaving or Stage.Entering or Stage.Boarding && Unwatched(car)) Park(car);
        if (car.Stage != Stage.Parked || car.Driver is not { } driver || !driver.IsConscious || TownOfficers.IsBusy(driver)) return false;
        var into = TownPlan.Roads.Into(car.Index, Ground(door));
        car.WayOut = TownPlan.Roads.Outwards(car.Index, Ground(door));
        car.Drive = new Drive(into, RaidSpeed, PoliceRoads.Wheelbase);
        car.Goal = NavMesh.SamplePosition(door, out var ground, 3f, NavMesh.AllAreas) ? ground.position : door;
        car.Crew = new List<PoliceOfficer> { driver };
        car.Crew.AddRange(TownOfficers.Free().Take(size - 1));
        crew.AddRange(car.Crew);
        foreach (var officer in car.Crew)
        {
            if (officer.isInBuilding && officer.CurrentBuilding != null) officer.ExitBuilding(officer.CurrentBuilding);
            officer.EnterVehicle(null, car.Vehicle);
        }
        seconds = Drive.Lasting(into, RaidSpeed, PoliceRoads.Wheelbase);
        Enter(car, Stage.ToRaid);
        return true;
    }

    /// <summary>At the end of the road, or stopped by a player who does not move: from here on foot.</summary>
    /// <returns>True once, when everybody has got out.</returns>
    public static bool RaidStops()
    {
        if (_current?._cars.FirstOrDefault(c => c.Stage == Stage.ToRaid) is not { } car || !car.Drive!.Arrived && !(car.ByPlayer && car.Held >= Patience)) return false;
        foreach (var officer in car.Crew)
        {
            LeaveCar(car, officer);
            ToStreet(car, officer, car.Goal);
        }
        Enter(car, Stage.AtRaid);
        return true;
    }

    /// <summary>Where the officers get in again, while the car waits for them.</summary>
    public static Vector3? RaidWaits() => _current?._cars.FirstOrDefault(c => c.Stage == Stage.AtRaid) is { } car ? Door(car) : null;

    /// <summary>Beside any door will do: in a narrow street nobody gets round the car.</summary>
    public static bool RaidReaches(PoliceOfficer officer) => _current?._cars.FirstOrDefault(c => c.Stage == Stage.AtRaid) is { } car
        && Vector3.Distance(officer.Movement.FootPosition, car.Vehicle.transform.position) < 3.8f;

    public static void RaidBoards(PoliceOfficer officer)
    {
        if (_current?._cars.FirstOrDefault(c => c.Stage == Stage.AtRaid) is { } car && !officer.IsInVehicle) officer.EnterVehicle(null, car.Vehicle);
    }

    /// <summary>Everybody who could get in is in.</summary>
    public static void RaidLeaves()
    {
        if (_current?._cars.FirstOrDefault(c => c.Stage is Stage.AtRaid or Stage.ToRaid) is not { } car) return;
        var stopped = car.Drive!.Arrived;
        if (!stopped || car.WayOut is not { } way || !car.Driver!.IsInVehicle || Unwatched(car))
        {
            Park(car);
            return;
        }
        car.Drive = new Drive(way.Track, PatrolSpeed, PoliceRoads.Wheelbase);
        Enter(car, Stage.FromRaid);
    }

    private static Flat Ground(Vector3 at) => new(at.x - TownWorld.Origin.x, at.z - TownWorld.Origin.z);

    /// <summary>The raid is over at once, wherever the car is.</summary>
    public static void RaidEnds()
    {
        if (_current?._cars.FirstOrDefault(c => c.Stage is Stage.ToRaid or Stage.AtRaid or Stage.FromRaid || c.Crew.Count > 0) is { } car && car.Vehicle != null) Park(car);
    }

    /// <summary>For the log.</summary>
    public string Describe() => string.Join("; ", _cars.Where(c => c.Vehicle != null).Select(c =>
        $"car {c.Index + 1} {c.Stage} for {Time.time - c.Since:0} s at {c.Vehicle.transform.position - TownWorld.Origin} speed {c.Drive?.Speed:0.0} clear {(c.Clear > 99f ? "all" : $"{c.Clear:0.0}")} driver in {c.Driver?.IsInVehicle} visible {c.Driver?.isVisible} physics {c.Vehicle.IsPhysicallySimulated} lights {c.Vehicle.lights?.HeadlightsOn}"));

    [HarmonyPatch]
    private static class Patches
    {
        /// <summary>The game would hand them to the physics as soon as somebody comes near.</summary>
        [HarmonyPatch(typeof(LandVehicle), nameof(LandVehicle.ShouldBePhysicallySimulated)), HarmonyPrefix]
        private static bool Physics(LandVehicle __instance, ref bool __result)
        {
            if (!IsOurs(__instance) && !TownVan.IsOurs(__instance)) return true;
            __result = false;
            return false;
        }

        /// <summary>The game drives after the player along the roads of Hyland Point.</summary>
        [HarmonyPatch(typeof(PoliceOfficer), nameof(PoliceOfficer.BeginVehiclePursuit_Networked)), HarmonyPrefix]
        private static bool Pursuit(PoliceOfficer __instance, string playerCode)
        {
            if (!TownOfficers.IsOurs(__instance)) return true;
            _current?.Sighted(__instance, playerCode);
            return false;
        }

        [HarmonyPatch(typeof(PoliceOfficer), nameof(PoliceOfficer.BeginFootPursuit_Networked)), HarmonyPrefix]
        private static bool FootPursuit(PoliceOfficer __instance, string playerCode)
        {
            if (!TownOfficers.IsOurs(__instance) || !__instance.IsInVehicle) return true;
            _current?.Sighted(__instance, playerCode);
            return false;
        }

        [HarmonyPatch(typeof(PoliceOfficer), nameof(PoliceOfficer.BeginBodySearch_Networked)), HarmonyPrefix]
        private static bool Search(PoliceOfficer __instance) => !TownOfficers.IsOurs(__instance) || !__instance.IsInVehicle;
    }
}
