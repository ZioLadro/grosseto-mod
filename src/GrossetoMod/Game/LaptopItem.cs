using GrossetoMod.Core.Localization;
using MelonLoader;
using S1API.Building;
using S1API.Items;
using S1API.Items.Buildable;
using S1API.Shops;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The laptop as a shop item and as a placed object. It is registered even when the
/// video poker is switched off, or saves that contain one would refer to an unknown item.
/// </summary>
internal sealed class LaptopItem
{
    /// <summary>Written into save files: never change it.</summary>
    public const string Id = "grossetomod:laptop";
    private const float ScanSeconds = 1f;
    private const string ScreenName = "GrossetoLaptopScreen";

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly float _price;
    private readonly Action _onUsed;
    private readonly HashSet<int> _wired = new();
    private S1API.Items.Buildable.BuildableItemDefinition? _definition;
    private GameObject? _model;
    private float _nextScan;

    public LaptopItem(MelonLogger.Instance log, Localizer texts, float price, Action onUsed)
    {
        _log = log;
        _texts = texts;
        _price = price;
        _onUsed = onUsed;
        BuildEvents.OnBuildableItemInitialized += OnBuilt;
    }

    public bool Registered => _definition != null;

    /// <summary>Must run after the game's item registry exists and before the save's objects load.</summary>
    public void Register(string moment)
    {
        try
        {
            if (_definition != null)
            {
                ItemManager.EnsureItemRegistered(_definition);
                return;
            }
            if (_model == null) _model = BuildFromTheGame() ?? BuildModel();
            _definition = FurnitureCreator.CreateBuilder()
                .WithBasicInfo(Id, _texts.Get("laptop.name"), _texts.Get("laptop.description"))
                .WithModel(_model)
                .WithPlacement(FurniturePlacementMode.Grid)
                .WithFootprint(2, 1)
                .WithBuildSound(S1API.Items.Buildable.BuildSoundType.Wood)
                .WithPricing(_price, 0.5f)
                .WithStackLimit(1)
                .WithGeneratedIcon(256)
                .Build();
            GameApi.KeepLoaded(Id);
            _log.Msg($"Laptop registered ({moment})");
        }
        catch (Exception e)
        {
            _log.Error($"Laptop registration failed ({moment}): {e}");
        }
    }

    public void AddToShops()
    {
        if (_definition == null) return;
        var added = ShopManager.AddToCompatibleShops(_definition);
        var sellers = string.Join(", ", ShopManager.FindShopsByItem(Id).Select(s => s.Name));
        _log.Msg($"Laptop added to {added} shops. Sold by: {(sellers.Length == 0 ? "nobody" : sellers)}");
    }

    public bool GiveToPlayer() => _definition != null && GameApi.TryGiveItem(_definition.CreateInstance(1).ToS1());

    /// <summary>Placed objects die with their save.</summary>
    public void ForgetPlaced() => _wired.Clear();

    /// <summary>
    /// Finds placed laptops that S1API did not announce: its event relies on patching a game
    /// method, which can be skipped when the IL2CPP compiler inlines the call.
    /// </summary>
    public void Update()
    {
        if (Time.unscaledTime < _nextScan) return;
        _nextScan = Time.unscaledTime + ScanSeconds;
        foreach (var (id, item) in GameApi.PlacedItems())
            if (id == Id) Wire(item, "scan");
    }

    private void OnBuilt(BuildEventArgs args)
    {
        if (args.ItemId == Id && args.GameObject != null) Wire(args.GameObject, "event");
    }

    private void Wire(GameObject target, string source)
    {
        if (!_wired.Add(target.GetInstanceID())) return;
        try
        {
            AddPrompt(target);
            _log.Msg($"Laptop ready to use at {target.transform.position} (found by {source})");
        }
        catch (Exception e)
        {
            // One unusable laptop must not switch the whole module off.
            _log.Error($"Laptop found by {source} cannot be used: {e}");
        }
    }

