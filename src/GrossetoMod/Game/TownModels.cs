using GrossetoMod.Core.Map;
using Il2CppScheduleOne.ItemFramework;
using MelonLoader;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The things of Hyland Point that stand in the rooms and on the counters of Grosseto: same shapes, copies of the materials,
/// none of their scripts. Most come from the items of the game, which are always there; the others from its map.
/// </summary>
internal sealed class TownModels
{
    internal sealed record Part(Mesh Mesh, Material[] Materials, Vector3 At, Quaternion Turn, Vector3 Scale);

    private readonly Func<Object, Object> _own;
    private readonly Dictionary<string, List<Part>> _shapes = new();
    private readonly Dictionary<int, Material> _copies = new();

    /// <summary>What the game does not have, for the log.</summary>
    public List<string> Missing { get; } = new();

    /// <param name="wanted">Where each thing comes from: see <see cref="Model.Source"/>.</param>
    /// <param name="map">See <see cref="TownProps.Pieces"/>.</param>
    public TownModels(IEnumerable<string> wanted, List<(string Name, MeshFilter Filter)> map, Func<Object, Object> own)
    {
        _own = own;
        var scene = new Dictionary<string, List<(string Source, string Root)>>();
        foreach (var source in wanted.Distinct())
        {
            var (from, name) = Split(source);
            if (from is "scene" or "seen" or "melted")
            {
                var at = name.IndexOf('<');
                var piece = name[..at];
                if (!scene.TryGetValue(piece, out var list)) scene[piece] = list = new();
                list.Add((source, name[(at + 1)..]));
            }
            else if (Item(from, name) is { } root && Read(root, true) is { Count: > 0 } parts) _shapes[source] = parts;
            else Missing.Add(source);
        }
        if (scene.Count > 0) Search(scene, map);
    }

    public IReadOnlyList<Part>? Find(string source) => _shapes.TryGetValue(source, out var parts) ? parts : null;

    /// <summary>Puts one down. Null if the game does not have it.</summary>
    public (GameObject Holder, List<MeshRenderer> Parts)? Place(Transform town, Model model, Vector3 at, float degrees)
    {
        if (Find(model.Source) is not { } parts) return null;
        var made = new List<MeshRenderer>();
        var holder = new GameObject("Model " + model.Source);
        holder.transform.SetParent(town, false);
        holder.transform.localPosition = at;
        holder.transform.localRotation = Quaternion.Euler(0f, degrees + model.Turn, 0f);
        holder.transform.localScale = Vector3.one * model.Scale;
        foreach (var part in parts)
        {
            var piece = new GameObject("Part");
            piece.transform.SetParent(holder.transform, false);
            piece.transform.localPosition = part.At;
            piece.transform.localRotation = part.Turn;
            piece.transform.localScale = part.Scale;
            piece.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
            var renderer = piece.AddComponent<MeshRenderer>();
            renderer.sharedMaterials = part.Materials;
            made.Add(renderer);
        }
        return (holder, made);
    }

    private static (string From, string Name) Split(string source)
    {
        var at = source.IndexOf(':');
        return (source[..at], source[(at + 1)..]);
    }

    /// <summary>An item as it lies on a shelf, or as it stands in a room; after the slash, only a piece of it.</summary>
    private static Transform? Item(string from, string name)
    {
        var path = name.Split('/');
        var item = Il2CppScheduleOne.Registry.GetItem(path[0]);
        if (item == null) return null;
        Transform? root = null;
        if (from == "stored") root = item.TryCast<StorableItemDefinition>()?.StoredItem?.transform;
        else root = item.TryCast<BuildableItemDefinition>()?.BuiltItem?.transform;
        if (root == null || path.Length == 1) return root;
        foreach (var piece in root.GetComponentsInChildren<Transform>(true))
            if (TownProps.Plain(piece.name).Equals(path[1], StringComparison.OrdinalIgnoreCase)) return piece;
        return null;
    }

    private void Search(Dictionary<string, List<(string Source, string Root)>> scene, List<(string Name, MeshFilter Filter)> map)
    {
        var left = scene.Values.Sum(l => l.Count);
        foreach (var (name, filter) in map)
        {
            if (!scene.TryGetValue(name, out var list)) continue;
            foreach (var (source, wanted) in list)
            {
                if (_shapes.ContainsKey(source)) continue;
                var root = filter.transform;
                var names = wanted.Split('<');
                for (var i = 0; i < 5 && root != null && TownProps.Plain(root.name) != names[0]; i++) root = root.parent;
                var above = root;
                foreach (var n in names) above = above != null && TownProps.Plain(above.name) == n ? above.parent ?? above : null;
                if (root == null || above == null) continue;
                if ((source.StartsWith("melted:") ? Thaw(filter) : Read(root, source.StartsWith("seen:"))) is not { Count: > 0 } parts) continue;
                _shapes[source] = parts;
                left--;
            }
            if (left == 0) break;
        }
        Missing.AddRange(scene.Values.SelectMany(l => l).Select(l => l.Source).Where(s => !_shapes.ContainsKey(s)));
    }

