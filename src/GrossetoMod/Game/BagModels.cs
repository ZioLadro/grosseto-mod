using GrossetoMod.Core.Gear;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.Avatar;
using Il2CppScheduleOne.Core.Avatar;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The bags as they are worn. The game's wardrobe has none: these are made by the code, on a copy of one of its accessories,
/// so that the game itself puts them on players, on every PC and in its own screens, and paints them.
/// </summary>
internal static class BagModels
{
    /// <summary>An accessory with a single stiff piece that can be painted.</summary>
    private const string Template = "beerhat";
    private const string Main = "Bag", Trim = "Trim";

    /// <summary>The bones of a person at rest, feet at the origin, looking along z. Metres.</summary>
    private static readonly Vector3 Hips = new(0f, 1f, 0f), Chest = new(0f, 1.36f, 0f);

    private static readonly Dictionary<string, AvatarObject> Made = new();
    private static GameObject? _store;

    public static AvatarObject Worn(Bag bag)
    {
        if (!Made.TryGetValue(bag.Id, out var made) || made == null) Made[bag.Id] = made = Make(bag);
        // The list is the game's, and it is the same for the whole session.
        AvatarObjectLibrary._avatarObjects[bag.Id] = made;
        return made;
    }

    /// <summary>Alone, to be photographed: pale where it will be painted, but not white, or the lamps would wash its faces out.</summary>
    public static GameObject Alone(Bag bag)
    {
        var root = new GameObject("Grosseto_" + bag.Key);
        Dress(root.transform, bag, new Color(0.62f, 0.62f, 0.62f));
        return root;
    }

    private static AvatarObject Make(Bag bag)
    {
        if (_store == null)
        {
            _store = new GameObject("GrossetoBags");
            Object.DontDestroyOnLoad(_store);
            _store.SetActive(false);
        }
        var worn = Object.Instantiate(AvatarObjectLibrary._avatarObjects[Template], _store.transform);
        worn.name = "Grosseto_" + bag.Key;
        worn._id = bag.Id;
        worn._flags = new Il2CppStructArray<EAvatarObjectFlags>(0);
        var piece = worn._attachments[0];
        // Someone else's mesh, and whatever hangs from it.
        for (var i = piece.transform.childCount - 1; i >= 0; i--)
            if (piece.transform.GetChild(i) != piece._alignmentPoint) Object.DestroyImmediate(piece.transform.GetChild(i).gameObject);
        piece._anchor = bag == Bags.FannyPack ? EAttachmentAnchor.Hips : EAttachmentAnchor.UpperSpine;
        piece._alignmentPoint.localPosition = bag == Bags.FannyPack ? Hips : Chest;
        piece._alignmentPoint.localRotation = Quaternion.identity;
        var painted = Dress(piece.transform, bag, Color.white);
        foreach (var mapping in piece.GetComponent<AttachmentColorApplicator>()._colorMappings)
            mapping.Meshes = new Il2CppReferenceArray<AttachmentColorApplicator.MeshSelection>(new[]
            {
                new AttachmentColorApplicator.MeshSelection { Renderer = painted, MaterialIndices = new Il2CppStructArray<int>(new[] { 0 }), MaterialPropertyNames = new Il2CppStringArray(0) },
            });
        return worn;
    }

    /// <returns>The part that takes the color chosen by the player.</returns>
    private static Renderer Dress(Transform parent, Bag bag, Color color)
    {
        var (cloth, trim) = (new Shapes(), new Shapes());
        if (bag == Bags.FannyPack) FannyPack(cloth, trim);
        else if (bag == Bags.Backpack) Backpack(cloth, trim);
        else Duffel(cloth, trim);
        Renderer Piece(string name, Shapes shape, Color color)
        {
            var piece = new GameObject(name);
            piece.transform.SetParent(parent, false);
            piece.AddComponent<MeshFilter>().sharedMesh = shape.Build("Grosseto_" + bag.Key + name);
            var renderer = piece.AddComponent<MeshRenderer>();
            var paint = new Material(Shader.Find("Universal Render Pipeline/Lit")) { hideFlags = HideFlags.HideAndDontSave };
            paint.SetColor("_BaseColor", color);
            paint.SetFloat("_Smoothness", 0.12f);
            renderer.sharedMaterial = paint;
            return renderer;
        }
        Piece(Trim, trim, new Color(0.13f, 0.13f, 0.14f));
        return Piece(Main, cloth, color);
    }

    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    /// <summary>Away from the middle of the body, for whatever goes round it.</summary>
    private static Vector3 Outwards(Vector3 at) => V(at.x, 0f, at.z).normalized;

