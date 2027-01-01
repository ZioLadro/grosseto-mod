using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Shops;
using HarmonyLib;
using Il2CppFishNet;
using Il2CppFishNet.Managing.Object;
using Il2CppFishNet.Object;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.Map;
using MelonLoader;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The dead drops of Grosseto: copies of the game's own, in its own list and with its own save. They are there from
/// the moment the world opens, whatever is switched off, or the next save would lose what is inside.
/// </summary>
internal static class TownDrops
{
    /// <summary>Metres from the wall to the middle of the box.</summary>
    private const float Depth = 0.02f;
    private const float Width = 0.4f, Height = 0.3f, Thick = 0.04f, Rim = 0.035f;
    private static readonly List<NetworkObject> Models = new();
    private static GameObject? _shelf;
    private static Mesh? _frame, _plate;

    private static IEnumerable<DropSpot> Boxes => DeadDrops.Everything;

    /// <summary>On every PC and before anybody appears, after the officers: same order everywhere, so the numbers match.</summary>
    public static void Prepare(MelonLogger.Instance log, Localizer texts)
    {
        if (_shelf != null) Object.Destroy(_shelf);
        Models.Clear();
        var network = InstanceFinder.NetworkManager;
        // The ones with a counter belong to the first missions.
        DeadDrop? from = null;
        foreach (var drop in Object.FindObjectsOfType<DeadDrop>(true))
            if (!DeadDrops.IsOurs(drop.DeadDropId) && string.IsNullOrEmpty(drop.ItemCountVariable) && (from == null || string.CompareOrdinal(drop.DeadDropId, from.DeadDropId) < 0)) from = drop;
        if (network == null || from == null) throw new InvalidOperationException("the game has no dead drop to copy");
        _shelf = new GameObject("GrossetoMod_Drops");
        // Nothing on it wakes up.
        _shelf.SetActive(false);
        var collection = network.GetPrefabObjects<SinglePrefabObjects>(TownOfficers.Collection, true);
        foreach (var box in Boxes)
        {
            var model = Object.Instantiate(from.gameObject, _shelf.transform);
            model.name = "GrossetoMod_Drop_" + box.Key;
            model.SetActive(true);
            if (box == DeadDrops.Port) Crate(model, texts);
            else Dress(model, box, box == DeadDrops.Tribute ? texts.Get("gang.sign") : TownSupplier.Cards.Values.FirstOrDefault(c => c.Money == box) is { } card ? texts.Get(card.Texts + ".sign") : null);
            var drop = model.GetComponent<DeadDrop>();
            drop._deadDropId = box.Id;
            drop.BakedGUID = box.Guid;
            drop.LocalizedName = TownPeople.Tell(from.LocalizedName, $"grossetomod.drop.{box.Key}.name", texts.Get($"drop.{box.Key}.name"));
            drop.LocalizedDescription = TownPeople.Tell(from.LocalizedDescription, $"grossetomod.drop.{box.Key}.where", texts.Get($"drop.{box.Key}.where"));
            drop.Region = (EMapRegion)(int)ClientBook.Region.Value;
            drop.Storage.BakedGUID = box.ContentsGuid;
            drop.Storage.SlotCount = box == DeadDrops.Port ? DeadDrops.PortSlots : DeadDrops.Slots;
            drop.Storage.DisplayRowCount = 2;
            var thing = model.GetComponent<NetworkObject>();
            // Not the one standing in the scene.
            thing.SceneId = 0;
            // The game's belong to the network object of the map, and would be given to the players only through it.
            thing.IsNested = false;
            thing.ParentNetworkObject = null;
            collection.AddObject(thing, false);
            Models.Add(thing);
        }
        if (!InstanceFinder.IsServer) return;
        var i = 0;
        foreach (var box in Boxes)
        {
            var at = TownWorld.ToWorld(box.Wall + box.Out * Depth);
            var made = network.GetPooledInstantiated(Models[i++], at, Quaternion.Euler(0f, box.Degrees, 0f), true);
            network.ServerManager.Spawn(made, null, default);
        }
        log.Msg($"Town: {i} dead drops");
    }

