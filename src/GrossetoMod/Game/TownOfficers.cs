using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Police;
using HarmonyLib;
using Il2CppFishNet;
using Il2CppFishNet.Managing.Object;
using Il2CppFishNet.Object;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.Core.Avatar;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Law;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.NPCs.Behaviour;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Police;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The officers of Grosseto. Hyland Point has ten, all in use: these are more, copied from its own when the world
/// opens and never part of its station. Sight, searches, pursuit and arrest are the game's. The game does not save
/// officers, so they leave nothing behind.
/// </summary>
internal sealed class TownOfficers
{
    /// <summary>Our own list of things that can appear over the network: the game's keeps its numbers.</summary>
    internal const ushort Collection = 7436;
    private const string IdStart = "grossetomod_officer_";
    private const float TickSeconds = 1f, SettleSeconds = 4f;
    /// <summary>Seconds after which an order that had no effect is given again from the start.</summary>
    private const int Patience = 5;
    /// <summary>Metres. More than from one side of a gate to the other.</summary>
    private const float LongWalk = 40f;

    private static readonly List<NetworkObject> Models = new();
    private static GameObject? _shelf;
    /// <summary>On foot, then one driver for each car, then the guards of the gates, then those of the checkpoint, then the pairs of the curfew.</summary>
    private const int FirstGuard = PatrolPlan.Most + CarPlan.Most, FirstCheck = FirstGuard + CurfewPlan.Guards, FirstNight = FirstCheck + CheckpointPlan.Officers;
    private static TownOfficers? _current;

    private readonly MelonLogger.Instance _log;
    private readonly List<PoliceOfficer> _officers = new(), _guards = new(), _checks = new(), _night = new();
    private readonly CheckpointDuty _duty;
    private readonly Dictionary<string, SentryLocation> _posts = new();
    private readonly Pair[] _pairs = Enumerable.Range(0, PatrolPlan.Pairs).Select(_ => new Pair()).ToArray();
    private readonly Pair[] _nightPairs = PatrolPlan.Night.Select(_ => new Pair()).ToArray();
    private readonly Dictionary<string, FootPatrolRoute> _routes = new();
    private readonly Dictionary<IntPtr, int> _waiting = new();
    private GameObject? _root;
    private float _nextTick;
    private bool _atWork;

    private sealed class Pair
    {
        public Beat? Beat;
        public PatrolGroup? Group;
    }

    public TownOfficers(MelonLogger.Instance log) => (_log, _duty) = (log, new CheckpointDuty(log));

    /// <summary>Where the barriers stand now. On every PC.</summary>
    public static string? CheckedGate { get; set; }

    public static bool IsOurs(NPC officer) => officer.ID?.StartsWith(IdStart, StringComparison.Ordinal) == true;

    /// <summary>
    /// The models of the officers. On every PC and before anybody appears: who joins must know what the host is
    /// talking about. Same order everywhere, so the numbers match.
    /// </summary>
    public static void Prepare(MelonLogger.Instance log, Localizer texts)
    {
        Forget();
        var network = InstanceFinder.NetworkManager;
        var known = new List<PoliceOfficer>();
        foreach (var officer in Object.FindObjectsOfType<PoliceOfficer>(true)) known.Add(officer);
        known = known.Where(o => !IsOurs(o)).OrderBy(o => o._defaultNPCData.GetOriginalData().BasicInfo.ID, StringComparer.Ordinal).ToList();
        if (network == null || known.Count == 0) throw new InvalidOperationException("the game has no officers to copy");
        _shelf = new GameObject("GrossetoMod_Officers");
        // Nothing on it wakes up.
        _shelf.SetActive(false);
        var collection = network.GetPrefabObjects<SinglePrefabObjects>(Collection, true);
        for (var i = 0; i < FirstNight + PatrolPlan.NightMost; i++)
        {
            var from = known[i * 3 % known.Count];
            var model = Object.Instantiate(from.gameObject, _shelf.transform);
            model.name = $"GrossetoMod_Officer{i + 1}";
            model.SetActive(true);
            Undress(model);
            // The game wakes up everything they can do and then turns off what is not for them. Without that, knocking them out is an error.
            foreach (var ability in model.GetComponentsInChildren<Il2CppScheduleOne.NPCs.Behaviour.Behaviour>(true)) ability.gameObject.SetActive(true);
            var officer = model.GetComponent<PoliceOfficer>();
            // The card with name and looks is a file of the game: ours is a copy.
            var card = Object.Instantiate(from._defaultNPCData);
            var info = card.GetOriginalData().BasicInfo;
            if (info.Pointer == from._defaultNPCData.GetOriginalData().BasicInfo.Pointer) throw new InvalidOperationException("the officer's card cannot be copied");
            info.ID = IdStart + (i + 1);
            info.LocalizedFirstName = TownPeople.Tell(info.LocalizedFirstName, $"grossetomod.officer.{i + 1}", texts.Get($"officer.{i + 1}"));
            officer._defaultNPCData = card;
            officer.BakedGUID = $"6f1b1a52-7c1e-4d0b-9a36-{300 + i:000000000000}";
            officer.AutoDeactivate = false;
            var thing = model.GetComponent<NetworkObject>();
            // Not the one standing in the scene.
            thing.SceneId = 0;
            collection.AddObject(thing, false);
            Models.Add(thing);
        }
        log.Msg($"Town: {Models.Count} officers can be called");
        TownCars.Prepare(log, collection, _shelf.transform);
        GangMen.Prepare(log, collection, _shelf.transform);
    }

