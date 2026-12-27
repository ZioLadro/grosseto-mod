using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.Police;
using Il2CppScheduleOne.Property;
using MelonLoader;
using UnityEngine;
using UnityEngine.AI;

namespace GrossetoMod.Game;

/// <summary>
/// Officers from the station who walk up to a property and leave again. For show only: they ignore the
/// players, and the seizure does not depend on them. Host only.
/// </summary>
internal sealed class RaidCrew
{
    private const int Size = 3;
    /// <summary>At their usual pace they would arrive after the seizure.</summary>
    private const float Hurry = 2.4f;
    /// <summary>What they cover before the seizure, with some seconds to spare.</summary>
    private const float LongestWay = 55f;

    private readonly MelonLogger.Instance _log;
    private readonly List<(PoliceOfficer officer, Vector3 post, Vector3 lookAt)> _crew = new();
    private readonly List<PoliceOfficer> _calledBack = new();
    private float _nextOrder;

    public RaidCrew(MelonLogger.Instance log) => _log = log;

    public void Send(Property property)
    {
        try
        {
            var station = PoliceStation.GetClosestPoliceStation(property.transform.position);
            var taken = new List<Vector3>();
            Vector3? start = null;
            for (var i = 0; i < Size && station != null && station.OfficerPool.Count > 0; i++)
            {
                var officer = station.PullOfficer();
                if (officer == null) break;
                officer.SetIgnorePlayers(true);
                // The game calls back officers whom nobody sees for a while: among the houses it happened on the way.
                var callsBack = officer.AutoDeactivate;
                officer.AutoDeactivate = false;
                if (callsBack) _calledBack.Add(officer);
                officer.Movement.SpeedController.SetSpeedMultiplier(Hurry);
                _crew.Add((officer, officer.transform.position, officer.transform.position));
                var agent = officer.gameObject.GetComponentInChildren<NavMeshAgent>(true);
                if (agent == null || !Doorstep.TryFind(property, agent, taken, out var post, out var lookAt, out _)) continue;
                taken.Add(post);
                if (start == null && Doorstep.TryFindStart(agent, post, GameApi.PlayerPosition, LongestWay, out var found)) start = found;
                officer.Movement.Warp(start is { } from ? from + new Vector3(i * 0.8f, 0f, 0f) : post);
                _crew[^1] = (officer, post, lookAt);
            }
            _log.Msg($"Raid: {_crew.Count} officers on their way, from {(start == null ? "the door itself" : start.ToString())}");
        }
        catch (Exception e)
        {
            _log.Warning($"The officers could not be sent, the raid goes on without them: {e}");
        }
    }

    public void Update()
    {
        if (_crew.Count == 0 || Time.time < _nextOrder) return;
        _nextOrder = Time.time + 1.5f;
        foreach (var (officer, post, lookAt) in _crew)
        {
            if (officer == null || !officer.IsConscious) continue;
            if (Vector3.Distance(officer.Movement.FootPosition, post) > 1.5f) officer.Movement.SetDestination(post);
            else officer.Movement.FacePoint(lookAt, 0.5f);
        }
    }

    /// <summary>For the log.</summary>
    public string Describe() => string.Join("; ", _crew.Where(c => c.officer != null).Select(c =>
        $"{c.officer.ID} {Vector3.Distance(c.officer.Movement.FootPosition, c.post):0.0} m from its post {c.post}, visible {c.officer.isVisible}, active {c.officer.gameObject.activeInHierarchy}, building {c.officer.CurrentBuilding != null}"));

    /// <summary>The save is closed and the officers with it.</summary>
    public void Forget()
    {
        _crew.Clear();
        _calledBack.Clear();
    }

    /// <summary>Back to the station, as the game does with officers out of sight.</summary>
    public void Dismiss()
    {
        foreach (var officer in _calledBack)
            if (officer != null) officer.AutoDeactivate = true;
        _calledBack.Clear();
        foreach (var (officer, _, _) in _crew)
        {
            if (officer == null) continue;
            try
            {
                officer.SetIgnorePlayers(false);
                officer.Movement.SpeedController.SetSpeedMultiplier(1f);
                officer.Movement.Stop();
                officer.Deactivate();
            }
            catch (Exception e)
            {
                _log.Warning($"An officer could not go back to the station: {e.Message}");
            }
        }
        _crew.Clear();
    }
}
