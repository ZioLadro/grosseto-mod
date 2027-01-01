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
/// the meeting, or for a walk on the walls at night. The game shows them to everybody and never saves them. Host only.
/// </summary>
internal sealed class GangCrew
{
    private const int Fewest = 2, Most = 4;
    private const float Near = 8f, Far = 15f, PoliceMeters = 15f, LongAway = 40f, GaveUpSeconds = 12f;
    /// <summary>From this rank on, somebody may have a gun: the game's own rule.</summary>
    private const int Armed = 3;
    /// <summary>Above this, in metres, one is on top of the walls.</summary>
    private const float Up = 3f;
    /// <summary>How far the men who walk the walls see, and somebody who crouches.</summary>
    private const float Sight = 18f, SightLow = 8f;

    /// <summary>Metres between two patrols when one comes out.</summary>
    private const float Apart = 120f;

    private sealed class Group
    {
        public readonly List<CartelGoon> Men = new();
        /// <summary>The next of <see cref="GangPlan.Rounds"/>, and which way round.</summary>
        public int Next, Way = 1;
    }

    private readonly List<CartelGoon> _fighting = new(), _leaving = new(), _escort = new();
    private readonly Group[] _patrols = Enumerable.Range(0, GangPlan.Patrols).Select(_ => new Group()).ToArray();
    /// <summary>The patrol that is fighting, if it is one.</summary>
    private int? _walking;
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
            foreach (var (name, spot, onWalls) in GangPlan.Ambushes)
            {
                if (onWalls != at.y - TownWorld.Origin.y > Up || System.Numerics.Vector2.Distance(here, spot) > GangPlan.Reach || PoliceNear(at)) continue;
                var points = Hidden(player.PlayerBasePosition, UnityEngine.Random.Range(Fewest, Most + 1), Near, Far);
                if (points.Count < Fewest) continue;
                Attack(player, Call(points), shout, rank);
                _walking = null;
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

    /// <summary>Round the corner or behind the players' backs, with a way to get there.</summary>
    internal static List<Vector3> Hidden(Vector3 at, int count, float near, float far)
    {
        var found = new List<Vector3>();
        if (!GameApi.TryGetNpcAgentType(out var kind)) return found;
        var filter = new NavMeshQueryFilter { agentTypeID = kind, areaMask = NavMesh.AllAreas };
        if (!NavMesh.SamplePosition(at, out var feet, 2f, filter)) return found;
        var turn = UnityEngine.Random.Range(0f, 360f);
        for (var i = 0; i < 48 && found.Count < count; i++)
        {
            var wanted = at + Quaternion.Euler(0f, turn + i * 137.5f, 0f) * Vector3.forward * Mathf.Lerp(near, far, i / 47f);
            if (!NavMesh.SamplePosition(wanted, out var hit, 1.5f, filter) || Mathf.Abs(hit.position.y - at.y) > 1.5f || EstateProperty.Indoors(hit.position)) continue;
            if (Seen(hit.position) || found.Any(p => Vector3.Distance(p, hit.position) < 1.2f)) continue;
            var path = new NavMeshPath();
            // A long way round would be an ambush that arrives late.
            if (!NavMesh.CalculatePath(hit.position, feet.position, filter, path) || path.status != NavMeshPathStatus.PathComplete || Length(path) > far * 2.5f) continue;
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

    private void Attack(Player target, IReadOnlyList<CartelGoon> men, string shout, int rank)
    {
        if (men.Count == 0) return;
        Arm(men, rank);
        foreach (var man in men.Where(m => m.IsConscious)) man.Behaviour.CombatBehaviour.SetTargetAndEnable_Server(target.NetworkObject);
        if (men.FirstOrDefault(m => m.IsConscious) is { } first)
        {
            first.DialogueHandler.ShowRawWorldspaceText(shout, 5f);
            first.PlayVO(EVOLineType.Angry, true);
        }
        _target = target;
        _quietSince = 0f;
        _fighting.AddRange(men);
    }

    /// <summary>One gun at most, and only against somebody who has some experience.</summary>
    internal static void Arm(IReadOnlyList<Il2CppScheduleOne.NPCs.NPC> men, int rank)
    {
        var guns = rank >= Armed ? UnityEngine.Random.Range(0, 2) : 0;
        var blades = UnityEngine.Random.Range(1, 3);
        var arms = Object.FindObjectOfType<Ambush>(true);
        foreach (var man in men.Where(m => m.IsConscious))
        {
            var fight = man.Behaviour.CombatBehaviour;
            if (arms != null && guns-- > 0) fight.SetDefaultWeapon(arms.RangedWeapons[UnityEngine.Random.Range(0, arms.RangedWeapons.Length)]);
            else if (arms != null && blades-- > 0) fight.SetDefaultWeapon(arms.MeleeWeapons[UnityEngine.Random.Range(0, arms.MeleeWeapons.Length)]);
            else fight.SetDefaultWeapon(null);
        }
    }

    /// <summary>As many as there are, out of the player's sight.</summary>
    internal static List<CartelGoon> CallAround(Player player, int count)
    {
        var points = Hidden(player.PlayerBasePosition, count, Near, Far);
        return points.Count == 0 ? new List<CartelGoon>() : Call(points);
    }

    /// <summary>One man, in a place that nobody is looking at.</summary>
    internal static CartelGoon? CallOne(Vector3 at) =>
        Pool is { UnspawnedGoonCount: > 0 } && NavMesh.SamplePosition(at, out var hit, 2f, NavMesh.AllAreas) ? Call(new[] { hit.position }).FirstOrDefault() : null;

    /// <summary>He may finish what he is doing, then he goes like the others.</summary>
    internal void LetGo(CartelGoon man) => _leaving.Add(man);

    /// <summary>The two at the sides of the boss are somebody else's from now on.</summary>
    internal List<CartelGoon> TakeEscort()
    {
        var men = _escort.Where(m => !IsGone(m)).ToList();
        _escort.Clear();
        return men;
    }

    private static List<CartelGoon> Call(IReadOnlyList<Vector3> points)
    {
        var men = new List<CartelGoon>();
        if (Pool is not { } pool) return men;
        var called = pool.SpawnMultipleGoons(points[0], Math.Min(points.Count, pool.UnspawnedGoonCount), true);
        for (var i = 0; i < called.Count; i++)
        {
            if (called[i] is not { } man || man == null) continue;
            SendOut(man, points[i]);
            men.Add(man);
        }
        return men;
    }

    private static void SendOut(CartelGoon man, Vector3 at)
    {
        // Their own timetable leads to a door of Hyland Point.
        man.Behaviour.GetBehaviour("Follow Schedule")?.Disable();
        man.Movement.Warp(at);
        // The same men are used again and again: they would still go where they had been sent the last time.
        man.Movement.Stop();
        GangPockets.Fill(man, GangPockets.Man);
    }

    /// <summary>About once a second.</summary>
    /// <returns>Whether a fight has just ended, how, and with which patrol if it was with one.</returns>
    public (bool Over, bool Won, int? Patrol) Update()
    {
        SeeOff();
        _fighting.RemoveAll(IsGone);
        if (_fighting.Count == 0)
        {
            var over = _target != null;
            _target = null;
            return (over, false, _walking);
        }
        var won = _fighting.All(m => !m.IsConscious);
        var fought = _fighting.Any(m => m.IsConscious && m.Behaviour.CombatBehaviour.Active);
        if (fought) _quietSince = 0f;
        else if (_quietSince == 0f) _quietSince = Time.time;
        var lost = _target == null || !_target.Health.IsAlive || _target.IsArrested || !TownWorld.IsInside(_target.PlayerBasePosition);
        if (!won && !lost && (fought || Time.time < _quietSince + GaveUpSeconds)) return (false, false, _walking);
        Dismiss(_fighting);
        _target = null;
        return (true, won, _walking);
    }

    /// <summary>Small groups walk round on top of the walls and attack the first player they see, one group at a time.</summary>
    /// <param name="wanted">Whether a patrol is out now.</param>
    /// <returns>Whether one has just attacked.</returns>
    public bool Patrol(Func<int, bool> wanted, string shout, int rank)
    {
        var somebody = GameApi.AnyPlayer(TownWorld.IsInside);
        var attacks = false;
        for (var i = 0; i < _patrols.Length; i++) attacks |= Patrol(i, somebody && wanted(i), shout, rank);
        return attacks;
    }

    private bool Patrol(int number, bool wanted, string shout, int rank)
    {
        var group = _patrols[number];
        var men = group.Men;
        men.RemoveAll(IsGone);
        if (!wanted)
        {
            Dismiss(men);
            return false;
        }
        if (men.Count == 0)
        {
            if (Pool is not { } pool || GangMen.Of(number) is not { Count: > 0 } free || Elsewhere(group, free.Count) is not { } start) return false;
            for (var i = 0; i < free.Count; i++)
            {
                free[i].Spawn(pool, start[i]);
                SendOut(free[i], start[i]);
                men.Add(free[i]);
            }
            return false;
        }
        foreach (var man in men) GangPockets.Trade(man);
        // Whoever is attacked first does not wait to see somebody.
        var hit = men.Any(m => !m.IsConscious || m.Behaviour.CombatBehaviour.Active);
        if (Fighting)
        {
            if (!hit) Walk(group);
            return false;
        }
        if (Spotted(men, hit) is { } player)
        {
            Attack(player, men, shout, rank);
            men.Clear();
            _walking = number;
            return true;
        }
        if (hit) Dismiss(men);
        else Walk(group);
        return false;
    }

    /// <summary>Points next to each other, on the stretch of the walls nearest to the players where nobody would see them appear, away from the other patrols. The first goes towards the players, the others the same way round: they never bunch up.</summary>
    private List<Vector3>? Elsewhere(Group group, int count)
    {
        var others = _patrols.Where(p => p != group && p.Men.Count > 0).Select(p => p.Men[0].Movement.FootPosition).ToList();
        foreach (var (at, number) in GangPlan.Rounds.Select((name, i) => (At: PlaceOf(name), i)).OrderBy(r => NearestPlayer(r.At)))
        {
            if (NearestPlayer(at) < LongAway || TownOfficers.IsSeen(at) || others.Any(o => Vector3.Distance(o, at) < Apart)) continue;
            if (!NavMesh.SamplePosition(at, out var first, 2f, NavMesh.AllAreas)) continue;
            var points = new List<Vector3> { first.position };
            for (var turn = 0; turn < 8 && points.Count < count; turn++)
                if (NavMesh.SamplePosition(first.position + Quaternion.Euler(0f, turn * 45f, 0f) * Vector3.right * 1.5f, out var beside, 0.5f, NavMesh.AllAreas) && points.All(p => Vector3.Distance(p, beside.position) > 1f)) points.Add(beside.position);
            if (points.Count < count) continue;
            group.Way = _patrols.FirstOrDefault(p => p != group && p.Men.Count > 0) is { } ahead ? ahead.Way : NearestPlayer(PlaceOf(Round(number + 1))) < NearestPlayer(PlaceOf(Round(number - 1))) ? 1 : -1;
            group.Next = number + group.Way;
            return points;
        }
        return null;
    }

    private static string Round(int number) => GangPlan.Rounds[(number % GangPlan.Rounds.Count + GangPlan.Rounds.Count) % GangPlan.Rounds.Count];

    private static float NearestPlayer(Vector3 at)
    {
        var nearest = float.MaxValue;
        GameApi.AnyPlayer(p =>
        {
            nearest = Math.Min(nearest, Vector3.Distance(p, at));
            return false;
        });
        return nearest;
    }

    private static Vector3 PlaceOf(string name) => TownWorld.ToWorld(TownPlan.Map.Places.First(p => p.Name == name).At);

    private static void Walk(Group group)
    {
        var men = group.Men;
        var first = men[0].Movement;
        if (!first.IsMoving)
        {
            if (Vector3.Distance(PlaceOf(Round(group.Next)), first.FootPosition) < 5f) group.Next += group.Way;
            first.SetDestination(PlaceOf(Round(group.Next)));
        }
        // Behind him, each on one side.
        for (var i = 1; i < men.Count; i++)
            if (Vector3.Distance(men[i].Movement.FootPosition, first.FootPosition) > 2.5f) men[i].Movement.SetDestination(first.FootPosition - first.transform.forward * 1.3f + first.transform.right * (men.Count == 2 ? 0f : i == 1 ? -0.7f : 0.7f));
    }

    /// <summary>The player they see, or the nearest one if they have already been hit.</summary>
    private static Player? Spotted(List<CartelGoon> men, bool hit)
    {
        var players = Player.PlayerList;
        Player? nearest = null;
        var best = hit ? LongAway : Sight;
        for (var i = 0; i < players.Count; i++)
        {
            var player = players[i];
            if (hit ? player == null || !player.Health.IsAlive : !CanBeAttacked(player) || PoliceNear(player.PlayerBasePosition)) continue;
            foreach (var man in men.Where(m => m.IsConscious))
            {
                var away = Vector3.Distance(man.Movement.FootPosition, player.PlayerBasePosition);
                if (away >= best || !hit && (away > (player.Crouched ? SightLow : Sight) || !Sees(man, player))) continue;
                (nearest, best) = (player, away);
            }
        }
        // All on the ground before they could look around: it counts all the same.
        if (nearest == null && hit && men.All(m => !m.IsConscious)) nearest = Player.Local;
        return nearest;
    }

    private static bool Sees(CartelGoon man, Player player)
    {
        var eyes = man.Movement.FootPosition + Vector3.up * 1.6f;
        var chest = player.PlayerBasePosition + Vector3.up * 1.1f;
        return Vector3.Angle(chest - eyes, man.transform.forward) < 75f && !Physics.Linecast(eyes, chest, 1 << LayerMask.NameToLayer("Default"), QueryTriggerInteraction.Ignore);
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

    internal void Dismiss(List<CartelGoon> men)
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
                man.Movement.SetDestination(GangPlan.Rounds.Select(PlaceOf).OrderByDescending(p => Vector3.Distance(p, at)).First());
            }
        }
    }

    private static bool IsGone(CartelGoon man) => man == null || !man.IsGoonSpawned;

    /// <summary>Everybody gone, at once.</summary>
    public void Clear(bool worldIsOpen)
    {
        if (worldIsOpen)
            foreach (var man in _fighting.Concat(_leaving).Concat(_escort).Concat(_patrols.SelectMany(p => p.Men)).Where(m => !IsGone(m)).ToList())
                if (man.IsConscious) man.Despawn();
                else man.Health.Revive();
        _fighting.Clear();
        _leaving.Clear();
        _escort.Clear();
        foreach (var patrol in _patrols) patrol.Men.Clear();
        _target = null;
    }

    public string Describe() => $"target {(_target == null ? "nobody" : _target.PlayerName)}, free {Pool?.UnspawnedGoonCount}; " + string.Join("; ", _fighting.Select(m => ("fights", m)).Concat(_leaving.Select(m => ("leaves", m))).Concat(_escort.Select(m => ("escort", m))).Concat(_patrols.SelectMany((p, i) => p.Men.Select(m => ($"walks in {i}", m))))
        .Where(x => x.m != null).Select(x => $"{x.Item1} {x.m.Movement.FootPosition - TownWorld.Origin} health {x.m.Health.Health:0} has {GangPockets.Describe(x.m)} active {x.m.Behaviour.activeBehaviour?.Name}"));
}
