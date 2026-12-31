using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.Growing;
using Il2CppScheduleOne.StationFramework;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The poppy: the game has no model of it. Few flat faces in the colors of its own plants. Everything that happens to a plant or to a
/// leaf stays the game's: these shapes take the place of those of the coca on copies of its objects.
/// </summary>
internal static class PoppyModels
{
    private const int Stems = 20, Young = 12;
    /// <summary>Metres, from the soil to the tallest pod.</summary>
    private const float Tall = 0.8f;
    private static readonly Color Leaf = new(0.33f, 0.47f, 0.33f), Stem = new(0.42f, 0.55f, 0.32f), Ripe = new(0.55f, 0.62f, 0.4f), Crown = new(0.42f, 0.4f, 0.24f),
        Petal = new(0.76f, 0.11f, 0.07f), Heart = new(0.09f, 0.07f, 0.08f);

    private static readonly Dictionary<string, Mesh> Meshes = new();
    private static readonly Dictionary<Color, Material> Paints = new();

    private static Mesh Known(string name, Func<Shapes> shape) => Meshes.TryGetValue(name, out var mesh) && mesh != null ? mesh : Meshes[name] = shape().Build("GrossetoPoppy" + name);

    private static Material Paint(Color color, Material model) => Paints.TryGetValue(color, out var paint) && paint != null ? paint : Paints[color] = StationPieces.Painted(model, color);

    /// <summary>Lies along y, the crown up and the cut stem down, as the leaf of the game in its own mesh.</summary>
    private static Mesh Capsule => Known("Pod", () => new Shapes()
        .Loft(1, 1f, Slice(-0.085f, 0.0035f), Slice(-0.022f, 0.0035f), Slice(-0.017f, 0.008f), Slice(-0.004f, 0.019f), Slice(0.014f, 0.027f), Slice(0.032f, 0.026f), Slice(0.047f, 0.015f), Slice(0.051f, 0.009f)));

    private static Mesh Lid => Known("Crown", () => new Shapes().Loft(1, 1f, Slice(0.049f, 0.011f), Slice(0.054f, 0.022f), Slice(0.058f, 0.02f), Slice(0.06f, 0.006f)));

    private static (Vector3, float, float) Slice(float y, float half) => (new Vector3(0f, y, 0f), half, half);

    /// <summary>In a copy of anything of the game with coca leaves in it, each leaf becomes a pod.</summary>
    public static void Podify(GameObject copy)
    {
        // The groups would turn on again what is hidden here.
        foreach (var group in copy.GetComponentsInChildren<LODGroup>(true)) Object.DestroyImmediate(group);
        foreach (var filter in copy.GetComponentsInChildren<MeshFilter>(true).ToArray())
        {
            if (filter.name != "Leaf" || filter.transform.parent == null || filter.transform.parent.name != "Coca leaf") continue;
            var renderer = filter.GetComponent<MeshRenderer>();
            var model = renderer.sharedMaterial;
            filter.sharedMesh = Capsule;
            renderer.sharedMaterial = Paint(Ripe, model);
            Part(filter.transform, "Crown", Lid, Crown, model);
            if (filter.GetComponent<BoxCollider>() is { } box && box != null) (box.center, box.size) = (Vector3.zero, new Vector3(0.06f, 0.14f, 0.06f));
            if (filter.transform.parent.GetComponent<BoxCollider>() is { } held && held != null) (held.center, held.size) = (Vector3.zero, new Vector3(0.05f, 0.05f, 0.1f));
            if (filter.transform.parent.Find("Stem") is { } stem && stem != null) stem.gameObject.SetActive(false);
        }
    }

    /// <summary>Three pods, for the picture of the item.</summary>
    public static GameObject Bunch(GameObject leaf)
    {
        var bunch = new GameObject("GrossetoPods");
        foreach (var (x, y, z, tilt, turn) in new[] { (0f, 0.012f, 0f, 0f, 0f), (-0.05f, -0.005f, 0.012f, 22f, 60f), (0.05f, -0.008f, 0.012f, -24f, 130f) })
        {
            var pod = new GameObject("Pod");
            pod.transform.SetParent(bunch.transform, false);
            pod.transform.localPosition = new Vector3(x, y, z);
            pod.transform.localEulerAngles = new Vector3(0f, turn, tilt);
            var model = leaf.GetComponentInChildren<MeshRenderer>(true).sharedMaterial;
            Part(pod.transform, "Pod", Capsule, Ripe, model);
            Part(pod.transform, "Crown", Lid, Crown, model);
        }
        return bunch;
    }