    /// <summary>A single piece that the game has merged with its surroundings, on its own again.</summary>
    private List<Part> Thaw(MeshFilter filter)
    {
        var renderer = filter.GetComponent<MeshRenderer>();
        if (renderer == null || filter.sharedMesh == null) return new List<Part>();
        var shape = MeltedMesh.Copy(renderer, "GrossetoThawed");
        if (renderer.isPartOfStaticBatch) _own(shape);
        var root = filter.transform;
        var turn = Quaternion.Inverse(Quaternion.Euler(0f, root.eulerAngles.y, 0f));
        // So that it stands on the ground in the middle, like the others.
        Vector3 low = Vector3.one * 1e6f, high = -low;
        for (var i = 0; i < 8; i++)
        {
            var corner = turn * (root.TransformPoint(shape.bounds.center + Vector3.Scale(shape.bounds.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1))) - root.position);
            (low, high) = (Vector3.Min(low, corner), Vector3.Max(high, corner));
        }
        return new List<Part> { new(shape, renderer.sharedMaterials.Select(Copy).ToArray(), -new Vector3((low.x + high.x) / 2f, low.y, (low.z + high.z) / 2f), turn * root.rotation, root.lossyScale) };
    }

    /// <param name="prefab">Without what is switched off. That is right for an item, which the game itself never shows. In the map whole shops are switched off from afar.</param>
    private List<Part> Read(Transform root, bool prefab)
    {
        var found = Pieces(root, prefab);
        if (found.Count == 0) return new List<Part>();
        // Measured from the root, then moved so that it stands on the ground in the middle.
        var box = Box(root, found);
        var turn = Quaternion.Inverse(Quaternion.Euler(0f, root.eulerAngles.y, 0f));
        var middle = new Vector3(box.center.x, box.min.y, box.center.z);
        return found.Select(f => new Part(f.Filter.sharedMesh, f.Renderer.sharedMaterials.Select(Copy).ToArray(), turn * (f.Filter.transform.position - root.position) - middle, turn * f.Filter.transform.rotation, f.Filter.transform.lossyScale)).ToList();
    }

    /// <summary>The space of something in the map, from where it stands and turned as it is. Null if it is not whole.</summary>
    /// <param name="seen">Without what the game keeps hidden in it.</param>
    public static Bounds? Measure(Transform root, bool seen = false) => Pieces(root, seen) is { Count: > 0 } found ? Box(root, found) : null;

    private static List<(MeshFilter Filter, MeshRenderer Renderer)> Pieces(Transform root, bool prefab)
    {
        var found = new List<(MeshFilter Filter, MeshRenderer Renderer)>();
        foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            var name = filter.name;
            if (new[] { "LOD1", "LOD2", "LOD3", "LOD 1", "LOD 2", "LOD 3", "hadow", "ollider", "mpostor", "IntObj", "EMC Merge" }.Any(name.Contains)) continue;
            var renderer = filter.GetComponent<MeshRenderer>();
            if (renderer == null || filter.sharedMesh == null || renderer.shadowCastingMode == ShadowCastingMode.ShadowsOnly || prefab && !renderer.enabled) continue;
            var on = true;
            for (var t = filter.transform; on && t != null && t != root; t = t.parent) on = t.gameObject.activeSelf && t.GetComponent<Il2CppScheduleOne.Tiles.FootprintTile>() == null;
            if (!on || renderer.sharedMaterials.Any(m => m == null)) continue;
            // The arrow on the ground that shows the front of an item while one places it.
            if (prefab && filter.sharedMesh.name == "Quad" && renderer.bounds.size.y < 0.01f && Mathf.Abs(filter.transform.position.y - root.position.y) < 0.03f) continue;
            // Merged with its surroundings: another one of the same kind may still be whole.
            if (filter.sharedMesh.name.StartsWith("Combined Mesh")) return new();
            found.Add((filter, renderer));
        }
        return found;
    }

    private static Bounds Box(Transform root, List<(MeshFilter Filter, MeshRenderer Renderer)> found)
    {
        var turn = Quaternion.Inverse(Quaternion.Euler(0f, root.eulerAngles.y, 0f));
        Vector3 Local(Vector3 p) => turn * (p - root.position);
        Vector3 low = Vector3.one * 1e6f, high = -low;
        foreach (var (filter, _) in found)
        {
            var shape = filter.sharedMesh.bounds;
            for (var i = 0; i < 8; i++)
            {
                var corner = Local(filter.transform.TransformPoint(shape.center + Vector3.Scale(shape.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1))));
                (low, high) = (Vector3.Min(low, corner), Vector3.Max(high, corner));
            }
        }
        var box = new Bounds();
        box.SetMinMax(low, high);
        return box;
    }

    private Material Copy(Material original)
    {
        if (!_copies.TryGetValue(original.GetInstanceID(), out var copy)) _copies[original.GetInstanceID()] = copy = (Material)_own(new Material(original) { name = "Grosseto " + original.name });
        return copy;
    }

    /// <summary>Width, height and depth of what was found. Only for measuring.</summary>
    public Vector3 SizeOf(string source)
    {
        Vector3 low = Vector3.one * 1e6f, high = -low;
        foreach (var part in Find(source) ?? Array.Empty<Part>())
        {
            var box = part.Mesh.bounds;
            for (var i = 0; i < 8; i++)
            {
                var corner = part.At + part.Turn * Vector3.Scale(part.Scale, box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1)));
                (low, high) = (Vector3.Min(low, corner), Vector3.Max(high, corner));
            }
        }
        return high - low;
    }
}
