using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace GrossetoMod.Game;

/// <summary>Few flat faces, as in the game's own models. Every piece is closed and seen from outside.</summary>
internal sealed class Shapes
{
    private const int CornerSteps = 3;

    private readonly List<Vector3> _corners = new();

    /// <summary>A soft box: slices across the axis, from one end to the other.</summary>
    /// <param name="along">0 for x, 1 for y, 2 for z. The two half sizes are along the next two axes.</param>
    /// <param name="round">0 for square corners, 1 for an ellipse.</param>
    public Shapes Loft(int along, float round, params (Vector3 Center, float HalfA, float HalfB)[] slices)
    {
        int a = (along + 1) % 3, b = (along + 2) % 3;
        Stack(slices.Select(s => (s.Center, Outline(round).Select(o =>
        {
            var at = s.Center;
            at[a] += o.x * s.HalfA;
            at[b] += o.y * s.HalfB;
            return at;
        }).ToArray())).ToList(), false);
        return this;
    }

    /// <summary>A strap or a tube: always as wide along its path. The path may go back to where it started.</summary>
    /// <param name="flat">Which way its thin side looks at a point of the path, or null for a tube.</param>
    public Shapes Sweep(IReadOnlyList<Vector3> path, float halfWide, float halfThick, Func<Vector3, Vector3>? flat = null, int sides = 4)
    {
        var closed = (path[0] - path[^1]).sqrMagnitude < 1e-8f;
        var points = closed ? path.Take(path.Count - 1).ToList() : path.ToList();
        var rings = new List<(Vector3, Vector3[])>();
        for (var i = 0; i < points.Count; i++)
        {
            var next = points[closed ? (i + 1) % points.Count : Math.Min(i + 1, points.Count - 1)];
            var last = points[closed ? (i + points.Count - 1) % points.Count : Math.Max(i - 1, 0)];
            var way = (next - last).normalized;
            var thin = flat?.Invoke(points[i]) ?? (Mathf.Abs(way.y) > 0.9f ? Vector3.forward : Vector3.up);
            thin = (thin - way * Vector3.Dot(thin, way)).normalized;
            var wide = Vector3.Cross(way, thin);
            rings.Add((points[i], Enumerable.Range(0, sides).Select(k =>
            {
                var turn = (k + 0.5f) * 2f * Mathf.PI / sides;
                // Four sides are a rectangle of that size, more are round.
                var grow = sides == 4 ? Mathf.Sqrt(2f) : 1f;
                return points[i] + wide * (Mathf.Cos(turn) * grow * halfWide) + thin * (Mathf.Sin(turn) * grow * halfThick);
            }).ToArray()));
        }
        Stack(rings, closed);
        return this;
    }

    /// <summary>Round, and wider at one end than at the other.</summary>
    public Shapes Cone(Vector3 from, Vector3 to, float halfFrom, float halfTo, int sides)
    {
        var way = (to - from).normalized;
        var a = Vector3.Cross(way, Mathf.Abs(way.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
        var b = Vector3.Cross(way, a);
        Vector3[] Ring(Vector3 at, float half) => Enumerable.Range(0, sides).Select(k => at + (a * Mathf.Cos(k * 2f * Mathf.PI / sides) + b * Mathf.Sin(k * 2f * Mathf.PI / sides)) * half).ToArray();
        Stack(new[] { (from, Ring(from, halfFrom)), (to, Ring(to, halfTo)) }, false);
        return this;
    }

    /// <summary>A thin leaf with four corners, one after the other, seen from both sides. The only piece that is not closed.</summary>
    public Shapes Sheet(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
    {
        _corners.AddRange(new[] { a, b, c, a, c, d, a, c, b, a, d, c });
        return this;
    }

    public Shapes Box(Vector3 center, Vector3 size) => Loft(1, 0f, (center - Vector3.up * size.y / 2f, size.z / 2f, size.x / 2f), (center + Vector3.up * size.y / 2f, size.z / 2f, size.x / 2f));

    public Mesh Build(string name)
    {
        var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
        mesh.vertices = new Il2CppStructArray<Vector3>(_corners.ToArray());
        mesh.triangles = new Il2CppStructArray<int>(Enumerable.Range(0, _corners.Count).ToArray());
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>The mesh in one flat color, under something else.</summary>
    public GameObject Stand(Transform parent, string name, Color color)
    {
        var piece = new GameObject("Grosseto " + name);
        piece.transform.SetParent(parent, false);
        piece.AddComponent<MeshFilter>().sharedMesh = Build("Grosseto" + name);
        var paint = new Material(Shader.Find("Universal Render Pipeline/Lit")) { hideFlags = HideFlags.HideAndDontSave };
        paint.SetColor("_BaseColor", color);
        paint.SetFloat("_Smoothness", 0.25f);
        piece.AddComponent<MeshRenderer>().sharedMaterial = paint;
        return piece;
    }

    /// <summary>A smooth line through the points.</summary>
    public static List<Vector3> Curve(int steps, params Vector3[] through)
    {
        var line = new List<Vector3>();
        for (var i = 0; i + 1 < through.Length; i++)
        {
            Vector3 p0 = through[Math.Max(i - 1, 0)], p1 = through[i], p2 = through[i + 1], p3 = through[Math.Min(i + 2, through.Length - 1)];
            for (var k = 0; k < steps; k++)
            {
                var t = k / (float)steps;
                line.Add(0.5f * (2f * p1 + (p2 - p0) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * (t * t) + (3f * p1 - p0 - 3f * p2 + p3) * (t * t * t)));
            }
        }
        line.Add(through[^1]);
        return line;
    }

    /// <summary>Going round a square with its corners more or less rounded.</summary>
    private static IEnumerable<Vector2> Outline(float round)
    {
        for (var corner = 0; corner < 4; corner++)
        {
            var (x, y) = (corner is 0 or 3 ? 1f : -1f, corner < 2 ? 1f : -1f);
            if (round <= 0f)
            {
                yield return new Vector2(x, y);
                continue;
            }
            for (var i = 0; i < CornerSteps; i++)
            {
                var turn = (corner + (i + 0.5f) / CornerSteps) * Mathf.PI / 2f;
                yield return new Vector2(x * (1f - round) + round * Mathf.Cos(turn), y * (1f - round) + round * Mathf.Sin(turn));
            }
        }
    }

    private void Stack(IReadOnlyList<(Vector3 Center, Vector3[] Ring)> rings, bool closed)
    {
        for (var i = 0; i < (closed ? rings.Count : rings.Count - 1); i++)
        {
            var (from, to) = (rings[i], rings[(i + 1) % rings.Count]);
            var inside = (from.Center + to.Center) / 2f;
            for (var k = 0; k < from.Ring.Length; k++)
            {
                var n = (k + 1) % from.Ring.Length;
                Face(inside, from.Ring[k], to.Ring[k], to.Ring[n]);
                Face(inside, from.Ring[k], to.Ring[n], from.Ring[n]);
            }
        }
        if (closed) return;
        Lid(rings[0], rings[1].Center);
        Lid(rings[^1], rings[^2].Center);
    }

    private void Lid((Vector3 Center, Vector3[] Ring) end, Vector3 inside)
    {
        for (var k = 0; k < end.Ring.Length; k++) Face(inside, end.Center, end.Ring[k], end.Ring[(k + 1) % end.Ring.Length]);
    }

    private void Face(Vector3 inside, Vector3 a, Vector3 b, Vector3 c)
    {
        var outwards = Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3f - inside) >= 0f;
        _corners.Add(a);
        _corners.Add(outwards ? b : c);
        _corners.Add(outwards ? c : b);
    }
}
