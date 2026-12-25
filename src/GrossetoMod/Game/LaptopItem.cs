using GrossetoMod.Core.Localization;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Interaction;
using MelonLoader;
using S1API.Building;
using S1API.Interaction;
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
    private readonly List<InteractionPrompt> _prompts = new();
    private readonly bool _debug;
    private string _lastDiagnosis = "";
    private S1API.Items.Buildable.BuildableItemDefinition? _definition;
    private GameObject? _model;
    private float _nextScan;

    public LaptopItem(MelonLogger.Instance log, Localizer texts, float price, bool debug, Action onUsed)
    {
        _log = log;
        _texts = texts;
        _price = price;
        _debug = debug;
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
            if (_model == null) _model = BuildModel();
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
    public void ForgetPlaced()
    {
        _wired.Clear();
        _prompts.Clear();
    }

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

        _prompts.RemoveAll(p => p.IsRemoved);
        // The game's component can reset its text when it starts, after we have set it.
        foreach (var prompt in _prompts) prompt.SetMessage(_texts.Get("laptop.use"));
        if (_debug) Diagnose();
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

    /// <summary>
    /// The prompt goes on its own object, together with the collider the player aims at,
    /// so it does not matter whether the game looks for it on the collider or on its parents.
    /// </summary>
    private void AddPrompt(GameObject target)
    {
        var screen = target.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == ScreenName);
        var (layer, trigger) = UsualColliderSetup();
        var reach = new GameObject("GrossetoLaptopReach") { layer = layer };
        reach.transform.SetParent(screen != null ? screen.parent : target.transform, false);
        var box = reach.AddComponent<BoxCollider>();
        // Slightly larger than the model, so it is hit first, and still inside the 1 x 0.5 m footprint.
        box.center = new Vector3(0f, 0.5f, 0f);
        box.size = new Vector3(0.98f, 1.02f, 0.49f);
        box.isTrigger = trigger;

        var builder = InteractionPrompt.CreateBuilder(reach)
            .WithMessage(_texts.Get("laptop.use"))
            .WithRange(3.5f)
            .WithPriority(5)
            .OnInteractionStarted(_onUsed);
        if (screen != null) builder.WithDisplayLocation(screen);
        _prompts.Add(builder.Build());
        _log.Msg($"Laptop collider: layer {layer} ({LayerMask.LayerToName(layer)}), trigger {trigger}, screen found {screen != null}");
    }

    /// <summary>Copies the layer and collider kind that most of the game's own interactable objects use.</summary>
    private static (int layer, bool trigger) UsualColliderSetup()
    {
        var mask = Singleton<InteractionManager>.Instance.InteractionMask.value;
        var usual = Object.FindObjectsOfType<InteractableObject>()
            .Select(i => i.GetComponent<Collider>())
            .Where(c => c != null && c.enabled && (mask & (1 << c.gameObject.layer)) != 0)
            .GroupBy(c => (c.gameObject.layer, c.isTrigger))
            .OrderByDescending(g => g.Count())
            .FirstOrDefault();
        return usual?.Key ?? (Enumerable.Range(0, 32).FirstOrDefault(l => (mask & (1 << l)) != 0), false);
    }

    /// <summary>Debug only: near a laptop, logs what the player is aiming at and what the game selected.</summary>
    private void Diagnose()
    {
        var camera = Camera.main;
        if (camera == null) return;
        var eye = camera.transform;
        if (!_prompts.Any(p => Vector3.Distance(p.Target.transform.position, eye.position) < 4f)) return;

        var manager = Singleton<InteractionManager>.Instance;
        var mask = manager.InteractionMask.value;
        var hits = Physics.RaycastAll(eye.position, eye.forward, 5f, ~0, QueryTriggerInteraction.Collide)
            .OrderBy(h => h.distance).Take(8)
            .Select(h => $"{h.collider.name}[{LayerMask.LayerToName(h.collider.gameObject.layer)}"
                + $"{((mask & (1 << h.collider.gameObject.layer)) != 0 ? "" : ", not searched")}{(h.collider.isTrigger ? ", trigger" : "")}]");
        var hovered = manager.HoveredInteractableObject;
        var valid = manager.HoveredValidInteractableObject;
        var text = $"Aim: {string.Join(" > ", hits)} | hovered: {(hovered == null ? "none" : hovered.name)}"
            + $" | usable: {(valid == null ? "none" : valid.name)} | blocked: {manager.IsAnythingBlockingInteraction()}";
        if (text == _lastDiagnosis) return;
        _lastDiagnosis = text;
        _log.Msg(text);
    }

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
