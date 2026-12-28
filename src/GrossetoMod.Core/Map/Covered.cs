using System.Numerics;

namespace GrossetoMod.Core.Map;

/// <summary>Finds the posters with something right in front: a board, a shop, the corner of the next building.</summary>
public static class Covered
{
    private const float Square = 2f, Before = 0.15f;

    /// <summary>Takes the covered posters away and tells how many they were.</summary>
    public static int Remove(MapMesh mesh)
    {
        var posters = new HashSet<string>(Ads.Posters);
        var near = new Dictionary<(int, int), List<MapMesh.Triangle>>();
        foreach (var p in mesh.Pictures.Where(p => posters.Contains(p.Name)))
            foreach (var point in Points(p)) near[Cell(point)] = new();
        foreach (var t in mesh.Triangles)
        {
            if (t.Detail == Detail.Far) continue;
            var (from, to) = (Cell(Vector3.Min(t.A, Vector3.Min(t.B, t.C))), Cell(Vector3.Max(t.A, Vector3.Max(t.B, t.C))));
            for (var x = from.Item1; x <= to.Item1; x++)
            for (var z = from.Item2; z <= to.Item2; z++)
                if (near.TryGetValue((x, z), out var list)) list.Add(t);
        }
        return mesh.Pictures.RemoveAll(p => posters.Contains(p.Name) && Points(p).Any(point => near[Cell(point)].Any(t => Crosses(point, p.Out * Before, t))));
    }

    /// <summary>Just before the paper, a little inside each corner.</summary>
    private static IEnumerable<Vector3> Points(MapMesh.Picture p)
    {
        var middle = (p.A + p.C) / 2f;
        foreach (var corner in new[] { p.A, p.B, p.C, p.D }) yield return Vector3.Lerp(corner, middle, 0.06f) + p.Out * 0.004f;
    }

    private static (int, int) Cell(Vector3 p) => ((int)MathF.Floor(p.X / Square), (int)MathF.Floor(p.Z / Square));

    private static bool Crosses(Vector3 from, Vector3 ray, MapMesh.Triangle t)
    {
        Vector3 e1 = t.B - t.A, e2 = t.C - t.A, h = Vector3.Cross(ray, e2);
        var det = Vector3.Dot(e1, h);
        if (MathF.Abs(det) < 1e-9f) return false;
        var s = from - t.A;
        var u = Vector3.Dot(s, h) / det;
        var q = Vector3.Cross(s, e1);
        var v = Vector3.Dot(ray, q) / det;
        var along = Vector3.Dot(e2, q) / det;
        return u >= 0f && v >= 0f && u + v <= 1f && along is > 0f and < 1f;
    }
}
