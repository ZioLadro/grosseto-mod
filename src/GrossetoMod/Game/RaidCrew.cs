using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Law;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.NPCs.Behaviour;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Police;
using Il2CppScheduleOne.Property;
using MelonLoader;
using UnityEngine;
using UnityEngine.AI;

namespace GrossetoMod.Game;

/// <summary>
/// Officers who go to a property, arrest whoever is there and leave again. On the way they ignore the players. Host only.
/// In Hyland Point they come from the station or, when it is empty, from the foot patrols. In Grosseto they leave the
/// station there, by car if there is one, and the seizure waits for them.
/// </summary>
internal sealed class RaidCrew
{
    private const int Size = 3;
    /// <summary>At their usual pace they would arrive after the seizure.</summary>
    private const float Hurry = 2.4f;
    /// <summary>What they cover before the seizure, with some seconds to spare.</summary>
    private const float LongestWay = 55f;

    /// <summary>Who is this near to the door of the raided place, in metres, answers for it.</summary>
    private const float AtPlace = 12f, SameFloor = 4f;

    /// <summary>From the car to the door and, on the way back, before they get in wherever they are.</summary>
    private const float OnFootSeconds = 8f, OnFootSpeed = 3.2f, BackSeconds = 25f;

    private readonly MelonLogger.Instance _log;
    private readonly List<Member> _crew = new();

    /// <param name="Beat">Where the officer was on patrol, or null if it came from the station.</param>
    private sealed record Member(PoliceOfficer Officer, Vector3? Beat, bool AutoDeactivate)
    {
        public Vector3 Post { get; set; }
        public Vector3 LookAt { get; set; }
    }
    private float _nextOrder;
    private Property? _property;
    private bool _town, _riding, _leaving, _hunting;
    /// <summary>To be caught as soon as the officers see the players again, and whether anything was found.</summary>
    private (List<Player> Players, bool Found)? _accused;
    private float _leavingSince, _huntingSince;

    /// <summary>They really have to get there.</summary>
    public bool FromTown => _town;
    /// <summary>They left by car.</summary>
    public bool ByCar { get; private set; }
    /// <summary>How long that should take, in seconds.</summary>
    public float Trip { get; private set; }
    public bool AtDoor => _town && !_riding && _crew.Any(m => m.Officer != null && m.Officer.IsConscious && m.Post != default && Vector3.Distance(m.Officer.Movement.FootPosition, m.Post) < 2f);

    public RaidCrew(MelonLogger.Instance log) => _log = log;

    public void Send(Property property)
    {
        // Still on their way back from the one before.
        if (_crew.Count > 0) Finish();
        (_town, _riding, _leaving, _hunting, ByCar, Trip, _property) = (false, false, false, false, false, 0f, property);
        try
        {
            if (TownWorld.IsInside(property.transform.position) && SendFromTown(property)) return;
            var station = PoliceStation.GetClosestPoliceStation(property.transform.position);
            var taken = new List<Vector3>();
            Vector3? start = null;
            for (var i = 0; i < Size; i++)
            {
                if (Recruit(station) is not { } member) break;
                var officer = member.Officer;
                _crew.Add(member);
                officer.SetIgnorePlayers(true);
                // The game calls back officers whom nobody sees for a while: among the houses it happened on the way.
                officer.AutoDeactivate = false;
                officer.Movement.SpeedController.SetSpeedMultiplier(Hurry);
                member.Post = member.LookAt = officer.transform.position;
                var agent = officer.gameObject.GetComponentInChildren<NavMeshAgent>(true);
                if (agent == null || !Doorstep.TryFind(property, agent, taken, out var post, out var lookAt, out _)) continue;
                taken.Add(post);
                if (start == null && Doorstep.TryFindStart(agent, post, GameApi.PlayerPosition, LongestWay, out var found)) start = found;
                officer.Movement.Warp(start is { } from ? from + new Vector3(i * 0.8f, 0f, 0f) : post);
                (member.Post, member.LookAt) = (post, lookAt);
            }
            _log.Msg($"Raid: {_crew.Count} officers on their way ({_crew.Count(m => m.Beat != null)} off their patrol), from {(start == null ? "the door itself" : start.ToString())}");
        }
        catch (Exception e)
        {
            _log.Warning($"The officers could not be sent, the raid goes on without them: {e}");
        }
    }

    private bool SendFromTown(Property property)
    {
        var door = property.SpawnPoint != null ? property.SpawnPoint.position : property.transform.position;
        var officers = new List<PoliceOfficer>();
        ByCar = TownCars.Raid(door, officers, Size, out var seconds);
        if (!ByCar) officers.AddRange(TownOfficers.Free().Take(Size));
        if (officers.Count == 0) return false;
        foreach (var officer in officers)
        {
            _crew.Add(new Member(officer, null, false));
            officer.SetIgnorePlayers(true);
            officer.Movement.SpeedController.SetSpeedMultiplier(Hurry);
            if (!ByCar && officer.isInBuilding && officer.CurrentBuilding != null) officer.ExitBuilding(officer.CurrentBuilding);
        }
        (_town, _riding) = (true, ByCar);
        Trip = ByCar ? seconds + OnFootSeconds : Vector3.Distance(officers[0].transform.position, door) * 1.3f / OnFootSpeed;
        if (!ByCar) GivePosts();
        _log.Msg($"Raid: {officers.Count} officers leave the station of Grosseto {(ByCar ? "by car" : "on foot")}, {Trip:0} s to go");
        return true;
    }