    /// <summary>The copy gets its own clothes when it wakes up: those it was wearing would hang on it twice.</summary>
    public static void Undress(GameObject model)
    {
        foreach (var worn in model.GetComponentsInChildren<AvatarObject>(true)) Object.DestroyImmediate(worn.gameObject);
        foreach (var pinned in model.GetComponentsInChildren<AvatarAttachment>(true))
            if (pinned != null) Object.DestroyImmediate(pinned.gameObject);
    }

    /// <summary>The world is gone, and the officers with it.</summary>
    public static void Forget()
    {
        Models.Clear();
        TownCars.Forget();
        GangMen.Forget();
        if (InstanceFinder.NetworkManager is { } network && network != null) network.RemoveSpawnableCollection(Collection);
        if (_shelf != null) Object.Destroy(_shelf);
        _shelf = null;
    }

    /// <summary>Host only.</summary>
    public void Start(int count, int guards, int checks, int night)
    {
        _current = this;
        _atWork = true;
        _nextTick = 0f;
        _officers.RemoveAll(o => o == null);
        _guards.RemoveAll(o => o == null);
        _checks.RemoveAll(o => o == null);
        _night.RemoveAll(o => o == null);
        if (Everybody.Any()) return;
        for (var i = 0; i < Math.Min(count, PatrolPlan.Most); i++)
            if (Call(i) is { } officer) _officers.Add(officer);
        for (var i = 0; i < Math.Min(guards, CurfewPlan.Guards); i++)
            if (Call(FirstGuard + i) is { } guard) _guards.Add(guard);
        for (var i = 0; i < Math.Min(checks, CheckpointPlan.Officers); i++)
            if (Call(FirstCheck + i) is { } check) _checks.Add(check);
        for (var i = 0; i < Math.Min(night, PatrolPlan.NightMost); i++)
            if (Call(FirstNight + i) is { } late) _night.Add(late);
        // An order given before they are fully awake is taken as done and never carried out.
        _nextTick = Time.unscaledTime + SettleSeconds;
        _log.Msg($"Police: {_officers.Count} officers, {_night.Count} more under curfew and {_guards.Count + _checks.Count} guards in Grosseto, {PoliceOfficer.Officers.Count} in the game");
    }

    /// <summary>The driver of a car.</summary>
    public static PoliceOfficer? CallDriver(int car) => Call(PatrolPlan.Most + car);

    private static PoliceOfficer? Call(int index)
    {
        if (index >= Models.Count || TownPlan.Map.Station is not { } station) return null;
        var network = InstanceFinder.NetworkManager;
        var made = network.GetPooledInstantiated(Models[index], TownWorld.ToWorld(station.Step), Quaternion.Euler(0f, station.Degrees, 0f), true);
        network.ServerManager.Spawn(made, null, default);
        return made.GetComponent<PoliceOfficer>();
    }

    /// <summary>Officers of Grosseto who can leave what they are doing without being seen to vanish.</summary>
    public static IEnumerable<PoliceOfficer> Free() => _current == null ? Enumerable.Empty<PoliceOfficer>() : _current._officers.Where(o =>
        o != null && o.IsSpawned && o.IsConscious && !IsBusy(o) && (o.isInBuilding || !o.IsVisibleToAnyPlayer(false))).OrderBy(o => o.isInBuilding ? 0 : 1);

    private IEnumerable<PoliceOfficer> Everybody => _officers.Concat(_guards).Concat(_checks).Concat(_night);