    /// <summary>The crates are a thing of the town: here there is only what opens when one looks at them.</summary>
    private static void Crate(GameObject model, Localizer texts)
    {
        foreach (var part in model.GetComponentsInChildren<MeshRenderer>(true)) part.enabled = false;
        var hopper = model.transform.Find("Dead drop hopper");
        // The group would turn them on again, and the sounds are those of a metal door.
        Object.DestroyImmediate(hopper.GetComponent<LODGroup>());
        Object.DestroyImmediate(hopper.GetComponent<Il2CppScheduleOne.Storage.StorageDoorAnimation>());
        hopper.Find("dead drop hopper").GetComponent<BoxCollider>().enabled = false;
        var (low, high) = Core.Map.PortCrates.Around;
        var box = model.GetComponent<BoxCollider>();
        box.center = new Vector3(low.X + high.X, low.Y + high.Y, low.Z + high.Z) / 2f;
        box.size = new Vector3(high.X - low.X, high.Y - low.Y, high.Z - low.Z);
        // Lit when there is something inside, as on the boxes of the game.
        hopper.Find("Point Light").localPosition = new Vector3(0f, 1.1f, high.Z + 0.2f);
        model.GetComponent<Il2CppScheduleOne.Storage.StorageEntity>().StorageEntityName = texts.Get("export.crate");
    }

    /// <summary>
    /// The frame and the sign of the game's boxes are melted into the scene of Hyland Point and would be drawn there: new
    /// ones, of the same size and material. The door, which moves, is the game's. The box for the money looks like those
    /// of the other suppliers: red, with a name.
    /// </summary>
    private static void Dress(GameObject model, DropSpot box, string? name)
    {
        var hopper = model.transform.Find("Dead drop hopper");
        // Without a player nearby the game hides its own: the copies would stay hidden.
        foreach (var part in model.GetComponentsInChildren<MeshRenderer>(true)) part.enabled = true;
        var body = hopper.Find("dead drop hopper").GetComponent<MeshRenderer>();
        var icon = hopper.Find("Icon").GetComponent<MeshRenderer>();
        var far = body.transform.Find("Frame_LOD1").GetComponent<MeshRenderer>();
        body.enabled = far.enabled = false;
        // The group would turn them on again.
        Object.DestroyImmediate(hopper.GetComponent<LODGroup>());
        body.transform.Find("Door/Door_LOD1").GetComponent<MeshRenderer>().enabled = false;
        Add("Frame", _frame ??= Frame(), body.sharedMaterial, Vector3.zero, Vector3.one);
        Object.DestroyImmediate(icon.GetComponent<MeshFilter>());
        Add("Sign", _plate ??= Plate(), icon.sharedMaterial, icon.transform.localPosition + Vector3.forward * 0.005f, Vector3.one * 0.11f);
        icon.enabled = false;
        if (name == null) return;
        SupplierStash? other = null;
        foreach (var stash in Object.FindObjectsOfType<SupplierStash>(true))
            if (stash.transform.Find("Dead drop hopper/dead drop hopper/Door/Label") != null) other = stash;
        if (other == null) return;
        const string Door = "Dead drop hopper/dead drop hopper/Door";
        model.transform.Find(Door).GetComponent<MeshRenderer>().sharedMaterials = other.transform.Find(Door).GetComponent<MeshRenderer>().sharedMaterials;
        var label = Object.Instantiate(other.transform.Find(Door + "/Label").gameObject, model.transform.Find(Door), false);
        label.GetComponent<MeshRenderer>().enabled = true;
        var letters = label.GetComponent<Il2CppTMPro.TextMeshPro>();
        letters.text = name;
        // The door is as wide as the names of the game's own suppliers.
        const int Fits = 7;
        if (name.Length > Fits)
        {
            letters.enableAutoSizing = false;
            letters.fontSize *= 0.82f * Mathf.Min(1f, 8f / name.Length);
        }
        if (box != DeadDrops.Tribute) return;
        // To be read in the shade.
        letters.color = new Color(0.93f, 0.88f, 0.76f);

        void Add(string part, Mesh mesh, Material material, Vector3 at, Vector3 scale)
        {
            var made = new GameObject(part);
            made.transform.SetParent(hopper, false);
            made.transform.localPosition = at;
            made.transform.localScale = scale;
            made.AddComponent<MeshFilter>().sharedMesh = mesh;
            made.AddComponent<MeshRenderer>().sharedMaterial = material;
        }
    }

