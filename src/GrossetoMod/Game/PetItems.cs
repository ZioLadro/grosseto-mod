using GrossetoMod.Core.Localization;
using GrossetoMod.UI;
using MelonLoader;
using S1API.Items;
using S1API.Items.Buildable;
using S1API.Shops;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The food bowl and the cat food. Like the laptop they are registered even when the cats are
/// switched off, or saves that contain them would refer to unknown items.
/// </summary>
internal sealed class PetItems
{
    /// <summary>Written into save files: never change them.</summary>
    public const string BowlId = "grossetomod:catbowl", FoodId = "grossetomod:catfood";
    private const float ScanSeconds = 1f;
    private const string KibbleName = "GrossetoKibble";

    private sealed record Bowl(GameObject Object, string PlaceCode, Transform? Kibble);

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly float _bowlPrice, _foodPrice;
    private readonly Action<string> _onBowlUsed;
    private readonly Dictionary<string, Bowl> _bowls = new();
    private readonly HashSet<string> _unusable = new();
    private S1API.Items.Buildable.BuildableItemDefinition? _bowl;
    private S1API.Items.Storable.StorableItemDefinition? _food;
    private GameObject? _model;
    private float _nextScan;

    /// <param name="onBowlUsed">Gets the id of the bowl.</param>
    public PetItems(MelonLogger.Instance log, Localizer texts, float bowlPrice, float foodPrice, Action<string> onBowlUsed)
    {
        _log = log;
        _texts = texts;
        _bowlPrice = bowlPrice;
        _foodPrice = foodPrice;
        _onBowlUsed = onBowlUsed;
    }

    public bool Registered => _bowl != null && _food != null;

    public void Register(string moment)
    {
        try
        {
            if (_bowl != null) ItemManager.EnsureItemRegistered(_bowl);
            else
            {
                if (_model == null) _model = BuildModel();
                _bowl = FurnitureCreator.CreateBuilder()
                    .WithBasicInfo(BowlId, _texts.Get("bowl.name"), _texts.Get("bowl.description"))
                    .WithModel(_model)
                    .WithPlacement(FurniturePlacementMode.Grid)
                    .WithFootprint(1, 1)
                    .WithBuildSound(S1API.Items.Buildable.BuildSoundType.Metal)
                    .WithPricing(_bowlPrice, 0.5f)
                    .WithStackLimit(5)
                    .WithGeneratedIcon(256)
                    .Build();
            }
            if (_food != null) ItemManager.EnsureItemRegistered(_food);
            else
                _food = S1API.Items.Storable.ItemCreator.CreateBuilder()
                    .WithBasicInfo(FoodId, _texts.Get("food.name"), _texts.Get("food.description"), ItemCategory.Consumable)
                    .WithIcon(Portrait.CatFood())
                    .WithPricing(_foodPrice, 0.5f)
                    .WithStackLimit(20)
                    .Build();
            GameApi.KeepLoaded(BowlId);
            GameApi.KeepLoaded(FoodId);
            _log.Msg($"Cat bowl and food registered ({moment})");
        }
        catch (Exception e)
        {
            _log.Error($"Cat bowl or food registration failed ({moment}): {e}");
        }
    }

    public void AddToShops()
    {
        foreach (var (item, id) in new (ItemDefinition?, string)[] { (_bowl, BowlId), (_food, FoodId) })
        {
            if (item == null) continue;
            // No shop of the game carries the consumables category, so the food goes where snacks are sold.
            if (id == FoodId) ShopManager.AddToShops(item, "Gas-Mart (West)", "Gas-Mart (Central)");
            else ShopManager.AddToCompatibleShops(item);
            var sellers = string.Join(", ", ShopManager.FindShopsByItem(id).Select(s => s.Name));
            _log.Msg($"{id} sold by: {(sellers.Length == 0 ? "nobody" : sellers)}");
        }
    }