    private void AddPrompt(GameObject target)
    {
        ReachBox.RemoveHiddenTemplate(target);
        var screen = target.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == ScreenName);
        // Slightly larger than the model, so it is hit first, and still inside the 1 x 0.5 m footprint.
        ReachBox.Add(screen != null ? screen.parent : target.transform, new Vector3(0f, 0.6f, 0f), new Vector3(0.98f, 1.22f, 0.49f),
            _texts.Get("laptop.use"), 3.5f, screen, _onUsed);
    }

    /// <summary>
    /// A wooden desk of the game, narrowed to the footprint, and a laptop put together from its old computer: the
    /// keyboard on the flattened case, the thinned screen behind it, the mouse at its side.
    /// </summary>
    private GameObject? BuildFromTheGame()
    {
        const string table = "built:woodsquaretable", computer = "built:launderingstation/oldcomputer";
        const float high = 0.77f;
        var root = new GameObject("GrossetoLaptopModel");
        Object.DontDestroyOnLoad(root);
        root.SetActive(false);
        try
        {
            var pieces = new TownModels(new[] { table, computer }, new List<(string, MeshFilter)>(), made =>
            {
                made.hideFlags = HideFlags.HideAndDontSave;
                return made;
            });
            if (pieces.Missing.Count > 0) throw new InvalidOperationException("missing " + string.Join(", ", pieces.Missing));

            void Put(string source, string[] names, Vector3 at, Quaternion turn, Vector3 scale)
            {
                var group = new GameObject("Group").transform;
                group.SetParent(root.transform, false);
                group.localPosition = at;
                group.localRotation = turn;
                group.localScale = scale;
                var found = pieces.Find(source)!.Where(p => names.Any(n => p.Mesh.name == n || p.Mesh.name.StartsWith(n + "."))).ToList();
                if (found.Count == 0) throw new InvalidOperationException($"no {names[0]} in {source}");
                foreach (var part in found)
                {
                    var piece = new GameObject(part.Mesh.name);
                    piece.transform.SetParent(group, false);
                    piece.transform.localPosition = part.At;
                    piece.transform.localRotation = part.Turn;
                    piece.transform.localScale = part.Scale;
                    piece.AddComponent<MeshFilter>().sharedMesh = part.Mesh;
                    piece.AddComponent<MeshRenderer>().sharedMaterials = part.Materials;
                }
            }

            Put(table, new[] { "Leg", "Surface" }, Vector3.zero, Quaternion.identity, new Vector3(0.96f, high / 0.99f, 0.48f));
            // On the game's computer the front looks along -x and the keyboard lies along z. Here x is turned towards the back of
            // the desk; positions are written as (depth, height, side) and turned with it.
            var front = Quaternion.Euler(0f, -90f, 0f);
            Vector3 On(float depth, float up, float side) => front * new Vector3(depth, up, side) + Vector3.up * high;
            Put(computer, new[] { "Base" }, On(-0.1185f, 0f, 0.072f), front, new Vector3(0.63f, 0.17f, 0.89f));
            Put(computer, new[] { "Keyboard", "Keys" }, On(0.185f, 0.022f, -0.09f), front, Vector3.one);
            var (lid, lean) = (new Vector3(0.049f, -0.121f, 0.07f), Quaternion.Euler(0f, 0f, -12f));
            Put(computer, new[] { "Frame", "Screen" }, On(lid.x, lid.y, lid.z), front * lean, new Vector3(0.3f, 1f, 1f));
            // The back of the screen: the case again, upright.
            var back = lid + lean * new Vector3(0.03f, 0.207f, 0.002f);
            Put(computer, new[] { "Base" }, On(back.x, back.y, back.z), front * lean * Quaternion.Euler(0f, 0f, 90f), new Vector3(0.9f, 0.1f, 0.89f));
            Put(computer, new[] { "MousePad", "Mouse", "MouseBase" }, On(0.2f, 0f, -0.06f), front, Vector3.one);

            // Marks where the prompt appears.
            var screen = new GameObject(ScreenName).transform;
            screen.SetParent(root.transform, false);
            screen.localPosition = On(0.08f, 0.2f, 0.085f);
            return root;
        }
        catch (Exception e)
        {
            _log.Warning($"The laptop keeps its plain model: {e.Message}");
            Object.DestroyImmediate(root);
            return null;
        }
    }

    /// <summary>Plain boxes, for when the game's pieces are not found.</summary>
    private static GameObject BuildModel()
    {
        var root = new GameObject("GrossetoLaptopModel");
        Object.DontDestroyOnLoad(root);
        root.SetActive(false);
        var shader = Shader.Find("Universal Render Pipeline/Lit");
        var wood = new Color(0.45f, 0.3f, 0.18f);
        var metal = new Color(0.25f, 0.26f, 0.28f);
        var shell = new Color(0.16f, 0.17f, 0.2f);

        Box(root, shader, wood, new Vector3(0f, 0.7f, 0f), new Vector3(0.94f, 0.04f, 0.46f));
        foreach (var x in new[] { -0.43f, 0.43f })
        foreach (var z in new[] { -0.19f, 0.19f })
            Box(root, shader, metal, new Vector3(x, 0.34f, z), new Vector3(0.04f, 0.68f, 0.04f));

        Box(root, shader, shell, new Vector3(0f, 0.732f, -0.04f), new Vector3(0.38f, 0.024f, 0.26f));
        Box(root, shader, new Color(0.08f, 0.08f, 0.1f), new Vector3(0f, 0.746f, -0.02f), new Vector3(0.33f, 0.006f, 0.14f));
        var tilt = Quaternion.Euler(12f, 0f, 0f);
        Box(root, shader, shell, new Vector3(0f, 0.865f, 0.115f), new Vector3(0.38f, 0.25f, 0.014f)).localRotation = tilt;
        var screen = Box(root, shader, new Color(0.12f, 0.45f, 0.4f), new Vector3(0f, 0.865f, 0.106f), new Vector3(0.34f, 0.21f, 0.008f));
        screen.localRotation = tilt;
        screen.name = ScreenName;
        return root;
    }

    private static Transform Box(GameObject root, Shader shader, Color color, Vector3 position, Vector3 size)
    {
        var box = GameObject.CreatePrimitive(PrimitiveType.Cube);
        // S1API adds one collider around the whole model.
        Object.DestroyImmediate(box.GetComponent<BoxCollider>());
        box.transform.SetParent(root.transform, false);
        box.transform.localPosition = position;
        box.transform.localScale = size;
        if (shader != null)
        {
            var material = new Material(shader);
            material.SetColor("_BaseColor", color);
            box.GetComponent<MeshRenderer>().sharedMaterial = material;
        }
        return box.transform;
    }
}