    /// <summary>Everybody gets a place at the door.</summary>
    private void GivePosts()
    {
        var taken = new List<Vector3>();
        foreach (var member in _crew)
        {
            var agent = member.Officer.gameObject.GetComponentInChildren<NavMeshAgent>(true);
            if (agent == null || _property == null || !Doorstep.TryFind(_property, agent, taken, out var post, out var lookAt, out _)) continue;
            taken.Add(post);
            (member.Post, member.LookAt) = (post, lookAt);
        }
    }

    /// <summary>Inside the place, or in front of its door.</summary>
    public static bool IsAt(Property property, Player player)
    {
        if (player == null || !player.Health.IsAlive || player.IsArrested) return false;
        if (player.CurrentProperty != null && player.CurrentProperty.PropertyCode == property.PropertyCode) return true;
        var away = player.PlayerBasePosition - (property.SpawnPoint != null ? property.SpawnPoint.position : property.transform.position);
        return Mathf.Abs(away.y) < SameFloor && new Vector2(away.x, away.z).magnitude < AtPlace;
    }

    /// <summary>Whoever is at the place is arrested, or only searched if nothing was found there: from here on it is the game's own pursuit.</summary>
    /// <returns>How many players.</returns>
    public int Arrest(Property property, bool found)
    {
        var there = new List<Player>();
        for (var i = 0; i < Player.PlayerList.Count; i++)
            if (IsAt(property, Player.PlayerList[i])) there.Add(Player.PlayerList[i]);
        var officers = _crew.Select(m => m.Officer).Where(o => o != null && o.IsConscious && !o.IsInVehicle && !o.isInBuilding).ToList();
        if (there.Count == 0 || officers.Count == 0) return 0;
        foreach (var officer in officers)
        {
            officer.Movement.SpeedController.SetSpeedMultiplier(1f);
            officer.SetIgnorePlayers(false);
        }
        _accused = (there, found);
        _hunting = true;
        _huntingSince = Time.time;
        return there.Count;
    }

    /// <summary>The order to see the players travels like any other message: a pursuit begun before it arrives ends at once.</summary>
    private void Chase()
    {
        if (_accused is not { } accused) return;
        var officers = _crew.Select(m => m.Officer).Where(o => o != null && o.IsConscious && !o.IsInVehicle && !o.isInBuilding).ToList();
        if (officers.Any(o => o.IgnorePlayers) && Time.time < _huntingSince + 1f) return;
        _accused = null;
        _huntingSince = Time.time;
        var there = accused.Players.Where(p => p != null && p.Health.IsAlive && !p.IsArrested).ToList();
        if (there.Count == 0 || officers.Count == 0) return;
        if (accused.Found)
        {
            foreach (var player in there.Where(p => p.CrimeData.CurrentPursuitLevel == EPursuitLevel.None)) player.CrimeData.SetPursuitLevel(EPursuitLevel.Arresting);
            officers[0].DialogueHandler.ShowWorldspaceDialogue("Police/arrest");
            for (var i = 0; i < officers.Count; i++) officers[i].BeginFootPursuit_Networked(there[i % there.Count].PlayerCode, false);
        }
        else
            for (var i = 0; i < Math.Min(officers.Count, there.Count); i++)
                if (there[i].CrimeData.CurrentPursuitLevel == EPursuitLevel.None) officers[i].ConductBodySearch(there[i]);
    }

    /// <summary>Back to being a crew, once nobody runs after anybody.</summary>
    private bool StillHunting()
    {
        if (!_hunting) return false;
        Chase();
        // The game takes a moment to begin.
        if (Time.time < _huntingSince + 2f || _crew.Any(m => m.Officer != null && m.Officer.IsConscious && (m.Officer.PursuitBehaviour.Enabled || m.Officer.BodySearchBehaviour.Enabled))) return true;
        _hunting = false;
        foreach (var officer in _crew.Select(m => m.Officer).Where(o => o != null))
        {
            officer.SetIgnorePlayers(true);
            officer.Movement.SpeedController.SetSpeedMultiplier(Hurry);
        }
        _leavingSince = Time.time;
        if (_leaving && !_town) Release();
        return false;
    }

