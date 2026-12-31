using System.Numerics;

namespace GrossetoMod.Core.Map;

/// <summary>Where an officer stands to keep an eye on the door of a place for sale: across the street, with nothing in between.</summary>
public static class Lookouts
{
    private const float Nearest = 6f, Farthest = 13f, Best = 9f, Room = 0.6f, FromThings = 2.2f, FromPlaces = 2.5f;
    /// <summary>The ground a van needs in front of a loading dock.</summary>
    private const float VanLong = 14f, VanHalf = 2.6f;

    private static Vector2 Flat(Vector3 p) => new(p.X, p.Z);

    public static string NameOf(string code) => code + ", lookout";

    public static bool InTheWayOfVans(IEstate estate, Vector2 at)
    {
        var outwards = Vector2.Normalize(Flat(estate.Front.Out));
        return estate.Docks.Any(dock =>
        {
            var from = at - Flat(dock);
            var away = Vector2.Dot(from, outwards);
            return away is > -1f and < VanLong && (from - outwards * away).Length() < VanHalf;
        });
    }

    /// <summary>At the end of the town, when everything stands in its place.</summary>
    internal static void Add(MapMesh mesh, IEnumerable<IEstate> estates)
    {
        var all = estates.ToList();
        var near = new List<Vector3>();
        for (var i = 0; i + 2 < mesh.Solid.Count; i += 3)
            // Large triangles have their corners far away: those are the ground, which stops nobody.
            if (all.Any(e => Enumerable.Range(0, 3).Any(k => Vector3.Distance(mesh.Solid[i + k], e.Doorstep) < 45f)))
                near.AddRange(new[] { mesh.Solid[i], mesh.Solid[i + 1], mesh.Solid[i + 2] });
        var taken = new Obstacles(near);
        foreach (var estate in all)
        {
            var (door, outwards) = (Flat(estate.Doorstep), Vector2.Normalize(Flat(estate.Front.Out)));
            var spots = from step in Enumerable.Range(-8, 17)
                        let angle = step * MathF.PI / 18f
                        let way = new Vector2(outwards.X * MathF.Cos(angle) - outwards.Y * MathF.Sin(angle), outwards.X * MathF.Sin(angle) + outwards.Y * MathF.Cos(angle))
                        from distance in Enumerable.Range(0, (int)((Farthest - Nearest) * 2) + 1).Select(i => Nearest + i * 0.5f)
                        // Not right in front, where people come and go.
                        orderby MathF.Abs(distance - Best) + (Math.Abs(step) < 3 ? 2f : 0f)
                        select (At: door + way * distance, way, distance);
            foreach (var (at, way, distance) in spots)
            {
                if (!Enumerable.Range(0, 8).All(i => taken.Free(at + new Vector2(MathF.Cos(i * MathF.PI / 4f), MathF.Sin(i * MathF.PI / 4f)) * Room))) continue;
                if (!Enumerable.Range(0, (int)(distance * 5f)).All(i => taken.Free(door + way * i * 0.2f))) continue;
                var spot = new Vector3(at.X, 0f, at.Y);
                if (all.Any(e => InTheWayOfVans(e, at))) continue;
                if (mesh.Props.Any(p => Vector3.Distance(p.At, spot) < FromThings) || mesh.Places.Any(p => Vector3.Distance(p.At, spot) < FromPlaces)) continue;
                // Whoever is posted turns their back on the direction of the place, as at the gates.
                mesh.Places.Add((NameOf(estate.Deed.Code), spot + Vector3.UnitY * 0.1f, MathF.Atan2(way.X, way.Y) * 180f / MathF.PI));
                break;
            }
        }
    }
}
