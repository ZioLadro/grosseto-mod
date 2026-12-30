using System.Numerics;

namespace GrossetoMod.Core.Map;

/// <summary>Where the grass grows: one tuft in each small square, if the first thing seen from above is a lawn.</summary>
public static class Meadow
{
    /// <summary>Metres between the tufts, close to the density of Hyland Point.</summary>
    public const float Step = 0.7f;

    /// <param name="within">Nobody comes close to what is outside of here.</param>
    public static List<Vector3> Sow(MapMesh mesh, IReadOnlyList<Vector2> within)
    {
        float x0 = within.Min(p => p.X), z0 = within.Min(p => p.Y);
        int wide = (int)((within.Max(p => p.X) - x0) / Step) + 1, deep = (int)((within.Max(p => p.Y) - z0) / Step) + 1;
        var spots = new Vector2[wide * deep];
        var random = new Random(58);
        for (var z = 0; z < deep; z++)
        for (var x = 0; x < wide; x++) spots[z * wide + x] = new Vector2(x0 + (x + (float)random.NextDouble()) * Step, z0 + (z + (float)random.NextDouble()) * Step);
        var top = new float[wide * deep];
        Array.Fill(top, float.MinValue);
        var green = new bool[wide * deep];
        var lawn = mesh.Colors.Select(c => Paint.StuffOf(c) == Stuff.Grass).ToArray();
        FromAbove(mesh, x0, z0, Step, wide, deep, (x, z) => spots[z * wide + x], (i, y, t) =>
        {
            if (y > top[i]) (top[i], green[i]) = (y, lawn[t.Color] && !Steep(t));
        });
        // Not under cars and benches.
        foreach (var (kind, at, _) in mesh.Props)
        {
            var reach = Math.Max(MapMesh.SizeOf(kind).X, MapMesh.SizeOf(kind).Z) / 2f;
            for (var z = Math.Max(0, (int)((at.Z - reach - z0) / Step)); z <= Math.Min(deep - 1, (int)((at.Z + reach - z0) / Step)); z++)
            for (var x = Math.Max(0, (int)((at.X - reach - x0) / Step)); x <= Math.Min(wide - 1, (int)((at.X + reach - x0) / Step)); x++) green[z * wide + x] = false;
        }
        // Whoever comes to a counter has trodden it down.
        bool Trodden(Vector2 p) => mesh.Fronts.Any(f => Vector2.Distance(p, new(f.Counter.X, f.Counter.Z)) < 3.2f);
        var tufts = new List<Vector3>();
        for (var i = 0; i < spots.Length; i++)
            if (green[i] && Outline.Contains(within, spots[i]) && !Trodden(spots[i])) tufts.Add(new Vector3(spots[i].X, top[i], spots[i].Y));
        return tufts;
    }

    /// <summary>On a bank as steep as a wall, tufts would look hung up.</summary>
    private static bool Steep(MapMesh.Triangle t) => MathF.Abs(Vector3.Normalize(Vector3.Cross(t.B - t.A, t.C - t.A)).Y) < 0.7f;

    /// <summary>Everything that a drop falling on each spot goes through. There is one spot in each square of the grid.</summary>
    internal static void FromAbove(MapMesh mesh, float x0, float z0, float step, int wide, int deep, Func<int, int, Vector2> spot, Action<int, float, MapMesh.Triangle> hit)
    {
        foreach (var t in mesh.Triangles)
        {
            if (t.Detail == Detail.Far) continue;
            Vector2 a = new(t.A.X, t.A.Z), b = new(t.B.X, t.B.Z), c = new(t.C.X, t.C.Z);
            var area = Outline.Cross(b - a, c - a);
            if (MathF.Abs(area) < 1e-5f) continue;
            int from = Math.Max(0, (int)((Math.Min(a.X, Math.Min(b.X, c.X)) - x0) / step)), to = Math.Min(wide - 1, (int)((Math.Max(a.X, Math.Max(b.X, c.X)) - x0) / step));
            int low = Math.Max(0, (int)((Math.Min(a.Y, Math.Min(b.Y, c.Y)) - z0) / step)), high = Math.Min(deep - 1, (int)((Math.Max(a.Y, Math.Max(b.Y, c.Y)) - z0) / step));
            for (var z = low; z <= high; z++)
            for (var x = from; x <= to; x++)
            {
                var p = spot(x, z);
                float u = Outline.Cross(b - p, c - p) / area, v = Outline.Cross(c - p, a - p) / area, w = 1f - u - v;
                if (u >= 0f && v >= 0f && w >= 0f) hit(z * wide + x, t.A.Y * u + t.B.Y * v + t.C.Y * w, t);
            }
        }
    }
}
