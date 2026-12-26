using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;

namespace GrossetoMod.Game;

/// <summary>A cross-section: an ellipse at distance Z, raised by Y.</summary>
internal readonly record struct Ring(float Z, float Y, float Rx, float Ry);

/// <summary>Low poly shapes made of rings joined along the z axis, with flat faces.</summary>
internal static class LoftMesh
{
    private const int Sides = 8;

    public static Mesh Build(params Ring[] rings)
    {
        var corners = new List<Vector3>();
        void Triangle(Vector3 a, Vector3 b, Vector3 c)
        {
            corners.Add(a);
            corners.Add(b);
            corners.Add(c);
        }

        for (var side = 0; side < Sides; side++)
        {
            for (var i = 0; i + 1 < rings.Length; i++)
            {
                Vector3 a = Point(rings[i], side), b = Point(rings[i], side + 1), c = Point(rings[i + 1], side + 1), d = Point(rings[i + 1], side);
                Triangle(a, b, d);
                Triangle(b, c, d);
            }
            Ring first = rings[0], last = rings[^1];
            Triangle(new Vector3(0f, first.Y, first.Z), Point(first, side + 1), Point(first, side));
            Triangle(new Vector3(0f, last.Y, last.Z), Point(last, side), Point(last, side + 1));
        }

        // Corners are not shared, so every face keeps its own normal.
        var mesh = new Mesh { name = "GrossetoLoft" };
        mesh.vertices = new Il2CppStructArray<Vector3>(corners.ToArray());
        mesh.triangles = new Il2CppStructArray<int>(Enumerable.Range(0, corners.Count).ToArray());
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Vector3 Point(Ring ring, int side)
    {
        var angle = (side + 0.5f) * 2f * Mathf.PI / Sides;
        return new Vector3(Mathf.Cos(angle) * ring.Rx, ring.Y + Mathf.Sin(angle) * ring.Ry, ring.Z);
    }
}
