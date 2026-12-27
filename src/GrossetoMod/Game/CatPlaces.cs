using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.Property;
using UnityEngine;
using UnityEngine.AI;

namespace GrossetoMod.Game;

/// <summary>Where cats can walk, and where strays and runaways wait when the old town is switched off.</summary>
internal static class CatPlaces
{
    public static bool TryWalkable(Vector3 wanted, float reach, out Vector3 point)
    {
        point = wanted;
        if (!GameApi.TryGetNpcAgentType(out var type)) return false;
        if (!NavMesh.SamplePosition(wanted, out var hit, reach, new NavMeshQueryFilter { agentTypeID = type, areaMask = NavMesh.AllAreas })) return false;
        point = hit.position;
        return true;
    }

    /// <summary>Points to wander between: indoors if characters can walk there, otherwise around the entrance.</summary>
    public static (List<Vector3> points, bool indoors) Around(Property property)
    {
        var entry = property.SpawnPoint != null ? property.SpawnPoint.position : property.transform.position;
        var wanted = new List<Vector3>();
        if (property.InteriorSpawnPoint != null) wanted.Add(property.InteriorSpawnPoint.position);
        for (var i = 0; property.EmployeeIdlePoints != null && i < property.EmployeeIdlePoints.Length; i++)
            if (property.EmployeeIdlePoints[i] != null) wanted.Add(property.EmployeeIdlePoints[i].position);
        for (var i = 0; property.Grids != null && i < property.Grids.Count; i++)
        {
            var tiles = property.Grids[i] == null ? null : property.Grids[i].Tiles;
            var step = tiles == null ? 1 : Math.Max(1, tiles.Count / 12);
            for (var t = 0; tiles != null && t < tiles.Count; t += step)
                if (tiles[t] != null) wanted.Add(tiles[t].transform.position);
        }
        var inside = new List<Vector3>();
        foreach (var place in wanted)
            if (TryWalkable(place, 0.6f, out var point) && Math.Abs(point.y - place.y) < 0.5f && property.DoBoundsContainPoint(point + Vector3.up * 0.3f)
                && (inside.Count == 0 || Connected(inside[0], point))) inside.Add(point);
        if (inside.Count >= 3) return (inside, true);

        var outside = new List<Vector3>();
        var start = TryWalkable(entry, 4f, out var near) ? near : entry;
        foreach (var distance in new[] { 1.5f, 3f, 5f })
            for (var i = 0; i < 8; i++)
                if (TryWalkable(start + Quaternion.Euler(0f, i * 45f, 0f) * Vector3.forward * distance, 1f, out var point)
                    && Math.Abs(point.y - start.y) < 1f && !property.DoBoundsContainPoint(point + Vector3.up * 0.3f) && Connected(start, point)) outside.Add(point);
        return (outside, false);
    }

    /// <summary>A heater, lamp or oven to sleep next to.</summary>
    public static Vector3? WarmSpot(Property property)
    {
        var warm = new[] { "light", "lamp", "oven", "cauldron", "heater", "burner", "drying" };
        var items = property.BuildableItems;
        var found = new List<Vector3>();
        for (var i = 0; items != null && i < items.Count; i++)
        {
            var id = items[i] == null || items[i].ItemInstance == null ? "" : items[i].ItemInstance.ID.ToLowerInvariant();
            if (warm.Any(id.Contains) && TryWalkable(items[i].transform.position, 1.5f, out var point) && Math.Abs(point.y - items[i].transform.position.y) < 1.2f) found.Add(point);
        }
        return found.Count == 0 ? null : found[UnityEngine.Random.Range(0, found.Count)];
    }

    /// <summary>The game's own delivery points of a region that can be walked to, as stable ids.</summary>
    public static List<string> Spots(EMapRegion region)
    {
        var result = new List<string>();
        foreach (var (id, _, position, where) in All())
            if (where == region && TryWalkable(position, 2f, out _)) result.Add(id);
        return result.OrderBy(id => id, StringComparer.Ordinal).ToList();
    }

    public static bool TrySpot(string id, out string name, out Vector3 position)
    {
        foreach (var spot in All())
        {
            if (spot.id != id) continue;
            name = spot.name;
            TryWalkable(spot.position, 2f, out position);
            return true;
        }
        (name, position) = ("", default);
        return false;
    }

    private static IEnumerable<(string id, string name, Vector3 position, EMapRegion region)> All()
    {
        var regions = Singleton<Map>.InstanceExists ? Singleton<Map>.Instance.Regions : null;
        for (var r = 0; regions != null && r < regions.Length; r++)
        {
            var spots = regions[r]?.RegionDeliveryLocations;
            for (var i = 0; spots != null && i < spots.Length; i++)
                if (spots[i] != null && !string.IsNullOrEmpty(spots[i].StaticGUID))
                    yield return (spots[i].StaticGUID, spots[i].Name, spots[i].CustomerStandPoint != null ? spots[i].CustomerStandPoint.position : spots[i].transform.position, regions[r].Region);
        }
    }

    public static bool Connected(Vector3 from, Vector3 to)
    {
        GameApi.TryGetNpcAgentType(out var type);
        var path = new NavMeshPath();
        return NavMesh.CalculatePath(from, to, new NavMeshQueryFilter { agentTypeID = type, areaMask = NavMesh.AllAreas }, path) && path.status == NavMeshPathStatus.PathComplete;
    }
}
