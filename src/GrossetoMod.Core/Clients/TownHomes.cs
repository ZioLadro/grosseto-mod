using System.Numerics;
using GrossetoMod.Core.Map;

namespace GrossetoMod.Core.Clients;

/// <summary>Gives each client a front door of the town.</summary>
public static class TownHomes
{
    /// <summary>Two neighbours never share a doorstep.</summary>
    private const float Apart = 3f;

    public static IReadOnlyDictionary<string, MapMesh.Door> Assign(MapMesh map, IEnumerable<ClientProfile> clients)
    {
        // Not blocked by a car or a bin.
        var free = map.Doors.Where(d => map.Props.All(p => Vector3.Distance(p.At, d.At + d.Out) > 1.6f)).ToList();
        var homes = new Dictionary<string, MapMesh.Door>();
        foreach (var client in clients)
        {
            var near = map.Places.FirstOrDefault(p => p.Name == client.Home);
            if (near.Name == null) throw new FormatException($"clients.json: '{client.Id}' lives near an unknown place, '{client.Home}'");
            var door = free.Where(d => homes.Values.All(h => Vector3.Distance(h.At, d.At) > Apart)).OrderBy(d => Vector3.DistanceSquared(d.At, near.At)).FirstOrDefault(d => IsWayClear(map, d));
            homes[client.Id] = door ?? throw new InvalidOperationException("no front door left");
        }
        return homes;
    }

    /// <summary>Whether one can walk straight from the doorstep to the street: some doors are behind a wall.</summary>
    private static bool IsWayClear(MapMesh map, MapMesh.Door door)
    {
        var from = door.At + door.Out * 0.6f;
        var way = door.Street - from;
        if (way.Length() < 0.1f) return true;
        var side = Vector3.Normalize(Vector3.Cross(way, Vector3.UnitY)) * 0.45f;
        foreach (var height in new[] { 0.35f, 1f })
            foreach (var shift in new[] { -side, Vector3.Zero, side })
                for (var i = 0; i + 2 < map.Solid.Count; i += 3)
                    if (Crosses(from + shift + Vector3.UnitY * height, way, map.Solid[i], map.Solid[i + 1], map.Solid[i + 2])) return false;
        return true;
    }

    /// <summary>Whether a segment goes through a triangle, from either side.</summary>
    private static bool Crosses(Vector3 from, Vector3 way, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 ab = b - a, ac = c - a;
        var p = Vector3.Cross(way, ac);
        var facing = Vector3.Dot(ab, p);
        if (MathF.Abs(facing) < 1e-6f) return false;
        var t = from - a;
        var u = Vector3.Dot(t, p) / facing;
        if (u is < 0f or > 1f) return false;
        var q = Vector3.Cross(t, ab);
        var v = Vector3.Dot(way, q) / facing;
        if (v < 0f || u + v > 1f) return false;
        return Vector3.Dot(ac, q) / facing is >= 0f and <= 1f;
    }

    /// <summary>Where a client stands at a place: around it, each on their own side, or friends would stand in one another.</summary>
    public static Vector3 Spot(MapMesh map, string placeName, int clientNumber)
    {
        var place = map.Places.First(p => p.Name == placeName).At;
        // The way sunflowers place their seeds: never two in line.
        var angle = clientNumber * 2.4f;
        var away = 0.95f * MathF.Sqrt(clientNumber + 1);
        return place + new Vector3(MathF.Cos(angle) * away, 0f, MathF.Sin(angle) * away);
    }
}