    /// <summary>Four bars around the door, looking along z.</summary>
    private static Mesh Frame()
    {
        const float X = Width / 2f, Y = Height / 2f;
        var corners = new List<Vector3>();
        Bar(-X, -Y, X, -Y + Rim);
        Bar(-X, Y - Rim, X, Y);
        Bar(-X, -Y + Rim, -X + Rim, Y - Rim);
        Bar(X - Rim, -Y + Rim, X, Y - Rim);
        return Shape("GrossetoDropFrame", corners, null);

        void Bar(float x0, float y0, float x1, float y1)
        {
            const float Z = Thick / 2f;
            Vector3 a = new(x0, y0, Z), b = new(x1, y0, Z), c = new(x1, y1, Z), d = new(x0, y1, Z), back = Vector3.back * Thick;
            Face(a, b, c, d);
            Face(b, a, a + back, b + back);
            Face(c, b, b + back, c + back);
            Face(d, c, c + back, d + back);
            Face(a, d, d + back, a + back);
        }

        void Face(Vector3 a, Vector3 b, Vector3 c, Vector3 d) => corners.AddRange(new[] { a, b, c, a, c, d });
    }

    private static Mesh Plate()
    {
        Vector3 a = new(-0.5f, -0.5f), b = new(0.5f, -0.5f), c = new(0.5f, 0.5f), d = new(-0.5f, 0.5f);
        Vector2 A = new(1f, 0f), B = new(0f, 0f), C = new(0f, 1f), D = new(1f, 1f);
        return Shape("GrossetoDropSign", new List<Vector3> { a, b, c, a, c, d }, new[] { A, B, C, A, C, D });
    }

    private static Mesh Shape(string name, List<Vector3> corners, Vector2[]? uv)
    {
        // Corners are not shared, so every face keeps its own normal.
        var mesh = new Mesh { name = name, hideFlags = HideFlags.HideAndDontSave };
        mesh.vertices = new Il2CppStructArray<Vector3>(corners.ToArray());
        if (uv != null) mesh.uv = new Il2CppStructArray<Vector2>(uv);
        mesh.triangles = new Il2CppStructArray<int>(Enumerable.Range(0, corners.Count).ToArray());
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    /// <summary>The world is gone, and the boxes with it.</summary>
    public static void Forget()
    {
        Models.Clear();
        if (_shelf != null) Object.Destroy(_shelf);
        _shelf = null;
    }

    /// <summary>Where the player is expected to collect something in town.</summary>
    public static IEnumerable<Vector3> Waiting()
    {
        var quests = Il2CppScheduleOne.Quests.DeaddropQuest.DeaddropQuests;
        for (var i = 0; i < quests.Count; i++)
            if (quests[i] is { } quest && quest != null && quest.Drop is { } drop && drop != null && DeadDrops.IsOurs(drop.DeadDropId)) yield return drop.transform.position;
    }

    /// <summary>Set while a supplier of Grosseto fills a box.</summary>
    private static bool _ours;

    [HarmonyPatch(typeof(Supplier), nameof(Supplier.CompleteDeaddrop))]
    private static class FillPatch
    {
        private static void Prefix(Supplier __instance) => _ours = TownSupplier.Cards.ContainsKey(__instance.ID);

        private static void Finalizer() => _ours = false;
    }

    /// <summary>
    /// The game has one list for everybody: without this the suppliers of Hyland Point would leave goods in Grosseto,
    /// and ours there. After the game and S1API have chosen, since their choice includes the boxes of both.
    /// </summary>
    [HarmonyPatch(typeof(DeadDrop), nameof(DeadDrop.GetRandomEmptyDrop))]
    [HarmonyPriority(Priority.Last)]
    private static class ChoicePatch
    {
        private static void Postfix(Vector3 __0, ref DeadDrop? __result)
        {
            var empty = new List<DeadDrop>();
            var all = DeadDrop.DeadDrops;
            for (var i = 0; i < all.Count; i++)
                if (all[i] is { } drop && drop != null && drop.Storage.ItemCount == 0 && (_ours ? DeadDrops.ForGoods(drop.DeadDropId) : !DeadDrops.IsOurs(drop.DeadDropId))) empty.Add(drop);
            var near = empty.OrderBy(d => Vector3.Distance(d.transform.position, __0)).ToList();
            var choice = _ours ? DeadDrops.OurCandidates(near.Count) : DeadDrops.Candidates(near.Count);
            __result = choice.Count == 0 ? null : near[choice[UnityEngine.Random.Range(0, choice.Count)]];
        }
    }
}
