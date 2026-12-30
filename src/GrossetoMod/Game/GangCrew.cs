using GrossetoMod.Core.Gang;
using Il2CppFishNet.Object;
using Il2CppScheduleOne.Cartel;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.PlayerScripts;
using Il2CppScheduleOne.Police;
using Il2CppScheduleOne.VoiceOver;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The men of the gang: the thugs that the game keeps ready for its own cartel, borrowed for the time of an ambush or of
/// the meeting. The game shows them to everybody and never saves them. Host only.
/// </summary>
internal sealed class GangCrew
{
    private const int Fewest = 2, Most = 4;
    private const float Near = 8f, Far = 15f, PoliceMeters = 15f, LongAway = 40f, GaveUpSeconds = 12f;
    /// <summary>From this rank on, somebody may have a gun: the game's own rule.</summary>
    private const int Armed = 3;

    private readonly List<CartelGoon> _fighting = new(), _leaving = new(), _escort = new();
    private Player? _target;
    private float _quietSince;

    private static GoonPool? Pool => NetworkSingleton<Cartel>.InstanceExists ? NetworkSingleton<Cartel>.Instance.GoonPool : null;

    public bool Fighting => _fighting.Count > 0;

    /// <summary>Somebody walks into one of the places of the ambushes.</summary>
    /// <returns>Where, or null if this is not the moment.</returns>
    public string? TryAmbush(string shout, int rank)
    {
        if (Fighting || Pool is not { } pool || pool.UnspawnedGoonCount < Fewest) return null;
        var players = Player.PlayerList;
        for (var i = 0; i < players.Count; i++)
        {
            var player = players[i];
            if (!CanBeAttacked(player)) continue;
            var at = player.PlayerBasePosition;
            var here = new System.Numerics.Vector2(at.x - TownWorld.Origin.x, at.z - TownWorld.Origin.z);
            // Not on the walls above.
            if (at.y - TownWorld.Origin.y > 3f) continue;
            foreach (var (name, spot) in GangPlan.Ambushes)
            {
                if (System.Numerics.Vector2.Distance(here, spot) > GangPlan.Reach || PoliceNear(at)) continue;
                var points = Hidden(player, UnityEngine.Random.Range(Fewest, Most + 1));
                if (points.Count < Fewest) continue;
                Attack(player, points, shout, rank);
                return name;
            }
        }
        return null;
    }

    private static bool CanBeAttacked(Player? player) =>
        player != null && TownWorld.IsInside(player.PlayerBasePosition) && player.Health.IsAlive && !player.IsArrested && !player.IsSleeping
        && !player.CrimeData.BodySearchPending && player.CrimeData.CurrentPursuitLevel == Il2CppScheduleOne.Law.EPursuitLevel.None && player.CurrentProperty == null;

    private static bool PoliceNear(Vector3 at)
    {
        var all = PoliceOfficer.Officers;
        for (var i = 0; i < all.Count; i++)
            if (all[i] != null && !all[i].isInBuilding && Vector3.Distance(all[i].Movement.FootPosition, at) < PoliceMeters) return true;
        return false;
    }

    /// <summary>Round the corner or behind the player's back, with a way to get there.</summary>
    private static List<Vector3> Hidden(Player player, int count)
    {
        var found = new List<Vector3>();
        if (!GameApi.TryGetNpcAgentType(out var kind)) return found;
        var filter = new NavMeshQueryFilter { agentTypeID = kind, areaMask = NavMesh.AllAreas };
        var at = player.PlayerBasePosition;
        if (!NavMesh.SamplePosition(at, out var feet, 2f, filter)) return found;
        var turn = UnityEngine.Random.Range(0f, 360f);
        for (var i = 0; i < 48 && found.Count < count; i++)
        {
            var wanted = at + Quaternion.Euler(0f, turn + i * 137.5f, 0f) * Vector3.forward * Mathf.Lerp(Near, Far, i / 47f);
            if (!NavMesh.SamplePosition(wanted, out var hit, 1.5f, filter) || Mathf.Abs(hit.position.y - at.y) > 1.5f) continue;
            if (Seen(hit.position) || found.Any(p => Vector3.Distance(p, hit.position) < 1.2f)) continue;
            var path = new NavMeshPath();
            // A long way round would be an ambush that arrives late.
            if (!NavMesh.CalculatePath(hit.position, feet.position, filter, path) || path.status != NavMeshPathStatus.PathComplete || Length(path) > Far * 2.5f) continue;
            found.Add(hit.position);
        }
        return found;
    }

