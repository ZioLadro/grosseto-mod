using GrossetoMod.Core.Map;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// Things of Hyland Point standing in Grosseto: same shapes, copies of the materials, none of their scripts.
/// The originals are only looked at.
/// </summary>
internal sealed class TownProps
{
    private sealed record Part(Mesh Mesh, Material[] Materials, Vector3 At, Quaternion Turn, Vector3 Scale);

    /// <summary>Where to look: a piece by its name, and the name of what it belongs to.</summary>
    private static readonly Dictionary<Prop, (string Piece, string Parent, bool Long)> Known = new()
    {
        [Prop.Dumpster] = ("Body_LOD0", "dumpster", false), [Prop.TrashCan] = ("Body", "trash can", false), [Prop.Bench] = ("Chair_Bench_Outdoor_LOD0", "Chair_Bench_Outdoor", false),
        [Prop.Suv] = ("Body", "suv combined", true), [Prop.Sedan] = ("Body", "sedan", true), [Prop.Crate] = ("Cube", "wood crate", false), [Prop.GarbageBag] = ("GarbageBag01", "", false),
        [Prop.PoliceBarrier] = ("Main", "policebarrier", false), [Prop.Cone] = ("trafficcone", "", false), [Prop.Hydrant] = (Hydrant, "firehydrant", false), [Prop.Chair] = ("outdoor chair", "Outdoor chair Prop", false),
    };

    /// <summary>The game has melted it into its map.</summary>
    private const string Hydrant = "Hydrant_LOD0";

    private readonly Dictionary<Prop, List<Part>> _shapes = new();
    private readonly Func<Object, Object> _own;

    /// <summary>Every piece of the map of the game with its name, without the number of the copy. Slow: read once.</summary>
    public static List<(string Name, MeshFilter Filter)> Pieces() => Object.FindObjectsOfType<MeshFilter>(true).Select(f => (Plain(f.name), f)).ToList();

    public TownProps(MelonLogger.Instance log, List<(string Name, MeshFilter Filter)> map, Func<Object, Object> own)
    {
        _own = own;
        var pieces = Known.Values.Select(k => k.Piece).ToHashSet();
        foreach (var (name, filter) in map)
        {
            if (!pieces.Contains(name)) continue;
            var parent = filter.transform.parent;
            var parentName = parent == null ? "" : Plain(parent.name);
            foreach (var (kind, (piece, of, along)) in Known)
            {
                if (_shapes.ContainsKey(kind) || piece != name || of != "" && of != parentName) continue;
                if (kind == Prop.Hydrant)
                {
                    // One of them has fallen over.
                    if (parent!.up.y > 0.99f && Melted(log, parent) is { Count: > 0 } melted) _shapes[kind] = melted;
                    continue;
                }
                if (!Usable(filter)) continue;
                var root = of == "" ? filter.transform : parent!;
                if (along) root = WithWheels(root);
                if (root == null) continue;
                var parts = Read(root, along);
                if (parts.Count > 0) _shapes[kind] = parts;
            }
            if (_shapes.Count == Known.Count) break;
        }
        // Only parked: the car is looked at where the station of Hyland Point keeps it.
        if (Il2CppScheduleOne.Map.PoliceStation.PoliceStations is { Count: > 0 } stations && stations[0].PoliceVehicles is { Length: > 0 } cars && cars[0] != null
            && Read(cars[0].vehicleModel.transform, true, true) is { Count: > 0 } car) _shapes[Prop.PoliceCar] = car;
        var missing = Known.Keys.Append(Prop.PoliceCar).Where(k => !_shapes.ContainsKey(k)).ToList();
        if (missing.Count > 0) log.Warning("Town: not found in the game: " + string.Join(", ", missing));
    }