    /// <summary>Everybody inside, without waiting.</summary>
    public void Stop()
    {
        _atWork = false;
        if (_current == this) _current = null;
        foreach (var pair in _pairs.Concat(_nightPairs)) End(pair);
        foreach (var guard in _guards.Concat(_checks).Where(o => o != null)) Relieve(guard);
        foreach (var officer in Everybody.Where(o => o != null && o.IsSpawned && !o.isInBuilding && TownPeople.Station != null)) officer.EnterBuilding(null, TownPeople.Station, 0);
        if (_root != null) Object.Destroy(_root);
        _root = null;
        _routes.Clear();
        _posts.Clear();
        _waiting.Clear();
    }

    public void Update(int minute)
    {
        if (!_atWork) return;
        _duty.Update(minute, _checks);
        if (Time.unscaledTime < _nextTick) return;
        _nextTick = Time.unscaledTime + TickSeconds;
        for (var i = 0; i < _pairs.Length; i++)
        {
            var beat = PatrolPlan.Of(i, minute);
            if (i == 0 && beat != null && Modules.GraffitiModule.Round(minute) is { } painted) beat = painted;
            Lead(_pairs[i], beat, _officers.Skip(i * PatrolPlan.PairSize).Take(PatrolPlan.PairSize));
        }
        // The game does not always have a curfew: without it there are only the usual ones, and the gates are free.
        var curfew = NetworkSingleton<CurfewManager>.Instance is { } law && law != null && law.IsEnabled;
        for (var i = 0; i < _nightPairs.Length; i++) Lead(_nightPairs[i], curfew ? PatrolPlan.AtNight(i, minute) : null, _night.Skip(i * PatrolPlan.PairSize).Take(PatrolPlan.PairSize));
        for (var i = 0; i < _checks.Count; i++)
            if (_checks[i] != null && _checks[i].IsSpawned) Guard(_checks[i], CheckpointPlan.GateAt(minute) is { } check ? CheckpointPlan.PostOf(check, i) : null);
        // By day they stand in front of the places people talk about. By name, so that a new one does not make them swap.
        var doors = Modules.AttentionModule.Watched(minute).Take(_guards.Count).OrderBy(code => code, StringComparer.Ordinal).ToList();
        for (var i = 0; i < _guards.Count; i++)
            if (_guards[i] != null && _guards[i].IsSpawned) Guard(_guards[i], curfew && CurfewPlan.Of(i, minute) is { } gate ? gate : i < doors.Count ? new CurfewPlan.Post(doors[i], new[] { Lookouts.NameOf(doors[i]) }) : null);
    }

    private void Lead(Pair pair, Beat? beat, IEnumerable<PoliceOfficer> officers)
    {
        if (beat?.Name != pair.Beat?.Name)
        {
            End(pair);
            pair.Beat = beat;
            if (beat != null) pair.Group = new PatrolGroup(RouteOf(beat));
        }
        foreach (var officer in officers)
            if (officer != null && officer.IsSpawned) Direct(officer, pair);
    }

    /// <summary>One officer to one gate or door, the way the game posts its own.</summary>
    private void Guard(PoliceOfficer officer, CurfewPlan.Post? post)
    {
        Untie(officer);
        if (!officer.IsConscious) return;
        var duty = officer.SentryBehaviour;
        var assigned = duty.AssignedLocation;
        var wanted = post == null ? null : PostOf(post);
        if (assigned != null && (wanted == null || assigned.Pointer != wanted.Pointer))
        {
            Relieve(officer);
            assigned = null;
        }
        if (IsBusy(officer)) return;
        if (wanted == null)
        {
            GoHome(officer);
            return;
        }
        if (officer.isInBuilding && officer.CurrentBuilding != null)
        {
            officer.ExitBuilding(officer.CurrentBuilding);
            return;
        }
        if (!officer.isVisible) officer.SetVisible(true, true);
        if (assigned == null) officer.AssignToSentryLocation(wanted);
        // Some gates are hours of the game away on foot: nobody walks all the way when nobody looks.
        var first = wanted.Routes[0].RoutePoints[0].position;
        if (Vector3.Distance(officer.Movement.FootPosition, first) <= LongWalk || officer.IsVisibleToAnyPlayer(false)) return;
        if (!IsSeen(first)) officer.Movement.Warp(first);
        // With somebody at the door, as whoever sells there: the last stretch, from round a corner.
        else if (GangCrew.Hidden(first, 1, LongWalk / 2f, LongWalk * 0.9f) is { Count: > 0 } near) officer.Movement.Warp(near[0]);
    }

