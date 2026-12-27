using GrossetoMod.Core.Map;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.Core.Localization;
using Il2CppScheduleOne.Lighting;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.Property;
using Il2CppScheduleOne.Delivery;
using Il2CppScheduleOne.Tiles;
using MelonLoader;
using S1API.Property;
using UnityEngine;
using Object = UnityEngine.Object;
using Property = Il2CppScheduleOne.Property.Property;

namespace GrossetoMod.Game;

/// <summary>
/// The flat in Via Galilei as one of the game's own properties: furniture, saving and visits then work as in the
/// others. Every PC builds its own copy, so it has no network object: who owns it is told by <see cref="Modules.FlatDesk"/>.
/// </summary>
internal sealed class FlatProperty
{
    public const string Code = "grossetomod_flat";
    /// <summary>The save file is named after it: the same in every language.</summary>
    public const string Name = "Appartamento Via Galilei";
    /// <summary>Part of the saved position of every piece of furniture. Never change it.</summary>
    private const string GridId = "6f1b1a52-7c1e-4d0b-9a35-47524f534554";
    private const int TileLayer = 7, InvisibleLayer = 19;

    private static FlatProperty? _current;

    /// <summary>
    /// The flat exists even when the map module is off, or saving would lose its furniture. But nobody can go there,
    /// so clients, raids and cats must not choose it.
    /// </summary>
    public static bool OutOfReach { get; set; } = true;

    private readonly MelonLogger.Instance _log;
    private GameObject? _root;
    private Property? _property;

    public FlatProperty(MelonLogger.Instance log, float price)
    {
        _log = log;
        Price = price;
        _current = this;
        S1API.Property.PropertyManager.Register(new CustomPropertyDefinition { Code = Code, Name = Name, Price = price, Root = () => _root == null ? null : _root.transform });
    }

    public float Price { get; private set; }
    public Flat? Plan { get; private set; }
    public POI? Marker => _property == null ? null : _property.PoI;
    public bool Exists => _property != null;
    public bool Owned => _property != null && _property.IsOwned;

    /// <summary>Somebody asked the game for the flat: the estate agent, or a save being loaded.</summary>
    public event Action? Bought;

    /// <summary>Called as soon as the world exists, before the save fills it with furniture.</summary>
    public void Create(Flat plan)
    {
        if (_property != null) return;
        Plan = plan;
        var model = Find("sweatshop") ?? throw new InvalidOperationException("the property to copy signs and volumes from is missing");
        var root = new GameObject("GrossetoMod_Flat");
        root.SetActive(false);
        var front = plan.Front;
        // Forward is into the house, right is along the street.
        root.transform.SetPositionAndRotation(TownWorld.ToWorld(front.At(0f, 0f)), Quaternion.LookRotation(-V(front.Out), Vector3.up));
        try
        {
            var property = root.AddComponent<Property>();
            var name = new LocalizableString();
            name.SetNonLocalizedString(Name);
            name.SetMode(LocalizableString.EMode.NonLocalized);
            property._localizedName = name;
            property.propertyCode = Code;
            property.Price = Price;
            property.IsOwnedVariable = "";
            property.OwnedByDefault = false;
            property.EmployeeCapacity = 0;
            property.EmployeeIdlePoints = new Il2CppReferenceArray<Transform>(0);
            property.LoadingDocks = new Il2CppReferenceArray<LoadingDock>(0);
            property.ObjectsToCull = new Il2CppReferenceArray<GameObject>(0);
            property.ContentCullingEnabled = true;
            property.MinimumCullingDistance = 40f;
            property.Switches ??= new();
            property.Toggleables ??= new();
            property.SpawnPoint = Point("SpawnPoint", plan.Doorstep, 180f);
            property.NPCSpawnPoint = Point("NPCSpawn", plan.Doorstep, 180f);
            property.InteriorSpawnPoint = Point("InteriorSpawnPoint", plan.Inside, 0f);

            var sign = Object.Instantiate(model.ForSaleSign, root.transform);
            sign.name = "ForSaleSign";
            sign.transform.position = TownWorld.ToWorld(plan.Sign);
            property.ForSaleSign = sign;
            // On the phone's map, at the stop of the bus that goes there: the town itself is off the map.
            var marker = Object.Instantiate(model.PoI.gameObject, root.transform);
            marker.name = "PoI";
            marker.transform.position = TownTravel.HylandStop;
            property.PoI = marker.GetComponent<POI>();
            property.BoundingBox = AddVolume(model.BoundingBox, root.transform, plan);
            property.Grids ??= new();
            var grid = AddGrid(root.transform, property, plan);

            root.SetActive(true);
            // The grid adds itself when it starts.
            if (property.Grids.Count == 0) property.Grids.Add(grid);
            _root = root;
            _property = property;
            _log.Msg($"Flat: ready, ${Price}, {grid.Tiles.Count} tiles in {grid.Width}x{grid.Height}, {property.Grids.Count} grids, container {(property.Container == null ? "missing" : "present")}, listed {Property.UnownedProperties.Contains(property)}");
        }
        catch
        {
            Object.Destroy(root);
            throw;
        }

        Transform Point(string name, System.Numerics.Vector3 at, float turn)
        {
            var point = new GameObject(name).transform;
            point.SetParent(root.transform, false);
            point.position = TownWorld.ToWorld(at);
            point.localRotation = Quaternion.Euler(0f, turn, 0f);
            return point;
        }
    }