    private static GameObject Part(Transform parent, string name, Mesh mesh, Color color, Material model)
    {
        var part = new GameObject("Grosseto" + name) { layer = parent.gameObject.layer };
        part.transform.SetParent(parent, false);
        part.AddComponent<MeshFilter>().sharedMesh = mesh;
        part.AddComponent<MeshRenderer>().sharedMaterial = Paint(color, model);
        return part;
    }

    /// <summary>Where a stem starts and ends, in the pot. The same for every plant: the game turns each one its own way.</summary>
    private static (Vector3 Foot, Vector3 Head, Vector3 Way) Line(int i, float grown)
    {
        // Seeds of a sunflower: evenly spread, however many.
        var turn = i * 2.39996f;
        var far = Mathf.Sqrt((i + 0.5f) / Stems);
        var side = new Vector3(Mathf.Cos(turn), 0f, Mathf.Sin(turn));
        var high = Tall * (1f - 0.38f * far - 0.12f * (i * 7 % 5) / 4f) * grown;
        var foot = side * (0.075f * far);
        var head = foot + side * (0.16f * far * grown) + Vector3.up * high;
        return (foot, head, (Vector3.up + side * (0.35f * far)).normalized);
    }

    private static Shapes Stalk(Shapes shapes, int i, float grown, float shorter = 0f)
    {
        var (foot, head, way) = Line(i, grown);
        head -= way * shorter;
        var middle = (foot + head) / 2f + new Vector3(head.x - foot.x, 0f, head.z - foot.z) * -0.15f;
        return shapes.Sweep(Shapes.Curve(2, foot, middle, head), 0.0035f, 0.0035f, null, 5);
    }

    /// <summary>The leaves at the foot, bent over the edge of the pot.</summary>
    private static Shapes Leaves(float grown)
    {
        var shapes = new Shapes();
        for (var i = 0; i < 12; i++)
        {
            var turn = i * 2.39996f + 0.4f;
            Vector3 side = new(Mathf.Cos(turn), 0f, Mathf.Sin(turn)), across = new(-side.z, 0f, side.x);
            var size = grown * (0.75f + 0.25f * (i * 5 % 7) / 6f);
            var up = 0.35f + 0.65f * (i % 3) / 2f;
            Vector3 At(float t) => side * (0.02f + 0.24f * t * size) + Vector3.up * (size * (0.16f * up * Mathf.Sin(t * 2.4f) + 0.02f));
            // Its edge goes in and out, as on the real one.
            var wide = new[] { 0.006f, 0.022f, 0.016f, 0.034f, 0.022f, 0.03f, 0.014f, 0.016f, 0.001f };
            for (var k = 0; k + 1 < wide.Length; k++)
            {
                Vector3 a = At(k / 8f), b = At((k + 1) / 8f), low = Vector3.down * (0.35f * size);
                var (wa, wb) = (wide[k] * size, wide[k + 1] * size);
                shapes.Sheet(a, b, b + across * wb - low * wb, a + across * wa - low * wa);
                shapes.Sheet(a, b, b - across * wb - low * wb, a - across * wa - low * wa);
            }
        }
        return shapes;
    }

    private static Shapes Bud(Shapes shapes, int i, float grown)
    {
        var (_, head, way) = Line(i, grown);
        // Closed, they hang down.
        var side = new Vector3(way.x, 0f, way.z).normalized;
        if (side == Vector3.zero) side = Vector3.right;
        Vector3 neck = head + side * 0.018f + Vector3.down * 0.004f, down = (Vector3.down + side * 0.4f).normalized;
        return Round(shapes.Sweep(new[] { head, neck }, 0.0035f, 0.0035f, null, 5), neck, down, (0f, 0.005f), (0.012f, 0.014f), (0.026f, 0.013f), (0.04f, 0.004f));
    }