    private static Member? Recruit(PoliceStation? station)
    {
        if (station != null && station.OfficerPool.Count > 0 && station.PullOfficer() is { } ready && ready != null)
            return new Member(ready, null, ready.AutoDeactivate);
        var all = PoliceOfficer.Officers;
        for (var i = 0; all != null && i < all.Count; i++)
        {
            var officer = all[i];
            if (officer == null || TownOfficers.IsOurs(officer) || !officer.IsConscious || officer.IgnorePlayers || officer.PursuitTarget != null) continue;
            var patrol = officer.FootPatrolBehaviour;
            // Only when the patrol is all it does, and not under somebody's eyes.
            if (patrol == null || !patrol.Active || patrol.Group == null || officer.IsVisibleToAnyPlayer(false)) continue;
            var member = new Member(officer, officer.Movement.FootPosition, officer.AutoDeactivate);
            // The rest of the patrol waits for its missing member.
            patrol.Disable_Networked(null);
            return member;
        }
        return null;
    }

    public void Update()
    {
        if (_crew.Count == 0 || StillHunting() || _crew.Count == 0) return;
        if (_riding)
        {
            if (!TownCars.RaidStops()) return;
            _riding = false;
            _log.Msg("Raid: the officers get out of the car");
            GivePosts();
            _nextOrder = Time.time + 1f;
        }
        if (Time.time < _nextOrder) return;
        _nextOrder = Time.time + (_town ? 0.8f : 1.5f);
        if (_leaving)
        {
            GoBack();
            return;
        }
        foreach (var member in _crew)
        {
            var (officer, post, lookAt) = (member.Officer, member.Post, member.LookAt);
            if (officer == null || !officer.IsConscious || officer.IsInVehicle || _town && post == default) continue;
            if (Vector3.Distance(officer.Movement.FootPosition, post) > 1.5f) officer.Movement.SetDestination(post);
            else officer.Movement.FacePoint(lookAt, 0.5f);
        }
    }

    /// <summary>A patrol may end while one of its officers is here: nobody would call that officer back to the station.</summary>
    private static bool StillOnDuty(PatrolGroup? group)
    {
        var patrols = Singleton<LawController>.InstanceExists ? Singleton<LawController>.Instance.CurrentSettings?.Patrols : null;
        for (var i = 0; group != null && patrols != null && i < patrols.Length; i++)
            if (patrols[i]?.ActiveGroup is { } active && active.Pointer == group.Pointer) return true;
        return false;
    }

    /// <summary>For the log.</summary>
    public string Describe() => string.Join("; ", _crew.Where(c => c.Officer != null).Select(c =>
        $"{c.Officer.ID} {Vector3.Distance(c.Officer.Movement.FootPosition, c.Post):0.0} m from its post {c.Post}, visible {c.Officer.isVisible}, active {c.Officer.gameObject.activeInHierarchy}, building {c.Officer.CurrentBuilding != null}"));

    /// <summary>To the car, in, and away. Without a car, home on foot.</summary>
    private void GoBack()
    {
        var late = Time.time > _leavingSince + BackSeconds;
        var waits = TownCars.RaidWaits();
        var missing = 0;
        foreach (var officer in _crew.Select(m => m.Officer))
        {
            if (waits is not { } car || officer == null || !officer.IsConscious || officer.IsInVehicle) continue;
            if (late || TownCars.RaidReaches(officer) || !officer.IsVisibleToAnyPlayer(false)) TownCars.RaidBoards(officer);
            else officer.Movement.SetDestination(car);
            missing++;
        }
        if (missing > 0) return;
        if (waits != null) TownCars.RaidLeaves();
        // On the way home by car they are still at work.
        if (_crew.Any(m => m.Officer != null && m.Officer.IsInVehicle)) return;
        Release();
    }

    /// <summary>Nobody goes on: whoever is on the way is at home at once.</summary>
    public void Finish()
    {
        if (_town) TownCars.RaidEnds();
        Release();
    }

    /// <summary>The save is closed and the officers with it.</summary>
    public void Forget()
    {
        _crew.Clear();
        _hunting = false;
        _accused = null;
    }

    /// <summary>Back to the station, as the game does with officers out of sight, or to the patrol.</summary>
    public void Dismiss()
    {
        if (!_town && !_hunting)
        {
            Release();
            return;
        }
        if (_leaving) return;
        _leaving = true;
        _leavingSince = Time.time;
    }

    private void Release()
    {
        foreach (var member in _crew)
        {
            var officer = member.Officer;
            if (officer == null) continue;
            try
            {
                officer.AutoDeactivate = member.AutoDeactivate;
                officer.SetIgnorePlayers(false);
                officer.Movement.SpeedController.SetSpeedMultiplier(1f);
                officer.Movement.Stop();
                if (_town)
                {
                    // From here on the station decides for them.
                    if (!officer.IsInVehicle && !officer.isInBuilding) TownOfficers.GoHome(officer);
                }
                else if (member.Beat is { } beat && officer.IsConscious && StillOnDuty(officer.FootPatrolBehaviour.Group))
                {
                    officer.Movement.Warp(beat);
                    officer.FootPatrolBehaviour.Enable_Networked();
                }
                else officer.Deactivate();
            }
            catch (Exception e)
            {
                _log.Warning($"An officer could not go back to work: {e.Message}");
            }
        }
        _crew.Clear();
        _town = _riding = _leaving = _hunting = false;
        _accused = null;
    }
}