    /// <summary>Whether any officer of the town has this under their eyes, as far as the game lets them see.</summary>
    public static bool Sees(Vector3 at)
    {
        var officers = PoliceOfficer.Officers;
        for (var i = 0; i < officers.Count; i++)
            if (officers[i] is { } officer && officer != null && IsOurs(officer) && officer.isVisible && officer.IsConscious && officer.Awareness.VisionCone.IsPointWithinSight(at + Vector3.up * 1.4f)) return true;
        return false;
    }

    /// <summary>The game's own rule for its officers, for a place.</summary>
    public static bool IsSeen(Vector3 place)
    {
        const float far = 80f, near = 10f;
        var players = Player.PlayerList;
        for (var i = 0; i < players.Count; i++)
        {
            if (players[i] == null || players[i].MimicCamera is not { } eyes || eyes == null) continue;
            var there = place + Vector3.up - eyes.position;
            if (there.magnitude < near || there.magnitude < far && Vector3.Dot(there, eyes.forward) > 0f) return true;
        }
        return false;
    }

    private static void Relieve(PoliceOfficer officer)
    {
        if (officer.SentryBehaviour.AssignedLocation != null) officer.UnassignFromSentryLocation();
    }

    private SentryLocation PostOf(CurfewPlan.Post post)
    {
        if (_posts.TryGetValue(post.Gate, out var known) && known != null) return known;
        var holder = new GameObject("Post " + post.Gate);
        holder.transform.SetParent(Root().transform, false);
        var location = holder.AddComponent<SentryLocation>();
        var points = post.Places.Select(name =>
        {
            var place = TownPlan.Map.Places.First(p => p.Name == name);
            var point = new GameObject(name).transform;
            point.SetParent(holder.transform, false);
            // Looking away from the gate, at who comes.
            point.SetPositionAndRotation(TownWorld.ToWorld(place.At), Quaternion.Euler(0f, place.Degrees + 180f, 0f));
            return point;
        }).ToArray();
        location.Routes ??= new();
        location.Routes.Add(new SentryLocation.SentryRoute { RoutePoints = new Il2CppReferenceArray<Transform>(points), MinutesPerPoint = CurfewPlan.MinutesPerSide });
        return _posts[post.Gate] = location;
    }

    private GameObject Root()
    {
        if (_root == null) _root = new GameObject("GrossetoMod_Beats");
        return _root;
    }

    /// <summary>The timetable of the officer it was copied from leads to the station of Hyland Point.</summary>
    public static void Untie(PoliceOfficer officer)
    {
        var timetable = officer.Behaviour.ScheduleManager;
        if (timetable != null && timetable.ScheduleEnabled) timetable.DisableSchedule();
        officer.AutoDeactivate = false;
    }

    private void Direct(PoliceOfficer officer, Pair pair)
    {
        Untie(officer);
        if (!officer.IsConscious || IsBusy(officer)) return;
        if (pair.Group == null)
        {
            GoHome(officer);
            return;
        }
        if (officer.isInBuilding && officer.CurrentBuilding != null)
        {
            officer.ExitBuilding(officer.CurrentBuilding);
            return;
        }
        if (!officer.isVisible) officer.SetVisible(true, true);
        var patrol = officer.FootPatrolBehaviour;
        if (patrol.Active)
        {
            _waiting.Remove(officer.Pointer);
            return;
        }
        // The beats of the curfew begin far from the station.
        var start = pair.Group.Route.Waypoints[pair.Group.CurrentWaypoint].position;
        if (Vector3.Distance(officer.Movement.FootPosition, start) > LongWalk && !officer.IsVisibleToAnyPlayer(false) && !IsSeen(start)) officer.Movement.Warp(start);
        var waited = _waiting[officer.Pointer] = _waiting.GetValueOrDefault(officer.Pointer) + 1;
        if (waited % Patience == 0) patrol.Disable_Networked(null);
        else if (patrol.Enabled) return;
        else if (patrol.Group is { } group && group.Pointer == pair.Group.Pointer) patrol.Enable_Networked();
        else officer.StartFootPatrol(pair.Group, false);
    }

    public static void GoHome(PoliceOfficer officer)
    {
        if (TownPeople.Station is not { } house || TownPlan.Map.Station is not { } station) return;
        if (officer.isInBuilding)
        {
            // Whoever goes in while the save is loading is shown again by the game.
            if (officer.isVisible) officer.SetVisible(false, true);
            return;
        }
        var step = TownWorld.ToWorld(station.Step);
        // As the game does with its own: nobody walks all the way when nobody looks.
        if (Vector3.Distance(officer.Movement.FootPosition, step) < 1.5f || !officer.IsVisibleToAnyPlayer(false)) officer.EnterBuilding(null, house, 0);
        else if (!officer.Movement.IsMoving) officer.Movement.SetDestination(step);
    }