    private static void Bloom(Shapes petals, Shapes hearts, int i, float grown)
    {
        var (_, head, way) = Line(i, grown);
        var a = Vector3.Cross(way, Vector3.right).normalized;
        var b = Vector3.Cross(way, a);
        for (var p = 0; p < 4; p++)
        {
            var turn = p * Mathf.PI / 2f + i;
            Vector3 Out(float by, float far, float up) => head + (a * Mathf.Cos(turn + by) + b * Mathf.Sin(turn + by)) * far + way * (up + (p % 2) * 0.003f);
            var (left, right) = (Out(-0.75f, 0.036f, 0.022f), Out(0.75f, 0.036f, 0.022f));
            petals.Sheet(head, left, Out(-0.45f, 0.058f, 0.032f), Out(0f, 0.05f, 0.022f));
            petals.Sheet(head, right, Out(0.45f, 0.058f, 0.032f), Out(0f, 0.05f, 0.022f));
        }
        Round(hearts, head, way, (0.002f, 0.012f), (0.01f, 0.014f), (0.02f, 0.008f));
    }

    private static Shapes Round(Shapes shapes, Vector3 from, Vector3 way, params (float Far, float Half)[] slices)
    {
        // A tube whose width changes is a pile of short ones: closed pieces that touch.
        for (var k = 0; k + 1 < slices.Length; k++) shapes.Cone(from + way * slices[k].Far, from + way * slices[k + 1].Far, slices[k].Half, slices[k + 1].Half, 6);
        return shapes;
    }

    /// <summary>The coca of the game with the stages of a poppy, and pods to cut where its leaves are.</summary>
    public static void Grow(Plant plant)
    {
        var last = plant.FinalGrowthStage;
        var site = last.GrowthSites[0];
        var leafPaint = site.GetComponent<MeshRenderer>().sharedMaterial;
        var stemPaint = last.transform.Find("Stem").GetComponent<MeshRenderer>().sharedMaterial;
        var pick = Object.Instantiate(site.GetComponentInChildren<PlantHarvestable>(true).gameObject, plant.transform);
        Podify(pick);
        for (var s = 0; s < plant.GrowthStages.Length; s++)
        {
            var stage = plant.GrowthStages[s].transform;
            while (stage.childCount > 0) Object.DestroyImmediate(stage.GetChild(0).gameObject);
            var age = (s + 1f) / plant.GrowthStages.Length;
            Part(stage, "Leaves", Known("Leaves" + s, () => Leaves(Mathf.Min(1f, 0.15f + age * 1.1f))), Leaf, leafPaint);
            var grown = Mathf.Clamp01((s - 2) / 6f);
            if (s == plant.GrowthStages.Length - 1 || grown <= 0f) continue;
            Part(stage, "Stems", Known("Stems" + s, () => Enumerable.Range(0, Young).Aggregate(new Shapes(), (all, i) => Stalk(all, i, grown))), Stem, stemPaint);
            // They open one after the other.
            bool Open(int i) => s >= 9 || s == 8 && i % 3 != 0 || s == 7 && i % 3 == 0;
            var closed = Enumerable.Range(0, Young).Where(i => s >= 4 && !Open(i)).ToList();
            var open = Enumerable.Range(0, Young).Where(Open).ToList();
            if (closed.Count > 0) Part(stage, "Buds", Known("Buds" + s, () => closed.Aggregate(new Shapes(), (all, i) => Bud(all, i, grown))), Stem, stemPaint);
            if (open.Count == 0) continue;
            Shapes petals = new(), hearts = new();
            foreach (var i in open) Bloom(petals, hearts, i, grown);
            Part(stage, "Petals", Known("Petals" + s, () => petals), Petal, leafPaint);
            Part(stage, "Hearts", Known("Hearts" + s, () => hearts), Heart, stemPaint);
        }
        var sites = new Transform[Stems];
        for (var i = 0; i < Stems; i++)
        {
            var (_, head, way) = Line(i, 1f);
            // The game turns off the whole place when its pod is cut: the stem goes with it.
            var place = Part(last.transform, "Site" + i, Known("Stalk" + i, () => Stalk(new Shapes(), i, 1f, 0.06f)), Stem, stemPaint);
            var pod = Object.Instantiate(pick, place.transform);
            pod.name = "GrossetoPod";
            pod.transform.localScale = Vector3.one;
            pod.transform.localRotation = Quaternion.LookRotation(-way, Vector3.forward);
            pod.transform.localPosition = head;
            sites[i] = place.transform;
        }
        last.GrowthSites = new Il2CppReferenceArray<Transform>(sites);
        Object.DestroyImmediate(pick);
    }

    /// <summary>The leaf that the player throws into the cauldron.</summary>
    public static StationItem ForTheCauldron(StationItem leaf) => StationPieces.Remade("poppy pod", leaf.gameObject, Podify).GetComponent<StationItem>();
}