    private static float Length(NavMeshPath path)
    {
        var corners = path.corners;
        var length = 0f;
        for (var i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
        return length;
    }

    private static bool Seen(Vector3 feet)
    {
        var players = Player.PlayerList;
        for (var i = 0; i < players.Count; i++)
        {
            if (players[i] == null || players[i].MimicCamera is not { } eyes || eyes == null) continue;
            var chest = feet + Vector3.up * 1.3f;
            var there = chest - eyes.position;
            if (there.magnitude > 80f || Vector3.Angle(there, eyes.forward) > 65f) continue;
            if (!Physics.Linecast(eyes.position, chest, 1 << LayerMask.NameToLayer("Default"), QueryTriggerInteraction.Ignore)) return true;
        }
        return false;
    }

    private void Attack(Player target, List<Vector3> points, string shout, int rank)
    {
        var men = Call(points);
        if (men.Count == 0) return;
        var guns = rank >= Armed ? UnityEngine.Random.Range(0, 2) : 0;
        var blades = UnityEngine.Random.Range(1, 3);
        var arms = Object.FindObjectOfType<Ambush>(true);
        foreach (var man in men)
        {
            var fight = man.Behaviour.CombatBehaviour;
            if (arms != null && guns-- > 0) fight.SetDefaultWeapon(arms.RangedWeapons[UnityEngine.Random.Range(0, arms.RangedWeapons.Length)]);
            else if (arms != null && blades-- > 0) fight.SetDefaultWeapon(arms.MeleeWeapons[UnityEngine.Random.Range(0, arms.MeleeWeapons.Length)]);
            else fight.SetDefaultWeapon(null);
            fight.SetTargetAndEnable_Server(target.NetworkObject);
        }
        men[0].DialogueHandler.ShowRawWorldspaceText(shout, 5f);
        men[0].PlayVO(EVOLineType.Angry, true);
        _target = target;
        _quietSince = 0f;
        _fighting.AddRange(men);
    }

    private static List<CartelGoon> Call(IReadOnlyList<Vector3> points)
    {
        var men = new List<CartelGoon>();
        if (Pool is not { } pool) return men;
        var called = pool.SpawnMultipleGoons(points[0], Math.Min(points.Count, pool.UnspawnedGoonCount), true);
        for (var i = 0; i < called.Count; i++)
        {
            var man = called[i];
            if (man == null) continue;
            // Their own timetable leads to a door of Hyland Point.
            man.Behaviour.GetBehaviour("Follow Schedule")?.Disable();
            man.Movement.Warp(points[i]);
            men.Add(man);
        }
        return men;
    }

    /// <summary>About once a second.</summary>
    /// <returns>Whether an ambush has just ended, and how.</returns>
    public (bool Over, bool Won) Update()
    {
        SeeOff();
        _fighting.RemoveAll(IsGone);
        if (_fighting.Count == 0)
        {
            var over = _target != null;
            _target = null;
            return (over, false);
        }
        var won = _fighting.All(m => !m.IsConscious);
        var fought = _fighting.Any(m => m.IsConscious && m.Behaviour.CombatBehaviour.Active);
        if (fought) _quietSince = 0f;
        else if (_quietSince == 0f) _quietSince = Time.time;
        var lost = _target == null || !_target.Health.IsAlive || _target.IsArrested || !TownWorld.IsInside(_target.PlayerBasePosition);
        if (!won && !lost && (fought || Time.time < _quietSince + GaveUpSeconds)) return (false, false);
        Dismiss(_fighting);
        _target = null;
        return (true, won);
    }

    /// <summary>Two men at the sides of the boss, or none.</summary>
    public void Escort(Vector3 boss, Vector3 facing, bool there)
    {
        _escort.RemoveAll(IsGone);
        if (!there)
        {
            Dismiss(_escort);
            return;
        }
        if (_escort.Count > 0 || Pool is not { } pool || pool.UnspawnedGoonCount < 2) return;
        var side = Vector3.Cross(Vector3.up, facing).normalized;
        var points = new List<Vector3>();
        foreach (var way in new[] { -1f, 1f })
            if (NavMesh.SamplePosition(boss + side * way * 1.7f - facing * 0.8f, out var hit, 1.5f, NavMesh.AllAreas)) points.Add(hit.position);
        if (points.Count == 0) return;
        foreach (var man in Call(points))
        {
            man.Behaviour.CombatBehaviour.SetDefaultWeapon(null);
            man.Movement.FaceDirection(facing, 0f);
            _escort.Add(man);
        }
    }

    private void Dismiss(List<CartelGoon> men)
    {
        foreach (var man in men)
        {
            if (man.IsConscious) man.Behaviour.CombatBehaviour.Disable_Networked(null);
            _leaving.Add(man);
        }
        men.Clear();
    }

    /// <summary>They walk away and are gone when nobody looks. Whoever is on the ground stays there until everybody has left.</summary>
    private void SeeOff()
    {
        _leaving.RemoveAll(IsGone);
        foreach (var man in _leaving.ToList())
        {
            var at = man.Movement.FootPosition;
            if (!man.IsConscious)
            {
                // Back on his feet he goes home by himself, as the game does in the morning.
                if (!GameApi.AnyPlayer(p => Vector3.Distance(p, at) < LongAway)) man.Health.Revive();
            }
            else if (man.Behaviour.CombatBehaviour.Active) continue;
            else if (!TownOfficers.IsSeen(at)) man.Despawn();
            else if (!man.Movement.IsMoving)
            {
                var far = GangPlan.Ambushes.OrderByDescending(a => Vector3.Distance(TownWorld.ToWorld(new System.Numerics.Vector3(a.At.X, 0f, a.At.Y)), at)).First().At;
                man.Movement.SetDestination(TownWorld.ToWorld(new System.Numerics.Vector3(far.X, 0f, far.Y)));
            }
        }
    }

    private static bool IsGone(CartelGoon man) => man == null || !man.IsGoonSpawned;

    /// <summary>Everybody gone, at once.</summary>
    public void Clear(bool worldIsOpen)
    {
        if (worldIsOpen)
            foreach (var man in _fighting.Concat(_leaving).Concat(_escort).Where(m => !IsGone(m)).ToList())
                if (man.IsConscious) man.Despawn();
                else man.Health.Revive();
        _fighting.Clear();
        _leaving.Clear();
        _escort.Clear();
        _target = null;
    }

    public string Describe() => $"target {(_target == null ? "nobody" : _target.PlayerName)}, free {Pool?.UnspawnedGoonCount}; " + string.Join("; ", _fighting.Select(m => ("fights", m)).Concat(_leaving.Select(m => ("leaves", m))).Concat(_escort.Select(m => ("escort", m)))
        .Where(x => x.m != null).Select(x => $"{x.Item1} {x.m.Movement.FootPosition - TownWorld.Origin} health {x.m.Health.Health:0} active {x.m.Behaviour.activeBehaviour?.Name}"));
}