    /// <summary>Players without the rest of the map must not be able to buy it from the estate agent.</summary>
    public void Offer(bool offered)
    {
        if (_property == null || _property.IsOwned) return;
        var list = Property.UnownedProperties;
        if (offered && !list.Contains(_property)) list.Add(_property);
        else if (!offered) list.Remove(_property);
    }

    public void SetPrice(float price)
    {
        Price = price;
        if (_property != null) _property.Price = price;
    }

    /// <summary>On this PC only. The game does the rest: sign, marker, lists.</summary>
    public void Own()
    {
        if (_property == null || _property.IsOwned) return;
        // The game only moves it from one list to the other: hidden from the estate agent, it would end up in neither.
        Offer(true);
        _property.RecieveOwned();
        if (!Property.OwnedProperties.Contains(_property)) throw new InvalidOperationException("the flat is not among the owned properties");
    }

    /// <summary>The world and everything in it is gone.</summary>
    public void Forget()
    {
        _root = null;
        _property = null;
    }

    private static GameObject AddVolume(GameObject model, Transform root, Flat plan)
    {
        // The game keeps rain and street noise out of these volumes.
        var bounds = Object.Instantiate(model, root);
        bounds.name = "BoundingBox";
        bounds.transform.localPosition = Vector3.zero;
        bounds.transform.localRotation = Quaternion.identity;
        bounds.transform.localScale = Vector3.one;
        var middle = new Vector3((plan.Left + plan.Right) / 2f, Flat.Ceiling / 2f, plan.Depth / 2f + 0.15f);
        var size = new Vector3(plan.Right - plan.Left, Flat.Ceiling + 0.2f, plan.Depth - 0.3f);
        foreach (var part in bounds.GetComponentsInChildren<Transform>(true))
        {
            if (part == bounds.transform) continue;
            part.localRotation = Quaternion.identity;
            var box = part.GetComponent<BoxCollider>();
            part.localPosition = box == null ? new Vector3(Flat.DoorAt, 1.1f, 0.2f) : middle;
            if (box == null) continue;
            part.localScale = Vector3.one;
            box.center = Vector3.zero;
            box.size = size;
            box.gameObject.layer = InvisibleLayer;
        }
        return bounds;
    }

    private static Grid AddGrid(Transform root, Property property, Flat plan)
    {
        var holder = new GameObject("Grid");
        holder.SetActive(false);
        holder.transform.SetParent(root, false);
        holder.transform.position = TownWorld.ToWorld(plan.Tile(0, 0));
        var grid = holder.AddComponent<Grid>();
        grid._parentProperty = property;
        grid._guid = GridId;
        grid.Tiles ??= new();
        grid.CoordinateTilePairs ??= new();
        foreach (var (x, y) in plan.Tiles)
        {
            var square = new GameObject($"Grid [{x},{y}]") { layer = TileLayer };
            square.transform.SetParent(holder.transform, false);
            square.transform.localPosition = new Vector3(x * Flat.TileSize, 0f, y * Flat.TileSize);
            var box = square.AddComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(Flat.TileSize, 0.1f, Flat.TileSize);
            var tile = square.AddComponent<IndoorTile>();
            tile.LightExposureNode = square.AddComponent<LightExposureNode>();
            tile.InitializePropertyTile(x, y, 0f, grid);
            grid.RegisterTile(tile);
        }
        holder.SetActive(true);
        return grid;
    }

    private static Property? Find(string code)
    {
        var all = Property.Properties;
        for (var i = 0; all != null && i < all.Count; i++)
            if (all[i] != null && all[i].PropertyCode == code) return all[i];
        return null;
    }

    private static Vector3 V(System.Numerics.Vector3 v) => new(v.X, v.Y, v.Z);

    /// <summary>
    /// The game tells the others through a network object, which the flat does not have. This is the call that the
    /// estate agent and the loading of a save have in common: loading does not go through SetOwned.
    /// </summary>
    [HarmonyPatch(typeof(Property), nameof(Property.SetOwned_Server))]
    private static class OwnPatch
    {
        private static bool Prefix(Property __instance)
        {
            if (_current?._property == null || __instance == null || __instance.Pointer != _current._property.Pointer) return true;
            _current.Bought?.Invoke();
            return false;
        }
    }
}
