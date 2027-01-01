using Il2CppScheduleOne.Growing;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>The scraps of weed are those the game itself drops beside the pot once a plant is cut: same mesh, same material.</summary>
internal static class ScrapModels
{
    private const string Seed = "ogkushseed";
    private static readonly Color Dry = new(0.56f, 0.5f, 0.3f);

    private static (Mesh Mesh, Material[] Paint)? _scrap;
    private static Material[]? _dry;

    /// <summary>A leaf on its stem, each with a material of its own.</summary>
    private static (Mesh Mesh, Material[] Paint) Scrap
    {
        get
        {
            if (_scrap is { } known && known.Mesh != null && known.Paint.All(p => p != null)) return known;
            var dropped = Il2CppScheduleOne.Registry.GetItem(Seed).Cast<SeedDefinition>().PlantPrefab.PlantScrapPrefab;
            var filter = dropped.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null && f.GetComponent<MeshRenderer>() != null).MaxBy(f => f.sharedMesh.vertexCount)
                ?? throw new InvalidOperationException($"{dropped.name} has no mesh");
            _scrap = (filter.sharedMesh, filter.GetComponent<MeshRenderer>().sharedMaterials.ToArray());
            return _scrap.Value;
        }
    }

    /// <summary>In a copy of anything of the game with coca leaves in it, each leaf becomes a scrap.</summary>
    public static void Loose(GameObject copy) => Change(copy, 1f, Scrap.Paint);

    /// <summary>The same once sifted: smaller and drier.</summary>
    public static void Fine(GameObject copy) => Change(copy, 0.6f, DryPaint);

    private static Material[] DryPaint => _dry != null && _dry.All(p => p != null) ? _dry : _dry = Scrap.Paint.Select(p => StationPieces.Painted(p, Dry)).ToArray();

    private static void Change(GameObject copy, float size, Material[] paint)
    {
        // The groups would turn on again what is hidden here.
        foreach (var group in copy.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(group);
        foreach (var filter in copy.GetComponentsInChildren<MeshFilter>(true).ToArray())
        {
            if (filter.transform.parent == null || filter.transform.parent.name != "Coca leaf") continue;
            if (filter.name != "Leaf")
            {
                // A scrap has a stem of its own.
                filter.GetComponent<MeshRenderer>().enabled = false;
                continue;
            }
            var wide = Longest(filter.sharedMesh);
            filter.sharedMesh = Scrap.Mesh;
            filter.transform.localScale *= wide / Longest(Scrap.Mesh) * size;
            filter.GetComponent<MeshRenderer>().sharedMaterials = paint;
        }
    }

    /// <summary>One piece as big as the leaf it takes the place of, for the sieve.</summary>
    public static void Put(Transform leaf)
    {
        var filter = leaf.GetComponent<MeshFilter>();
        leaf.localScale *= Longest(filter.sharedMesh) / Longest(Scrap.Mesh);
        filter.sharedMesh = Scrap.Mesh;
        leaf.GetComponent<MeshRenderer>().sharedMaterials = Scrap.Paint;
    }

    /// <summary>For the picture: a few of them side by side, upright as they are held.</summary>
    public static GameObject Heap(bool fine)
    {
        var heap = new GameObject("GrossetoScraps");
        var places = fine
            ? new[] { (0f, 0.035f, 0f, 1f), (-0.045f, 0.01f, 35f, 0.9f), (0.045f, 0.012f, -40f, 0.9f), (-0.022f, -0.035f, 160f, 0.85f), (0.03f, -0.038f, -150f, 0.9f) }
            : new[] { (0f, 0.012f, 0f, 1.5f), (-0.035f, -0.012f, 48f, 1.25f), (0.035f, -0.012f, -50f, 1.25f) };
        for (var i = 0; i < places.Length; i++)
        {
            var (x, y, turn, large) = places[i];
            var piece = new GameObject("Scrap");
            piece.transform.SetParent(heap.transform, false);
            piece.transform.localPosition = new Vector3(x, y, i * 0.012f);
            piece.transform.localRotation = Quaternion.Euler(0f, 0f, turn);
            piece.transform.localScale = Vector3.one * (0.07f * large / Longest(Scrap.Mesh));
            piece.AddComponent<MeshFilter>().sharedMesh = Scrap.Mesh;
            piece.AddComponent<MeshRenderer>().sharedMaterials = fine ? DryPaint : Scrap.Paint;
        }
        return heap;
    }

    private static float Longest(Mesh mesh) => Mathf.Max(mesh.bounds.size.x, mesh.bounds.size.y, mesh.bounds.size.z);
}