    /// <summary>Puts one down. Null if the game does not have it.</summary>
    public (GameObject Holder, List<MeshRenderer> Parts)? Place(Transform town, Prop kind, Vector3 at, float degrees)
    {
        var made = new List<MeshRenderer>();
        if (!_shapes.TryGetValue(kind, out var parts)) return null;
        var holder = new GameObject($"Prop {kind}");
        holder.transform.SetParent(town, false);
        holder.transform.localPosition = at;
        holder.transform.localRotation = Quaternion.Euler(0f, degrees, 0f);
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

    internal static string Plain(string name)
    {
        var end = name.IndexOf(" (", StringComparison.Ordinal);
        return end < 0 ? name : name[..end];
    }

    /// <summary>Pieces merged with their surroundings cannot be taken alone, and police cars do not park here.</summary>
    private static bool Usable(MeshFilter filter, bool police = false)
    {
        var mesh = filter.sharedMesh;
        if (mesh == null || mesh.name.StartsWith("Combined Mesh")) return false;
        var renderer = filter.GetComponent<MeshRenderer>();
        return renderer != null && renderer.sharedMaterials.All(m => m != null && (police || !m.name.Contains("police")));
    }

    /// <summary>The hydrant and its bolts, read back from the map of the game.</summary>
    private List<Part> Melted(MelonLogger.Instance log, Transform root)
    {
        try
        {
            return root.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.gameObject.activeSelf && !r.name.Contains("_LOD") || r.name == Hydrant).Select(r =>
            {
                var mesh = MeltedMesh.Copy(r, "Grosseto hydrant");
                if (r.isPartOfStaticBatch) _own(mesh);
                return new Part(mesh, r.sharedMaterials.Select(m => (Material)_own(new Material(m) { name = "Grosseto " + m.name })).ToArray(), root.InverseTransformPoint(r.transform.position), Quaternion.Inverse(root.rotation) * r.transform.rotation, r.transform.lossyScale);
            }).ToList();
        }
        catch (Exception e)
        {
            log.Error($"Town: no hydrants: {e}");
            return new List<Part>();
        }
    }

    private static Transform? WithWheels(Transform body)
    {
        var root = body;
        for (var i = 0; i < 4 && root != null; i++, root = root.parent)
            if (root.GetComponentsInChildren<MeshFilter>(true).Count(f => f.name.Contains("Tire") || f.name.Contains("Rim") || f.name.EndsWith("Wheel_LOD0")) >= 4) return root;
        return null;
    }

    private List<Part> Read(Transform root, bool along, bool police = false)
    {
        var found = new List<(MeshFilter Filter, MeshRenderer Renderer)>();
        foreach (var filter in root.GetComponentsInChildren<MeshFilter>(true))
        {
            var name = filter.name;
            if (new[] { "LOD1", "LOD2", "LOD3", "LOD 1", "LOD 2", "LOD 3", "hadow", "ollider" }.Any(name.Contains) || !Usable(filter, police)) continue;
            var on = true;
            for (var t = filter.transform; on && t != null && t != root; t = t.parent) on = t.gameObject.activeSelf;
            if (on) found.Add((filter, filter.GetComponent<MeshRenderer>()));
        }
        if (found.Count == 0) return new List<Part>();

        // Measured from the root, then moved so that it stands on the ground in the middle.
        var turn = Quaternion.Inverse(Quaternion.Euler(0f, root.eulerAngles.y, 0f));
        Vector3 Local(Vector3 p) => turn * (p - root.position);
        Vector3 low = Vector3.one * 1e6f, high = -low;
        foreach (var (filter, _) in found)
        {
            var box = filter.sharedMesh.bounds;
            for (var i = 0; i < 8; i++)
            {
                var corner = Local(filter.transform.TransformPoint(box.center + Vector3.Scale(box.extents, new Vector3((i & 1) * 2 - 1, (i >> 1 & 1) * 2 - 1, (i >> 2) * 2 - 1))));
                (low, high) = (Vector3.Min(low, corner), Vector3.Max(high, corner));
            }
        }
        var middle = new Vector3((low.x + high.x) / 2f, low.y, (low.z + high.z) / 2f);
        // Cars point ahead, everything else has its long side along the wall. A chair already looks ahead.
        var quarter = root.name.Contains("chair") || high.x - low.x > high.z - low.z == !along ? Quaternion.identity : Quaternion.Euler(0f, 90f, 0f);
        var copies = new Dictionary<int, Material>();
        Material Copy(Material m)
        {
            if (!copies.TryGetValue(m.GetInstanceID(), out var copy)) copies[m.GetInstanceID()] = copy = (Material)_own(new Material(m) { name = "Grosseto " + m.name });
            return copy;
        }
        return found.Select(f => new Part(f.Filter.sharedMesh, f.Renderer.sharedMaterials.Select(Copy).ToArray(), quarter * (Local(f.Filter.transform.position) - middle), quarter * turn * f.Filter.transform.rotation, f.Filter.transform.lossyScale)).ToList();
    }
}
