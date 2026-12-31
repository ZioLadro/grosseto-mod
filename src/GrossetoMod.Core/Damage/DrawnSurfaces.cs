using System.Numerics;
using GrossetoMod.Core.Map;

namespace GrossetoMod.Core.Damage;

/// <summary>
/// Finds the face that is seen where a bullet arrives. What stops the bullet is simpler than what is drawn: a mark left
/// there would be hidden behind a window sill, or hang in the air.
/// </summary>
public sealed class DrawnSurfaces
{
    /// <summary>Two halves of a wall meet on a line that belongs to both.</summary>
    private const float Square = 3f, Seam = 1e-4f;
    /// <summary>Larger than this it is ground or country: looked at every time.</summary>
    private const int MostSquares = 150;

    private readonly IReadOnlyList<MapMesh.Triangle> _faces;
    private readonly Dictionary<(int, int), List<int>> _squares = new();
    private readonly List<int> _large = new();

    public DrawnSurfaces(IReadOnlyList<MapMesh.Triangle> faces)
    {
        _faces = faces;
        for (var i = 0; i < faces.Count; i++)
        {
            var t = faces[i];
            if (t.Detail == Detail.Far) continue;
            var ((x0, z0), (x1, z1)) = (Cell(Vector3.Min(t.A, Vector3.Min(t.B, t.C))), Cell(Vector3.Max(t.A, Vector3.Max(t.B, t.C))));
            if ((long)(x1 - x0 + 1) * (z1 - z0 + 1) > MostSquares)
            {
                _large.Add(i);
                continue;
            }
            for (var x = x0; x <= x1; x++)
            for (var z = z0; z <= z1; z++)
            {
                if (!_squares.TryGetValue((x, z), out var list)) _squares[(x, z)] = list = new List<int>();
                list.Add(i);
            }
        }
    }

    /// <summary>The first face looking towards <paramref name="from"/> within <paramref name="reach"/>, a few metres at most.</summary>
    /// <param name="way">Of length one.</param>
    public (Vector3 At, Vector3 Out)? First(Vector3 from, Vector3 way, float reach)
    {
        (Vector3, Vector3)? found = null;
        var nearest = reach;
        var to = from + way * reach;
        var ((x0, z0), (x1, z1)) = (Cell(Vector3.Min(from, to)), Cell(Vector3.Max(from, to)));
        void Look(List<int> faces)
        {
            foreach (var i in faces)
            {
                var t = _faces[i];
                Vector3 e1 = t.B - t.A, e2 = t.C - t.A, normal = Vector3.Cross(e1, e2);
                if (Vector3.Dot(normal, way) >= 0f) continue;
                var h = Vector3.Cross(way, e2);
                var det = Vector3.Dot(e1, h);
                if (MathF.Abs(det) < 1e-9f) continue;
                var s = from - t.A;
                var u = Vector3.Dot(s, h) / det;
                if (u is < -Seam or > 1f + Seam) continue;
                var q = Vector3.Cross(s, e1);
                var v = Vector3.Dot(way, q) / det;
                if (v < -Seam || u + v > 1f + Seam) continue;
                var far = Vector3.Dot(e2, q) / det;
                if (far < 0f || far >= nearest) continue;
                nearest = far;
                found = (from + way * far, Vector3.Normalize(normal));
            }
        }
        for (var x = x0; x <= x1; x++)
        for (var z = z0; z <= z1; z++)
            if (_squares.TryGetValue((x, z), out var list)) Look(list);
        Look(_large);
        return found;
    }

    private static (int X, int Z) Cell(Vector3 p) => ((int)MathF.Floor(p.X / Square), (int)MathF.Floor(p.Z / Square));
}
