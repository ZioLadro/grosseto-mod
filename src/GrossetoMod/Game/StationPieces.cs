using Il2CppScheduleOne.StationFramework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>Copies of the game's bottles and shakers, with our colors. The game's own are never touched.</summary>
internal static class StationPieces
{
    private static readonly Dictionary<string, GameObject> Known = new();
    private static GameObject? _store;

    private static GameObject Copy(string key, GameObject source, Action<GameObject> change)
    {
        if (Known.TryGetValue(key, out var known) && known != null) return known;
        if (_store == null)
        {
            _store = new GameObject("GrossetoStationPieces");
            Object.DontDestroyOnLoad(_store);
            // Nothing in here wakes up.
            _store.SetActive(false);
        }
        var copy = Object.Instantiate(source, _store.transform);
        copy.name = "Grosseto_" + source.name;
        change(copy);
        return Known[key] = copy;
    }

    public static Material Painted(Material source, Color color)
    {
        var material = new Material(source) { hideFlags = HideFlags.HideAndDontSave };
        material.SetTexture("_BaseMap", null);
        material.SetColor("_BaseColor", color);
        return material;
    }

    /// <summary>Any other object of the game, changed once.</summary>
    public static GameObject Remade(string key, GameObject source, Action<GameObject> change) => Copy(key, source, change);

    public static void Paint(GameObject copy, Func<string, Color?> color)
    {
        foreach (var renderer in copy.GetComponentsInChildren<MeshRenderer>(true))
            if (renderer.sharedMaterial != null && color(renderer.name) is { } paint) renderer.sharedMaterial = Painted(renderer.sharedMaterial, paint);
    }

    /// <summary>The powder in its shaker, as it is poured by hand at the chemistry station.</summary>
    public static GameObject Shaker(string key, GameObject source, Color powder, Color cap) => Copy("shaker " + key, source, copy =>
    {
        Paint(copy, name => name.StartsWith("Label") ? powder : cap);
        foreach (var pour in copy.GetComponentsInChildren<PourableModule>(true)) pour.LiquidColor = pour.PourParticlesColor = powder;
    });

    /// <summary>
    /// The game's beaker of a liquid that goes into the lab oven. Its component wants to know a liquid of the game's own type:
    /// the general one takes its place.
    /// </summary>
    public static GameObject Beaker(string key, GameObject source, Color liquid, Color solid, Rigidbody shard) => Copy("beaker " + key, source, copy =>
    {
        Blank(copy);
        var old = copy.GetComponent<StationItem>();
        var (modules, trash) = (old.Modules, old.TrashPrefab);
        Object.DestroyImmediate(old);
        var item = copy.AddComponent<StationItem>();
        (item.Modules, item.TrashPrefab) = (modules, trash);
        foreach (var cook in copy.GetComponentsInChildren<CookableModule>(true)) (cook.LiquidColor, cook.SolidColor, cook.ProductShardPrefab) = (liquid, solid, shard);
        foreach (var pour in copy.GetComponentsInChildren<PourableModule>(true)) pour.LiquidColor = pour.PourParticlesColor = liquid;
    });

    /// <summary>The same shaker on a shelf.</summary>
    public static GameObject StoredShaker(string key, GameObject source, Color powder, Color cap) =>
        Copy("stored shaker " + key, source, copy => Paint(copy, name => name.Contains("Label") ? powder : cap));

    /// <summary>The same shaker in the hand.</summary>
    public static GameObject HeldShaker(string key, GameObject source, Color powder, Color cap) =>
        Copy("held shaker " + key, source, copy => Paint(copy, name => name.Contains("Label") ? powder : cap));

    /// <summary>The same beaker on a shelf or in the hand.</summary>
    public static GameObject PlainBeaker(string key, GameObject source, Color liquid) => Copy("beaker of " + key, source, copy =>
    {
        Blank(copy);
        Paint(copy, name => name == "Liquid" ? liquid : null);
        // The one that moves shines through and cannot be dark: the still one, there for the shelves, takes its place.
        foreach (var moving in copy.GetComponentsInChildren<LiquidContainer>(true))
            foreach (var still in moving.transform.parent.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (still.name != "Liquid" || still.gameObject == moving.gameObject) continue;
                var (from, to) = (still.GetComponent<MeshFilter>().sharedMesh.bounds.center, moving.GetComponent<MeshFilter>().sharedMesh.bounds.center);
                still.transform.position += moving.transform.TransformPoint(to) - still.transform.TransformPoint(from);
                still.gameObject.SetActive(true);
                moving.gameObject.SetActive(false);
            }
    });

    /// <summary>It says the name of another drug.</summary>
    private static void Blank(GameObject copy)
    {
        foreach (var renderer in copy.GetComponentsInChildren<MeshRenderer>(true))
            if (renderer.name.Contains("Label")) renderer.enabled = false;
    }

    /// <summary>What falls out of the oven under the hammer.</summary>
    public static GameObject Shard(string key, GameObject source, Color color) => Copy("shard " + key, source, copy => Paint(copy, _ => color));

    /// <summary>A shape of the game's in another color. Its size is kept one level below: S1API writes its own into the first.</summary>
    public static GameObject Shape(string key, Mesh mesh, Material source, Color color, float size)
    {
        if (Known.TryGetValue(key, out var known) && known != null) return known;
        var shape = new GameObject("Grosseto_" + key);
        Object.DontDestroyOnLoad(shape);
        shape.transform.position = new Vector3(0f, -500f, 0f);
        var inner = new GameObject("Shape");
        inner.transform.SetParent(shape.transform, false);
        inner.transform.localScale = Vector3.one * size;
        inner.AddComponent<MeshFilter>().sharedMesh = mesh;
        inner.AddComponent<MeshRenderer>().sharedMaterial = Painted(source, color);
        return Known[key] = shape;
    }
}