    public bool Give(int cans, int bowls) =>
        _bowl != null && _food != null && GiveFood(cans) && GameApi.TryGiveItem(_bowl.CreateInstance(bowls).ToS1());

    public bool GiveFood(int cans) => _food != null && GameApi.TryGiveItem(_food.CreateInstance(cans).ToS1());

    /// <summary>Placed objects die with their save.</summary>
    public void ForgetPlaced()
    {
        _bowls.Clear();
        _unusable.Clear();
    }

    /// <summary>Ids of the bowls in a property.</summary>
    public IReadOnlyList<string> BowlsIn(string placeCode) =>
        _bowls.Where(b => b.Value.PlaceCode == placeCode).Select(b => b.Key).ToList();

    public Vector3? PositionOf(string bowlId) =>
        _bowls.TryGetValue(bowlId, out var bowl) && bowl.Object != null ? bowl.Object.transform.position : null;

    /// <param name="portions">Food left in a bowl, from 0 to 1.</param>
    /// <param name="onRemoved">A bowl was picked up.</param>
    public void Update(Func<string, float> portions, Action<string>? onRemoved)
    {
        if (Time.unscaledTime < _nextScan) return;
        _nextScan = Time.unscaledTime + ScanSeconds;
        foreach (var (id, place, item) in GameApi.PlacedWithId(BowlId))
            if (!_bowls.ContainsKey(id) && !_unusable.Contains(id)) Wire(id, place, item);
        foreach (var (id, bowl) in _bowls.ToList())
        {
            if (bowl.Object == null)
            {
                _bowls.Remove(id);
                onRemoved?.Invoke(id);
                continue;
            }
            if (bowl.Kibble == null) continue;
            var left = portions(id);
            bowl.Kibble.gameObject.SetActive(left > 0f);
            bowl.Kibble.localPosition = new Vector3(0f, 0.02f + 0.03f * left, 0f);
        }
    }

    private void Wire(string id, string place, GameObject item)
    {
        try
        {
            var hidden = ReachBox.RemoveHiddenTemplate(item);
            var kibble = item.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == KibbleName);
            ReachBox.Add(kibble != null ? kibble.parent : item.transform, new Vector3(0f, 0.1f, 0f), new Vector3(0.5f, 0.24f, 0.5f),
                _texts.Get("bowl.use"), 3f, null, () => _onBowlUsed(id));
            _bowls[id] = new Bowl(item, place, kibble);
            _log.Msg($"Cat bowl ready in {place} at {item.transform.position}, {hidden} hidden colliders off");
        }
        catch (Exception e)
        {
            _unusable.Add(id);
            _log.Error($"A cat bowl cannot be used: {e}");
        }
    }

    private static GameObject BuildModel()
    {
        var root = new GameObject("GrossetoBowlModel");
        Object.DontDestroyOnLoad(root);
        root.SetActive(false);
        // Lofts run along z: turned upright.
        Part(root, "Bowl", new Color(0.75f, 0.2f, 0.18f), new Ring(0f, 0f, 0.16f, 0.16f), new Ring(0.015f, 0f, 0.165f, 0.165f), new Ring(0.075f, 0f, 0.135f, 0.135f),
            new Ring(0.076f, 0f, 0.12f, 0.12f), new Ring(0.022f, 0f, 0.1f, 0.1f));
        Part(root, KibbleName, new Color(0.45f, 0.28f, 0.14f), new Ring(0f, 0f, 0.105f, 0.105f), new Ring(0.012f, 0f, 0.09f, 0.09f), new Ring(0.018f, 0f, 0.05f, 0.05f));
        return root;
    }

    private static void Part(GameObject root, string name, Color color, params Ring[] rings)
    {
        var part = new GameObject(name);
        part.transform.SetParent(root.transform, false);
        part.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
        part.AddComponent<MeshFilter>().sharedMesh = LoftMesh.Build(rings);
        var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        material.SetColor("_BaseColor", color);
        part.AddComponent<MeshRenderer>().sharedMaterial = material;
    }
}
