using System.Numerics;
using static GrossetoMod.Core.Map.Shapes;

namespace GrossetoMod.Core.Map;

/// <summary>What lies on the ground: streets, paths, squares and gardens, in thin layers from the lowest to the highest.</summary>
public static class Streets
{
    private const float Green = 0.006f, Curb = 0.012f, Lane = 0.018f, Square = 0.024f;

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
                Strip(mesh, street.Line, Math.Max(1.5f, street.Width), Lane, Paint.Gravel, p => !InTown(p) && !rampart.Covers(p), -0.05f);
                Strip(mesh, street.Line, Math.Max(1.5f, street.Width), Curb, Paint.Gravel, rampart.IsOnTop, Rampart.Height);
                Strip(mesh, street.Line, Math.Max(1.5f, street.Width), Curb, Paint.PaleStrip, p => InTown(p) && !rampart.Covers(p), 0f);
                continue;
            }
            // All the borders lie under all the lanes, so crossings come out clean.
            Strip(mesh, street.Line, street.Width + 0.5f, Curb, Paint.PaleStrip, InTown, 0f);
            Strip(mesh, street.Line, street.Width, Lane, Paint.Lane, InTown, 0f);
            Strip(mesh, street.Line, street.Width + 0.5f, Curb, Paint.Stone, p => !InTown(p), -0.05f);
            Strip(mesh, street.Line, street.Width, Lane, Paint.Asphalt, p => !InTown(p), -0.05f);
            Stones(mesh, street, p => InTown(p) && !rampart.Covers(p) && !lots.Occupied(p) && p.Length() > PiazzaDante.Reach);
        }
        foreach (var square in layout.Squares.Where(s => !rampart.Covers(Outline.Center(s.Outline)) && InTown(Outline.Center(s.Outline))))
            TownHouse.Cap(mesh, square.Outline, Square, square.Name == "Piazza Dante" ? Paint.Paving : Paint.Platform, true);
    }

    public static float Distance(Vector2 p, IReadOnlyList<Vector2> line) => Enumerable.Range(0, line.Count - 1).Min(i =>
    {
        Vector2 a = line[i], b = line[i + 1];
        var t = Math.Clamp(Vector2.Dot(p - a, b - a) / Math.Max(1e-6f, (b - a).LengthSquared()), 0f, 1f);
        return Vector2.Distance(a + (b - a) * t, p);
    });

    /// <summary>A ribbon on the ground, only where it is wanted.</summary>
    private static void Strip(MapMesh mesh, IReadOnlyList<Vector2> line, float width, float y, uint color, Func<Vector2, bool> wanted, float ground)
    {
        var points = new List<Vector2>();
        for (var i = 0; i + 1 < line.Count; i++)
        {
            var steps = Math.Max(1, (int)((line[i + 1] - line[i]).Length() / 2.5f));
            for (var k = 0; k < steps; k++) points.Add(Vector2.Lerp(line[i], line[i + 1], k / (float)steps));
        }
        points.Add(line[^1]);
        points = points.Where((p, i) => i == 0 || Vector2.Distance(p, points[i - 1]) > 0.02f).ToList();
        if (points.Count < 2) return;
        // Two edges with the same corners as the line: ends cut square.
        Vector2 End(int a, int b)
        {
            var d = Vector2.Normalize(points[b] - points[a]);
            return new Vector2(d.Y, -d.X);
        }
        var right = Rampart.Slide(points, width / 2f, End(0, 1), End(points.Count - 2, points.Count - 1));
        var left = Rampart.Slide(points, -width / 2f, End(0, 1), End(points.Count - 2, points.Count - 1));
        // A run of wanted pieces on a straight line becomes one face.
        for (var i = 0; i + 1 < points.Count;)
        {
            if (!wanted((points[i] + points[i + 1]) / 2f)) { i++; continue; }
            var last = i + 1;
            var direction = Vector2.Normalize(points[last] - points[i]);
            while (last + 1 < points.Count && Vector2.Dot(Vector2.Normalize(points[last + 1] - points[last]), direction) > 0.9999f && wanted((points[last] + points[last + 1]) / 2f)) last++;
            Vector3 a = Ground(right[i], ground + y), b = Ground(right[last], ground + y), c = Ground(left[last], ground + y), d = Ground(left[i], ground + y);
            mesh.Face(Vector3.UnitY, color, a, b, c);
            mesh.Face(Vector3.UnitY, color, a, c, d);
            i = last;
        }
    }

    /// <summary>Single stones that stand out: enough to give the ground some grain.</summary>
    private static void Stones(MapMesh mesh, MapLayout.Street street, Func<Vector2, bool> wanted) => mesh.At(Detail.Near, () =>
    {
        var random = new Random((int)(street.Id % 99991));
        for (var i = 0; i + 1 < street.Line.Count; i++)
        {
            Vector2 a = street.Line[i], b = street.Line[i + 1];
            var length = (b - a).Length();
            if (length < 0.1f) continue;
            var along = (b - a) / length;
            var side = new Vector2(along.Y, -along.X);
            var degrees = MathF.Atan2(along.X, along.Y) * 180f / MathF.PI;
            for (var k = 0; k < length * street.Width * 0.7f; k++)
            {
                var p = a + along * (float)random.NextDouble() * length + side * ((float)random.NextDouble() - 0.5f) * (street.Width - 0.5f);
                if (!wanted(p)) continue;
                var f = Frame.Standing(Ground(p, Lane + 0.005f), degrees);
                float w = 0.14f + (float)random.NextDouble() * 0.16f, d = 0.1f + (float)random.NextDouble() * 0.08f;
                mesh.Face(Vector3.UnitY, Paint.Shade(Paint.Lane, 0.93f + random.Next(5) * 0.03f), f.At(-w, 0f, -d), f.At(w, 0f, -d), f.At(w, 0f, d), f.At(-w, 0f, d));
            }
        }
    });
}
