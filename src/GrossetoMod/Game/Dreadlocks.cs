using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace GrossetoMod.Game;

/// <summary>The game has no dreadlocks: these are ropes of hair, made by the code and hung on the head over a very short cut.</summary>
internal static class Dreadlocks
{
    private const string Name = "GrossetoMod_Dreadlocks";
    private const int Sides = 5;
    private const float Thick = 0.0165f, Thin = 0.0105f, Length = 0.2f, Power = 3f;

    /// <summary>The skull, seen from the bone of the head. Metres.</summary>
    private static readonly Vector3 Middle = new(0f, 0.125f, 0.004f), Skull = new(0.128f, 0.137f, 0.125f);

    private static Mesh? _mesh;
    private static Material? _material;

    /// <summary>On every PC: hair is not sent over the network.</summary>
    public static void Wear(Transform body, Transform head, Color color)
    {
        if (head.Find(Name) != null) return;
        if (_material == null)
        {
            _material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = Name, hideFlags = HideFlags.HideAndDontSave };
            _material.SetColor("_BaseColor", color);
            _material.SetFloat("_Smoothness", 0.1f);
        }
        if (_mesh == null) _mesh = Build();
        var hair = new GameObject(Name) { layer = head.gameObject.layer };
        hair.transform.SetParent(head, false);
        // The bone has its own scale.
        var scale = head.lossyScale;
        hair.transform.localScale = Vector3.one * (body.lossyScale.y / Mathf.Max(1e-5f, Mathf.Abs(scale.y)));
        hair.AddComponent<MeshFilter>().sharedMesh = _mesh;
        hair.AddComponent<MeshRenderer>().sharedMaterial = _material;
    }

    private static Mesh Build()
    {
        var corners = new List<Vector3>();
        // Always the same head of hair.
        var random = new System.Random(7);
        float Some(float most) => (float)(random.NextDouble() * 2 - 1) * most;
        // Rows from the top of the head down: height on the skull, how many, how far from the middle of the face they stop. Degrees.
        foreach (var (up, count, face) in new[] { (80f, 6, 20f), (62f, 13, 48f), (42f, 18, 62f), (24f, 19, 72f), (8f, 17, 82f) })
            for (var i = 0; i < count; i++)
            {
                var around = face + (360f - 2f * face) * (i + 0.5f) / count + Some(4f);
                var root = Quaternion.Euler(0f, around, 0f) * new Vector3(0f, Mathf.Sin(up * Mathf.Deg2Rad), Mathf.Cos(up * Mathf.Deg2Rad));
                Rope(corners, Hang(root, Length + Some(0.055f), Some(0.007f), Some(0.007f)));
            }
        var mesh = new Mesh { name = Name, hideFlags = HideFlags.HideAndDontSave };
        mesh.vertices = new Il2CppStructArray<Vector3>(corners.ToArray());
        mesh.triangles = new Il2CppStructArray<int>(Enumerable.Range(0, corners.Count).ToArray());
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>The heads of the game are nearer to a box than to an egg.</summary>
    private static float Boxy(Vector3 way) => Mathf.Pow(Mathf.Pow(Mathf.Abs(way.x), Power) + Mathf.Pow(Mathf.Abs(way.y), Power) + Mathf.Pow(Mathf.Abs(way.z), Power), -1f / Power);

    /// <summary>Along the skull as far as its widest point, then straight down.</summary>
    private static List<Vector3> Hang(Vector3 root, float length, float swayX, float swayZ)
    {
        var points = new List<Vector3>();
        var flat = new Vector3(root.x, 0f, root.z).normalized;
        var from = Mathf.Asin(root.y);
        const int bends = 4;
        for (var i = 0; i <= bends; i++)
        {
            var angle = Mathf.Lerp(from, -0.15f, i / (float)bends);
            var way = flat * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle);
            // The upper rows lie on the lower ones.
            points.Add(Middle + Vector3.Scale(way, Skull) * Boxy(way) + way * (i == 0 ? -0.004f : 0.006f + 0.01f * from));
        }
        var last = points[^1];
        for (var i = 1; i <= 6; i++) points.Add(last + new Vector3(swayX * i, -length * i / 6f, swayZ * i) + flat * (0.002f * i));
        return points;
    }

    private static void Rope(List<Vector3> corners, List<Vector3> points)
    {
        Vector3[]? before = null;
        for (var i = 0; i < points.Count; i++)
        {
            var way = (points[Math.Min(i + 1, points.Count - 1)] - points[Math.Max(i - 1, 0)]).normalized;
            var side = Vector3.Cross(way, Mathf.Abs(way.y) > 0.9f ? Vector3.forward : Vector3.up).normalized;
            var other = Vector3.Cross(way, side);
            // Lumpy, like the real ones.
            var wide = Mathf.Lerp(Thick, Thin, i / (points.Count - 1f)) * (1f + 0.16f * Mathf.Sin(i * 2.4f + points[0].x * 90f));
            var ring = new Vector3[Sides];
            for (var k = 0; k < Sides; k++)
            {
                var angle = k * 2f * Mathf.PI / Sides;
                ring[k] = points[i] + (side * Mathf.Cos(angle) + other * Mathf.Sin(angle)) * wide;
            }
            if (before != null)
                for (var k = 0; k < Sides; k++)
                {
                    var next = (k + 1) % Sides;
                    Triangle(before[k], ring[k], before[next], points[i]);
                    Triangle(before[next], ring[k], ring[next], points[i]);
                }
            before = ring;
        }
        for (var k = 0; k < Sides; k++) Triangle(before![k], before[(k + 1) % Sides], points[^1], points[^2]);

        // Seen from outside, whichever way the rope turns.
        void Triangle(Vector3 a, Vector3 b, Vector3 c, Vector3 inside)
        {
            var outwards = Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3f - inside) > 0f;
            corners.Add(a);
            corners.Add(outwards ? b : c);
            corners.Add(outwards ? c : b);
        }
    }
}
