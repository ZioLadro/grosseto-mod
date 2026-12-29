using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Law;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.NPCs.Behaviour;
using Il2CppScheduleOne.Police;
using Il2CppScheduleOne.Property;
using MelonLoader;
using UnityEngine;
using UnityEngine.AI;

namespace GrossetoMod.Game;

/// <summary>
/// Officers who walk up to a property and leave again. They come from the station or, when it is empty, from the
/// foot patrols. For show only: they ignore the players, and the seizure does not depend on them. Host only.
/// </summary>
internal sealed class RaidCrew
{
    private const int Size = 3;
    /// <summary>At their usual pace they would arrive after the seizure.</summary>
    private const float Hurry = 2.4f;
    /// <summary>What they cover before the seizure, with some seconds to spare.</summary>
    private const float LongestWay = 55f;

    private readonly MelonLogger.Instance _log;
    private readonly List<Member> _crew = new();

    /// <param name="Beat">Where the officer was on patrol, or null if it came from the station.</param>
    private sealed record Member(PoliceOfficer Officer, Vector3? Beat, bool AutoDeactivate)
    {
        public Vector3 Post { get; set; }
        public Vector3 LookAt { get; set; }
    }
    private float _nextOrder;

    public RaidCrew(MelonLogger.Instance log) => _log = log;

    public void Send(Property property)
    {
        try
        {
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
        if (_crew.Count == 0 || Time.time < _nextOrder) return;
        _nextOrder = Time.time + 1.5f;
        foreach (var member in _crew)
        {
            var (officer, post, lookAt) = (member.Officer, member.Post, member.LookAt);
            if (officer == null || !officer.IsConscious) continue;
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

    /// <summary>The save is closed and the officers with it.</summary>
    public void Forget() => _crew.Clear();

    /// <summary>Back to the station, as the game does with officers out of sight, or to the patrol.</summary>
    public void Dismiss()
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
                if (member.Beat is { } beat && officer.IsConscious && StillOnDuty(officer.FootPatrolBehaviour.Group))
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
    }
}