    private static void FannyPack(Shapes cloth, Shapes trim)
    {
        const float y = 1.05f;
        var belt = Enumerable.Range(0, 21).Select(i => i % 20 * 2f * Mathf.PI / 20f).Select(turn => V(0.170f * Mathf.Sin(turn), y, 0.010f + 0.134f * Mathf.Cos(turn))).ToList();
        trim.Sweep(belt, 0.018f, 0.005f, Outwards);
        cloth.Loft(0, 0.6f, (V(-0.105f, y, 0.142f), 0.03f, 0.014f), (V(-0.085f, y, 0.158f), 0.05f, 0.036f), (V(0f, y - 0.004f, 0.166f), 0.062f, 0.046f), (V(0.085f, y, 0.158f), 0.05f, 0.036f), (V(0.105f, y, 0.142f), 0.03f, 0.014f));
        trim.Box(V(0f, y + 0.022f, 0.208f), V(0.13f, 0.007f, 0.012f)).Box(V(0.066f, y + 0.016f, 0.212f), V(0.008f, 0.022f, 0.008f));
    }

    private static void Backpack(Shapes cloth, Shapes trim)
    {
        cloth.Loft(1, 0.45f, (V(0f, 1.02f, -0.205f), 0.06f, 0.125f), (V(0f, 1.05f, -0.21f), 0.08f, 0.15f), (V(0f, 1.3f, -0.21f), 0.08f, 0.15f), (V(0f, 1.44f, -0.205f), 0.07f, 0.135f), (V(0f, 1.5f, -0.195f), 0.04f, 0.095f));
        // The pocket in front.
        cloth.Loft(1, 0.4f, (V(0f, 1.06f, -0.295f), 0.02f, 0.095f), (V(0f, 1.08f, -0.3f), 0.034f, 0.11f), (V(0f, 1.21f, -0.3f), 0.034f, 0.11f), (V(0f, 1.24f, -0.29f), 0.016f, 0.095f));
        trim.Box(V(0f, 1.222f, -0.328f), V(0.17f, 0.008f, 0.012f)).Box(V(0f, 1.345f, -0.291f), V(0.24f, 0.01f, 0.012f)).Box(V(0.1f, 1.325f, -0.297f), V(0.01f, 0.04f, 0.008f));
        trim.Sweep(Shapes.Curve(4, V(-0.035f, 1.49f, -0.19f), V(-0.025f, 1.535f, -0.19f), V(0.025f, 1.535f, -0.19f), V(0.035f, 1.49f, -0.19f)), 0.01f, 0.005f, _ => Vector3.up);
        foreach (var side in new[] { -1f, 1f })
            trim.Sweep(Shapes.Curve(5, V(side * 0.075f, 1.47f, -0.145f), V(side * 0.085f, 1.535f, -0.06f), V(side * 0.092f, 1.535f, 0.03f), V(side * 0.1f, 1.45f, 0.115f), V(side * 0.115f, 1.3f, 0.135f), V(side * 0.155f, 1.17f, 0.07f), V(side * 0.15f, 1.1f, -0.06f), V(side * 0.11f, 1.08f, -0.15f)),
                0.02f, 0.007f, at => (at - V(side * 0.09f, Mathf.Min(at.y, 1.42f), 0f)).normalized);
    }

    private static void Duffel(Shapes cloth, Shapes trim)
    {
        const float y = 1.14f, z = -0.255f;
        cloth.Loft(0, 0.85f, (V(-0.285f, y, z), 0.1f, 0.1f), (V(-0.265f, y, z), 0.125f, 0.12f), (V(0.265f, y, z), 0.125f, 0.12f), (V(0.285f, y, z), 0.1f, 0.1f));
        // Two bands round it, the zip and the handles.
        foreach (var x in new[] { -0.13f, 0.13f })
        {
            trim.Loft(0, 0.85f, (V(x - 0.018f, y, z), 0.13f, 0.125f), (V(x + 0.018f, y, z), 0.13f, 0.125f));
            trim.Loft(0, 0.85f, (V(x * 2.12f - 0.005f, y, z), 0.128f, 0.123f), (V(x * 2.12f + 0.005f, y, z), 0.128f, 0.123f));
        }
        trim.Box(V(0f, y + 0.126f, z), V(0.5f, 0.008f, 0.016f));
        trim.Sweep(Shapes.Curve(5, V(-0.13f, y + 0.1f, z - 0.09f), V(-0.07f, y + 0.17f, z - 0.05f), V(0.07f, y + 0.17f, z - 0.05f), V(0.13f, y + 0.1f, z - 0.09f)), 0.012f, 0.005f, _ => Vector3.back);
        // Across the chest, from the right hip to the left shoulder.
        trim.Sweep(Shapes.Curve(6, V(-0.2f, y + 0.1f, z + 0.04f), V(-0.14f, 1.44f, -0.13f), V(-0.09f, 1.54f, -0.03f), V(-0.07f, 1.5f, 0.09f), V(0.02f, 1.34f, 0.145f), V(0.12f, 1.18f, 0.12f), V(0.185f, 1.1f, 0.01f), V(0.2f, y - 0.03f, -0.13f), V(0.21f, y + 0.05f, z + 0.11f)),
            0.022f, 0.006f, at => at.y > 1.5f ? Vector3.up : (at - V(0f, Mathf.Min(at.y, 1.44f), 0f)).normalized);
    }
}