    /// <summary>Somebody to run after, to search or to beat: the game decides.</summary>
    public static bool IsBusy(PoliceOfficer officer)
    {
        if (officer.IgnorePlayers || officer.PursuitTarget != null) return true;
        var doing = officer.Behaviour.activeBehaviour;
        return doing != null && doing.Pointer != officer.FootPatrolBehaviour.Pointer && doing.Pointer != officer.SentryBehaviour.Pointer && doing.TryCast<ScheduleBehaviour>() == null;
    }

    private static void End(Pair pair)
    {
        pair.Group?.DisbandGroup();
        pair.Group = null;
        pair.Beat = null;
    }

    private FootPatrolRoute RouteOf(Beat beat)
    {
        if (_routes.TryGetValue(beat.Name, out var known) && known != null) return known;
        var holder = new GameObject(beat.Name);
        holder.transform.SetParent(Root().transform, false);
        var route = holder.AddComponent<FootPatrolRoute>();
        route.RouteName = "Grosseto " + beat.Name;
        route.Waypoints = new Il2CppReferenceArray<Transform>(beat.Places.Select(name =>
        {
            var point = new GameObject(name).transform;
            point.SetParent(holder.transform, false);
            point.position = TownWorld.ToWorld(TownPlan.Map.Places.First(p => p.Name == name).At);
            return point;
        }).ToArray());
        return _routes[beat.Name] = route;
    }

    /// <summary>Somebody called the police in Grosseto: its own station answers, on foot.</summary>
    /// <returns>How many go.</returns>
    private int Answer(Player wanted, int asked)
    {
        var sent = 0;
        foreach (var officer in Everybody.Concat(TownCars.Resting()).Where(o => o != null && o.IsSpawned && o.IsConscious && !IsBusy(o)).OrderBy(o => o.isInBuilding ? 0f : Vector3.Distance(o.Movement.FootPosition, wanted.PlayerBasePosition)))
        {
            if (sent == asked) break;
            if (officer.isInBuilding && officer.CurrentBuilding != null) officer.ExitBuilding(officer.CurrentBuilding);
            officer.BeginFootPursuit_Networked(wanted.PlayerCode, false);
            sent++;
        }
        return sent;
    }

    /// <summary>A driver has seen somebody and cannot get there: those on foot go.</summary>
    public static void Radio(Player wanted, int asked) => _current?.Answer(wanted, asked);

    /// <summary>For the log.</summary>
    public string Describe() => string.Join("; ", Everybody.Where(o => o != null).Select(o =>
        $"{o.ID} at {o.Movement.FootPosition - TownWorld.Origin} visible {o.isVisible} inside {o.isInBuilding} does {o.Behaviour.activeBehaviour?.Name} beat {o.FootPatrolBehaviour.Group?.Route?.RouteName} next {o.FootPatrolBehaviour.Group?.CurrentWaypoint} timetable {o.Behaviour.ScheduleManager?.ScheduleEnabled}"));

    [HarmonyPatch]
    private static class Patches
    {
        /// <summary>The officers of Hyland Point have no road to Grosseto.</summary>
        [HarmonyPatch(typeof(PoliceStation), nameof(PoliceStation.Dispatch)), HarmonyPrefix]
        private static bool Dispatch(int requestedOfficerCount, Player targetPlayer)
        {
            if (_current is not { _atWork: true } police || targetPlayer == null || !TownWorld.IsInside(GameApi.PositionOf(targetPlayer))) return true;
            var sent = police.Answer(targetPlayer, requestedOfficerCount);
            police._log.Msg($"Police: {sent} of {requestedOfficerCount} officers answer a call in Grosseto");
            return false;
        }

        /// <summary>The game sends its officers home to Hyland Point: ours have another home.</summary>
        [HarmonyPatch(typeof(PoliceOfficer), nameof(PoliceOfficer.Deactivate)), HarmonyPrefix]
        private static bool Deactivate(PoliceOfficer __instance)
        {
            if (!IsOurs(__instance)) return true;
            if (TownPeople.Station is { } house && !__instance.isInBuilding && !__instance.IsInVehicle) __instance.EnterBuilding(null, house, 0);
            return false;
        }
    }
}
