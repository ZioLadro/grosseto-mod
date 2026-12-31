using System.Numerics;
using static GrossetoMod.Core.Map.Shapes;

namespace GrossetoMod.Core.Map;

/// <summary>The hydrants of Hyland Point along the streets of Grosseto: against a wall, far from each other, out of everybody's way.</summary>
public static class Hydrants
{
    public const int Most = 14;
    public const float Apart = 34f;
    /// <summary>From its middle to the wall, and what stays free in front of it.</summary>
    private const float FromWall = 0.42f, Passage = 2f;
    private const float FromGates = 14f, FromPlaces = 3f, FromDoors = 1.7f, FromThings = 1.6f;

    /// <param name="taken">Yards, monuments, and where the police drive.</param>
    public static void Build(MapMesh mesh, MapLayout layout, Rampart rampart, Lots lots, Func<Vector2, bool> taken)
    {
        static Vector2 Flat(Vector3 p) => new(p.X, p.Z);
        var solid = new Obstacles(mesh.Solid);
        var doors = mesh.Doors.Select(d => Flat(d.At)).Concat(mesh.ShopDoors.Values.Select(d => Flat(d.At))).Concat(mesh.Fronts.Select(f => Flat(f.Door.At))).ToList();
        var walls = Graffiti.PaintWalls.All.Select(w => Flat(w.Stand)).ToList();
        var spots = new List<(Vector2 At, Vector2 Out)>();
        foreach (var lot in layout.Buildings)
            for (var i = 0; i < lot.Outline.Count; i++)
            {
                Vector2 a = lot.Outline[i], b = lot.Outline[(i + 1) % lot.Outline.Count], away = Outline.OutOf(lot.Outline, i);
                var length = (b - a).Length();
                if (length < 2f || lots.LooksOnto((a + b) / 2f + away * 0.5f) == Side.Blind) continue;
                for (var x = 0.7f; x < length - 0.7f; x += 0.8f)
                {
                    var at = Vector2.Lerp(a, b, x / length) + away * FromWall;
                    if (RealShops.StreetOf(layout, at) == null || rampart.Covers(at) || taken(at)) continue;
                    if (Enumerable.Range(1, 6).Any(k => !solid.Free(at + away * Passage * k / 6f) || lots.Occupied(at + away * Passage * k / 6f))) continue;
                    if (rampart.Passages.Any(g => Vector2.Distance(g.Middle(g.Length / 2f), at) < FromGates)) continue;
                    if (doors.Any(d => Vector2.Distance(d, at) < FromDoors) || walls.Any(w => Vector2.Distance(w, at) < FromPlaces)) continue;
                    if (mesh.Places.Any(p => Vector2.Distance(Flat(p.At), at) < FromPlaces) || mesh.Props.Any(p => Vector2.Distance(Flat(p.At), at) < FromThings + MapMesh.SizeOf(p.Kind).Length() / 2f)) continue;
                    spots.Add((at, away));
                }
            }
        // The first one near the square, then always the farthest from the others.
        var chosen = new List<Vector2>();
        while (chosen.Count < Most && spots.Count > 0)
        {
            var (at, away) = chosen.Count == 0 ? spots.MinBy(s => s.At.Length()) : spots.MaxBy(s => chosen.Min(c => Vector2.Distance(c, s.At)));
            if (chosen.Count > 0 && chosen.Min(c => Vector2.Distance(c, at)) < Apart) break;
            chosen.Add(at);
            mesh.Place(Prop.Hydrant, Ground(at), MathF.Atan2(away.X, away.Y) * 180f / MathF.PI, true);
        }
    }
}
