using System.Numerics;
using static GrossetoMod.Core.Map.Shapes;

namespace GrossetoMod.Core.Map;

/// <summary>What lies on the ground: streets, paths, squares and gardens, in thin layers from the lowest to the highest.</summary>
public static class Streets
{
    private const float Green = 0.006f, Curb = 0.012f, Path = 0.015f, Lane = 0.018f, Square = 0.024f;

    public static void Build(MapMesh mesh, MapLayout layout, Rampart rampart, Lots lots)
    {
        bool InTown(Vector2 p) => Outline.Contains(layout.OuterWall, p);
        foreach (var green in layout.Greens)
        {
            // The big park runs all around the walls: that ground is already green.
            if (Outline.Area(green.Outline) > 2500f || !InTown(Outline.Center(green.Outline)) || rampart.Covers(Outline.Center(green.Outline))) continue;
            TownHouse.Cap(mesh, green.Outline, Green, Paint.Grass, true);
        }
        foreach (var street in layout.Streets)
        {
            if (street.Foot)
            {
                Strip(mesh, street.Line, Math.Max(1.5f, street.Width), Path, Paint.Gravel, p => !InTown(p) && !rampart.Covers(p), -0.05f);
                Strip(mesh, street.Line, Math.Max(1.5f, street.Width), Curb, Paint.Gravel, rampart.IsOnTop, Rampart.Height, true);
                Strip(mesh, street.Line, Math.Max(1.5f, street.Width), Curb, Paint.PaleStrip, p => InTown(p) && !rampart.Covers(p), 0f);
                continue;
            }
            // All the borders lie under all the lanes, so crossings come out clean.
            Strip(mesh, street.Line, street.Width + 0.5f, Curb, Paint.PaleStrip, InTown, 0f);
            Strip(mesh, street.Line, street.Width, Lane, Paint.Lane, InTown, 0f);
            Strip(mesh, street.Line, street.Width + 0.5f, Curb, Paint.Stone, p => !InTown(p), -0.05f);
            Strip(mesh, street.Line, street.Width, Lane, Paint.Asphalt, p => !InTown(p), -0.05f);
        }
        foreach (var square in layout.Squares.Where(s => !rampart.Covers(Outline.Center(s.Outline)) && InTown(Outline.Center(s.Outline))))
            TownHouse.Cap(mesh, square.Outline, Square, square.Name == "Piazza Dante" ? Paint.Paving : Paint.Platform, true);
    }

    public static float Distance(Vector2 p, IReadOnlyList<Vector2> line) => Vector2.Distance(Nearest(p, line), p);

    /// <summary>The point of the line closest to another.</summary>
    public static Vector2 Nearest(Vector2 p, IReadOnlyList<Vector2> line) => Enumerable.Range(0, line.Count - 1).Select(i =>
    {
        Vector2 a = line[i], b = line[i + 1];
        var t = Math.Clamp(Vector2.Dot(p - a, b - a) / Math.Max(1e-6f, (b - a).LengthSquared()), 0f, 1f);
        return a + (b - a) * t;
    }).MinBy(q => Vector2.DistanceSquared(q, p));

    /// <summary>A ribbon on the ground, only where it is wanted.</summary>
    private static void Strip(MapMesh mesh, IReadOnlyList<Vector2> line, float width, float y, uint color, Func<Vector2, bool> wanted, float ground, bool within = false)
    {
        var points = new List<Vector2>();
        for (var i = 0; i + 1 < line.Count; i++)
        {
            var steps = Math.Max(1, (int)((line[i + 1] - line[i]).Length() / 2.5f));
            for (var k = 0; k < steps; k++) points.Add(Vector2.Lerp(line[i], line[i + 1], k / (float)steps));
        }
        points.Add(line[^1]);
        points = points.Where((p, i) => i == 0 || Vector2.Distance(p, points[i - 1]) > 0.02f).ToList();
        if (within)
            for (var i = points.Count - 2; i >= 0; i--)
            {
                var (from, to, first) = (points[i], points[i + 1], wanted(points[i]));
                if (first == wanted(to)) continue;
                // End exactly at the edge, not half a step past it.
                for (var k = 0; k < 10; k++)
                {
                    var half = (from + to) / 2f;
                    if (wanted(half) == first) from = half; else to = half;
                }
                points.Insert(i + 1, first ? from : to);
            }
        if (points.Count < 2) return;
        // Two edges with the same corners as the line: ends cut square.
        Vector2 End(int a, int b)
        {
            var d = Vector2.Normalize(points[b] - points[a]);
            return new Vector2(d.Y, -d.X);
        }
        var right = Rampart.Slide(points, width / 2f, End(0, 1), End(points.Count - 2, points.Count - 1));
        var left = Rampart.Slide(points, -width / 2f, End(0, 1), End(points.Count - 2, points.Count - 1));
        // On the walls a path may not stick out over the edge.
        if (within)
            for (var i = 0; i < points.Count; i++)
                foreach (var edge in new[] { right, left })
                    for (var k = 0; k < 10 && !wanted(edge[i]); k++) edge[i] = Vector2.Lerp(edge[i], points[i], 0.2f);
        // A run of wanted pieces on a straight line becomes one face.
        for (var i = 0; i + 1 < points.Count;)
        {
            if (!wanted((points[i] + points[i + 1]) / 2f)) { i++; continue; }
            var last = i + 1;
            var direction = Vector2.Normalize(points[last] - points[i]);
            while (last + 1 < points.Count && Vector2.Dot(Vector2.Normalize(points[last + 1] - points[last]), direction) > 0.9999f && !within && wanted((points[last] + points[last + 1]) / 2f)) last++;
            Vector3 a = Ground(right[i], ground + y), b = Ground(right[last], ground + y), c = Ground(left[last], ground + y), d = Ground(left[i], ground + y);
            mesh.Face(Vector3.UnitY, color, a, b, c);
            mesh.Face(Vector3.UnitY, color, a, c, d);
            i = last;
        }
    }
}
