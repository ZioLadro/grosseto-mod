using Il2CppScheduleOne.Building.Doors;
using Il2CppScheduleOne.Property;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>Finds where a visitor can stand outside a property, and where to come from.</summary>
internal static class Doorstep
{
    /// <summary>False if no walkable point was found near the property's entrance.</summary>
    public static bool TryFind(Property property, NavMeshAgent agent, IReadOnlyList<Vector3> taken, out Vector3 spot, out Vector3 lookAt, out string source)
    {
        var entry = property.SpawnPoint != null ? property.SpawnPoint.position : property.transform.position;
        var doors = Object.FindObjectsOfType<PropertyDoorController>()
            .Where(d => d.Property != null && d.Property.PropertyCode == property.PropertyCode)
            .Where(d => d.ExteriorIntObjs != null && d.ExteriorIntObjs.Length > 0 && d.ExteriorIntObjs[0] != null)
            .OrderBy(d => Vector3.Distance(d.transform.position, entry));
        foreach (var door in doors)
        {
            var outside = door.ExteriorIntObjs[0].transform.position;
            var inside = door.InteriorIntObjs != null && door.InteriorIntObjs.Length > 0 && door.InteriorIntObjs[0] != null
                ? door.InteriorIntObjs[0].transform.position
                : door.transform.position;
            if (!TryAround(property, agent, taken, outside, inside, out spot)) continue;
            lookAt = outside;
            source = $"door {door.name}";
            return true;
        }
        lookAt = property.InteriorSpawnPoint != null ? property.InteriorSpawnPoint.position : property.transform.position;
        source = "spawn point";
        if (TryAround(property, agent, taken, entry, property.transform.position, out spot)) return true;
        source = "NPC spawn point";
        return property.NPCSpawnPoint != null
            && TryAround(property, agent, taken, property.NPCSpawnPoint.position, property.transform.position, out spot);
    }

    /// <summary>A point some way off with a complete path to the door, out of the player's reach.</summary>
    /// <param name="longest">Metres on foot. Among the houses the way can be twice the distance: a longer one is only the last resort.</param>
    public static bool TryFindStart(NavMeshAgent agent, Vector3 door, Vector3 player, float longest, out Vector3 start)
    {
        var shortest = float.MaxValue;
        var best = door;
        var path = new NavMeshPath();
        var turn = UnityEngine.Random.Range(0f, 360f);
        foreach (var distance in new[] { 45f, 32f, 22f })
            for (var i = 0; i < 12; i++)
            {
                var direction = Quaternion.Euler(0f, turn + i * 30f, 0f) * Vector3.forward;
                if (!TrySample(agent, door + direction * distance, 6f, out start)) continue;
                if (Math.Abs(start.y - door.y) > 5f || Vector3.Distance(start, player) < 18f) continue;
                if (!NavMesh.CalculatePath(start, door, Filter(agent), path) || path.status != NavMeshPathStatus.PathComplete) continue;
                var way = LengthOf(path);
                if (way <= longest) return true;
                if (way >= shortest) continue;
                shortest = way;
                best = start;
            }
        start = best;
        return shortest < float.MaxValue;
    }

    private static float LengthOf(NavMeshPath path)
    {
        var length = 0f;
        var corners = path.corners;
        for (var i = 1; i < corners.Length; i++) length += Vector3.Distance(corners[i - 1], corners[i]);
        return length;
    }

    private static bool TryAround(Property property, NavMeshAgent agent, IReadOnlyList<Vector3> taken, Vector3 center, Vector3 inside, out Vector3 spot)
    {
        spot = default;
        var best = -1f;
        foreach (var distance in new[] { 1.1f, 2f, 3.5f })
        {
            for (var i = 0; i < 12; i++)
            {
                var wanted = center + Quaternion.Euler(0f, i * 30f, 0f) * Vector3.forward * distance;
                if (!TrySample(agent, wanted, 1.2f, out var point) || Math.Abs(point.y - center.y) > 2.5f) continue;
                if (taken.Any(t => Vector3.Distance(t, point) < 1.4f)) continue;
                if (property.DoBoundsContainPoint(point + Vector3.up * 0.5f)) continue;
                var away = Vector3.Distance(point, inside);
                if (away <= best) continue;
                best = away;
                spot = point;
            }
            if (best >= 0f) return true;
        }
        return false;
    }

    private static bool TrySample(NavMeshAgent agent, Vector3 wanted, float reach, out Vector3 point)
    {
        var found = NavMesh.SamplePosition(wanted, out var hit, reach, Filter(agent));
        point = hit.position;
        return found;
    }

    private static NavMeshQueryFilter Filter(NavMeshAgent agent) =>
        new() { agentTypeID = agent.agentTypeID, areaMask = agent.areaMask };
}
