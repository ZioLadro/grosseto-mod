using GrossetoMod.Core.Pills;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>One shape for every pill, and a painted top with the stamp pressed into it. Each look is made the first time it is needed.</summary>
internal static class PillModels
{
    public const float Radius = 0.012f;
    private const float Height = 0.0075f, Bevel = 0.0018f;
    private const int Sides = 20, Pixels = 128;

    private static readonly Dictionary<PillLook, Material> Materials = new();
    private static readonly Dictionary<PillLook, GameObject> Pieces = new();
    private static Mesh? _mesh;
    private static GameObject? _far;

    /// <summary>Lies flat, with its middle at the origin's height plus half of its own.</summary>
    public static GameObject Piece(PillLook look)
    {
        if (Pieces.TryGetValue(look, out var known) && known != null) return known;
        if (_far == null)
        {
            _far = new GameObject("GrossetoPillModels");
            Object.DontDestroyOnLoad(_far);
            _far.transform.position = new Vector3(0f, -500f, 0f);
        }
        var piece = new GameObject("GrossetoPill");
        piece.transform.SetParent(_far.transform, false);
        piece.AddComponent<MeshFilter>().sharedMesh = Shape();
        piece.AddComponent<MeshRenderer>().sharedMaterial = Paint(look);
        return Pieces[look] = piece;
    }

    public static Mesh Shape()
    {
        if (_mesh != null) return _mesh;
        var rings = new (float R, float Y)[] { (Radius - Bevel, 0f), (Radius, Bevel), (Radius, Height - Bevel), (Radius - Bevel, Height) };
        var corners = new List<Vector3>();
        var paint = new List<Vector2>();
        void Triangle(params Vector3[] three)
        {
            foreach (var p in three)
            {
                corners.Add(p);
                // Seen from above. The side takes the color of the edge.
                paint.Add(new Vector2(0.5f + p.x / Radius * 0.49f, 0.5f + p.z / Radius * 0.49f));
            }
        }
        Vector3 At((float R, float Y) ring, int side)
        {
            var angle = side * 2f * Mathf.PI / Sides;
            return new Vector3(Mathf.Cos(angle) * ring.R, ring.Y, Mathf.Sin(angle) * ring.R);
        }
        for (var side = 0; side < Sides; side++)
        {
            for (var i = 0; i + 1 < rings.Length; i++)
            {
                Vector3 a = At(rings[i], side), b = At(rings[i], side + 1), c = At(rings[i + 1], side + 1), d = At(rings[i + 1], side);
                Triangle(a, d, c);
                Triangle(a, c, b);
            }
            Triangle(new Vector3(0f, 0f, 0f), At(rings[0], side), At(rings[0], side + 1));
            Triangle(new Vector3(0f, Height, 0f), At(rings[^1], side + 1), At(rings[^1], side));
        }
        _mesh = new Mesh { name = "GrossetoPill", hideFlags = HideFlags.HideAndDontSave };
        _mesh.vertices = new Il2CppStructArray<Vector3>(corners.ToArray());
        _mesh.uv = new Il2CppStructArray<Vector2>(paint.ToArray());
        _mesh.triangles = new Il2CppStructArray<int>(Enumerable.Range(0, corners.Count).ToArray());
        _mesh.RecalculateNormals();
        _mesh.RecalculateBounds();
        return _mesh;
    }

    public static Material Paint(PillLook look)
    {
        if (Materials.TryGetValue(look, out var known) && known != null) return known;
        var (r, g, b) = PillLook.Paint(look.Color);
        var pixels = new Il2CppStructArray<Color>(Pixels * Pixels);
        for (var py = 0; py < Pixels; py++)
        for (var px = 0; px < Pixels; px++)
        {
            var light = PillLook.Light(look.Stamp, (px + 0.5f) / Pixels * 2f - 1f, (py + 0.5f) / Pixels * 2f - 1f);
            pixels[py * Pixels + px] = new Color(Mathf.Min(1f, r * light), Mathf.Min(1f, g * light), Mathf.Min(1f, b * light));
        }
        var texture = new Texture2D(Pixels, Pixels, TextureFormat.RGB24, true) { hideFlags = HideFlags.HideAndDontSave, wrapMode = TextureWrapMode.Clamp };
        texture.SetPixels(pixels);
        texture.Apply();
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { hideFlags = HideFlags.HideAndDontSave };
        material.SetColor("_BaseColor", Color.white);
        material.SetTexture("_BaseMap", texture);
        material.SetFloat("_Smoothness", 0.15f);
        return Materials[look] = material;
    }

    /// <summary>For the bricks: the color without the stamp.</summary>
    public static Material Plain(PillLook look)
    {
        var plain = new PillLook(look.Color, "");
        if (Materials.TryGetValue(plain, out var known) && known != null) return known;
        var (r, g, b) = PillLook.Paint(look.Color);
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit")) { hideFlags = HideFlags.HideAndDontSave };
        material.SetColor("_BaseColor", new Color(r, g, b));
        material.SetFloat("_Smoothness", 0.15f);
        return Materials[plain] = material;
    }
}
