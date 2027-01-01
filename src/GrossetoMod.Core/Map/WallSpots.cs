using System.Numerics;

namespace GrossetoMod.Core.Map;

/// <summary>Places along the streets for something that stands against a wall, out of everybody's way.</summary>
public static class WallSpots
{
    /// <summary>What stays free in front of it.</summary>
    private const float Passage = 2f;
    private const float FromGates = 14f, FromPlaces = 3f, FromDoors = 1.7f, FromThings = 1.6f;

    /// <param name="taken">Yards, monuments, and where the police drive.</param>
    /// <param name="fromWall">From its middle to the wall.</param>
    /// <param name="half">Half of its width.</param>
    /// <param name="style">How the ordinary houses are built, for what must not stand in front of their doors and windows.</param>
    public static List<(Vector2 At, Vector2 Out)> Find(MapMesh mesh, MapLayout layout, Rampart rampart, Lots lots, Func<Vector2, bool> taken, float fromWall, float half = 0f, Func<MapLayout.Lot, HouseStyle?>? style = null)
    {
        static Vector2 Flat(Vector3 p) => new(p.X, p.Z);
        var solid = new Obstacles(mesh.Solid);
        var doors = mesh.Doors.Select(d => Flat(d.At)).Concat(mesh.ShopDoors.Values.Select(d => Flat(d.At))).Concat(mesh.Fronts.Select(f => Flat(f.Door.At))).ToList();
        var walls = Graffiti.PaintWalls.All.Select(w => Flat(w.Stand)).ToList();
        var across = half > 0f ? new[] { 0f, -half, half } : new[] { 0f };
        var spots = new List<(Vector2 At, Vector2 Out)>();
        foreach (var lot in layout.Buildings)
            for (var i = 0; i < lot.Outline.Count; i++)
            {
                Vector2 a = lot.Outline[i], b = lot.Outline[(i + 1) % lot.Outline.Count], away = Outline.OutOf(lot.Outline, i);
                var length = (b - a).Length();
                if (length < 2f || lots.LooksOnto((a + b) / 2f + away * 0.5f) == Side.Blind) continue;
                var along = (b - a) / length;
                var bays = style?.Invoke(lot) is { } house ? TownHouse.Bays(length, house) : 0;
                var places = bays > 0 ? Enumerable.Range(1, bays - 1).Select(k => k * length / bays) : Enumerable.Range(0, (int)(length / 0.8f) + 1).Select(k => 0.7f + k * 0.8f).Where(x => x < length - 0.7f);
                foreach (var x in places)
                {
                    var at = Vector2.Lerp(a, b, x / length) + away * fromWall;
                    if (RealShops.StreetOf(layout, at) == null || rampart.Covers(at) || taken(at)) continue;
                    if (across.Any(s => Enumerable.Range(1, 6).Any(k => at + along * s + away * Passage * k / 6f is var p && (!solid.Free(p) || lots.Occupied(p))))) continue;
                    if (rampart.Passages.Any(g => Vector2.Distance(g.Middle(g.Length / 2f), at) < FromGates)) continue;
                    if (doors.Any(d => Vector2.Distance(d, at) < FromDoors + half) || walls.Any(w => Vector2.Distance(w, at) < FromPlaces)) continue;
                    if (mesh.Places.Any(p => Vector2.Distance(Flat(p.At), at) < FromPlaces) || mesh.Props.Any(p => Vector2.Distance(Flat(p.At), at) < FromThings + half + MapMesh.SizeOf(p.Kind).Length() / 2f)) continue;
                    // It would hide the posters, those on boards of their own too.
                    if (half > 0f && mesh.Pictures.Any(p => Math.Min(p.A.Y, p.C.Y) < 2f && Vector2.Distance(Flat((p.A + p.C) / 2f), at) < half + 0.8f)) continue;
                    spots.Add((at, away));
                }
            }
        return spots;
    }

    /// <summary>The first one near the square, then always the farthest from the others.</summary>
    public static IEnumerable<(Vector2 At, Vector2 Out)> Spread(IReadOnlyCollection<(Vector2 At, Vector2 Out)> spots, int most, float apart)
    {
        var chosen = new List<Vector2>();
        while (chosen.Count < most && spots.Count > 0)
        {
            var next = chosen.Count == 0 ? spots.MinBy(s => s.At.Length()) : spots.MaxBy(s => chosen.Min(c => Vector2.Distance(c, s.At)));
            if (chosen.Count > 0 && chosen.Min(c => Vector2.Distance(c, next.At)) < apart) yield break;
            chosen.Add(next.At);
            yield return next;
        }
    }
}
