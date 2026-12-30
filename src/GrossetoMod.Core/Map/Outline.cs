using System.Numerics;

namespace GrossetoMod.Core.Map;

/// <summary>Plans of buildings: closed outlines seen from above (x east, y north), counter-clockwise.</summary>
public static class Outline
{
    public static float Area(IReadOnlyList<Vector2> p)
    {
        var sum = 0f;
        for (var i = 0; i < p.Count; i++) sum += Cross(p[i], p[(i + 1) % p.Count]);
        return sum / 2f;
    }

    public static Vector2 Center(IReadOnlyList<Vector2> p) => p.Aggregate(Vector2.Zero, (sum, v) => sum + v) / p.Count;

    public static bool Contains(IReadOnlyList<Vector2> p, Vector2 point)
    {
        var inside = false;
        for (int i = 0, j = p.Count - 1; i < p.Count; j = i++)
            if (p[i].Y > point.Y != p[j].Y > point.Y && point.X < (p[j].X - p[i].X) * (point.Y - p[i].Y) / (p[j].Y - p[i].Y) + p[i].X) inside = !inside;
        return inside;
    }

    /// <summary>Unit vector pointing out of the edge that starts at a corner.</summary>
    public static Vector2 OutOf(IReadOnlyList<Vector2> p, int edge)
    {
        var along = Vector2.Normalize(p[(edge + 1) % p.Count] - p[edge]);
        return new Vector2(along.Y, -along.X);
    }

    /// <summary>Where a mapped line walks twice around the same loop, keeps only the way in and the way out: the loop would turn walls inside out.</summary>
    public static List<Vector2> Untied(IReadOnlyList<Vector2> outline)
    {
        var p = outline.ToList();
        bool Same(int a, int b) => b < p.Count && Vector2.Distance(p[a], p[b]) < 0.05f;
        for (var i = 0; i < p.Count; i++)
        for (var j = i + 3; j < p.Count; j++)
        {
            var steps = 0;
            while (i + steps < j && Same(i + steps, j + steps)) steps++;
            if (i + steps < j) continue;
            p.RemoveRange(i + 1, j + steps - 2 - i);
            break;
        }
        return p;
    }

    /// <summary>Drops corners that are nearly on a line or on top of each other.</summary>
    public static List<Vector2> Clean(IEnumerable<Vector2> outline, float tolerance = 0.02f)
    {
        var p = outline.ToList();
        for (var i = 0; i < p.Count && p.Count > 3;)
        {
            Vector2 before = p[(i + p.Count - 1) % p.Count], after = p[(i + 1) % p.Count];
            var side = after - before;
            var off = side.Length() < tolerance ? 0f : MathF.Abs(Cross(side, p[i] - before)) / side.Length();
            if ((p[i] - before).Length() < tolerance || off < tolerance)
            {
                p.RemoveAt(i);
                i = Math.Max(0, i - 1);
            }
            else i++;
        }
        return p;
    }

    /// <summary>Keeps the part on the left of a line.</summary>
    public static List<Vector2> KeepLeft(IReadOnlyList<Vector2> p, Vector2 on, Vector2 direction)
    {
        var kept = new List<Vector2>();
        for (var i = 0; i < p.Count; i++)
        {
            Vector2 a = p[i], b = p[(i + 1) % p.Count];
            float da = Cross(direction, a - on), db = Cross(direction, b - on);
            if (da >= 0f) kept.Add(a);
            if (da >= 0f != db >= 0f) kept.Add(a + (b - a) * (da / (da - db)));
        }
        return kept.Count < 3 ? new List<Vector2>() : Clean(kept);
    }

    /// <summary>
    /// Moves every edge outwards by its own distance (inwards if negative).
    /// Returns nothing if the outline would fold over itself.
    /// </summary>
    public static List<Vector2>? Moved(IReadOnlyList<Vector2> p, Func<int, float> distance)
    {
        var result = new List<Vector2>();
        for (var i = 0; i < p.Count; i++)
        {
            var previous = (i + p.Count - 1) % p.Count;
            Vector2 d0 = p[i] - p[previous], d1 = p[(i + 1) % p.Count] - p[i];
            Vector2 a = p[i] + OutOf(p, previous) * distance(previous), b = p[i] + OutOf(p, i) * distance(i);
            var cross = Cross(d0, d1);
            // Nearly parallel edges never meet: take the point between them.
            var corner = MathF.Abs(cross) < 0.05f * d0.Length() * d1.Length() ? (a + b) / 2f : a + d0 * (Cross(b - a, d1) / cross);
            var most = 3f * Math.Max(MathF.Abs(distance(previous)), MathF.Abs(distance(i)));
            if ((corner - p[i]).Length() > most) corner = p[i] + Vector2.Normalize(corner - p[i]) * most;
            result.Add(corner);
        }
        for (var i = 0; i < p.Count; i++)
            if (Vector2.Dot(p[(i + 1) % p.Count] - p[i], result[(i + 1) % p.Count] - result[i]) <= 0f) return null;
        return result;
    }

    /// <summary>Whether two edges of an outline cut each other: such a shape cannot be filled.</summary>
    public static bool IsTangled(IReadOnlyList<Vector2> p)
    {
        for (var i = 0; i < p.Count; i++)
        for (var j = i + 2; j < p.Count; j++)
        {
            Vector2 a = p[i], b = p[(i + 1) % p.Count], c = p[j], d = p[(j + 1) % p.Count];
            if (Cross(b - a, c - a) * Cross(b - a, d - a) < -1e-6f && Cross(d - c, a - c) * Cross(d - c, b - c) < -1e-6f) return true;
        }
        return false;
    }

    /// <summary>Cuts an outline into triangles (ear clipping).</summary>
    public static List<(int a, int b, int c)> Triangles(IReadOnlyList<Vector2> p)
    {
        var left = Enumerable.Range(0, p.Count).ToList();
        var result = new List<(int, int, int)>();
        while (left.Count > 3)
        {
            var ear = -1;
            for (var i = 0; i < left.Count && ear < 0; i++)
            {
                int a = left[(i + left.Count - 1) % left.Count], b = left[i], c = left[(i + 1) % left.Count];
                if (Cross(p[b] - p[a], p[c] - p[b]) <= 1e-7f) continue;
                if (left.All(k => k == a || k == b || k == c || !InTriangle(p[k], p[a], p[b], p[c]))) ear = i;
            }
            // Only a broken outline has no ear: cut anywhere rather than loop forever.
            if (ear < 0) ear = 0;
            result.Add((left[(ear + left.Count - 1) % left.Count], left[ear], left[(ear + 1) % left.Count]));
            left.RemoveAt(ear);
        }
        result.Add((left[0], left[1], left[2]));
        return result;
    }

    public static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;

    private static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c) =>
        Cross(b - a, p - a) >= 0f && Cross(c - b, p - b) >= 0f && Cross(a - c, p - c) >= 0f;
}
