using GrossetoMod.Core.Map;
using GrossetoMod.Core.Shops;
using HarmonyLib;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.Core.Localization;
using Il2CppScheduleOne.Building;
using Il2CppScheduleOne.Lighting;
using Il2CppScheduleOne.UI;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.Property;
using Il2CppScheduleOne.Delivery;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Employees;
using Il2CppScheduleOne.NPCs;
using Il2CppScheduleOne.ObjectScripts;
using Il2CppScheduleOne.Tiles;
using MelonLoader;
using S1API.Property;
using UnityEngine;
using Object = UnityEngine.Object;
using Property = Il2CppScheduleOne.Property.Property;

namespace GrossetoMod.Game;

/// <summary>
/// A place for sale in the town as one of the game's own properties: furniture, staff, deliveries, saving and visits work as in the
/// others. Every PC builds its own copy, so it has no network object: who owns it is told by <see cref="Modules.EstateDesk"/>.
/// </summary>
internal sealed class EstateProperty
{
    private const int TileLayer = 7, InvisibleLayer = 19;
    /// <summary>Metres: nobody sees a door from further away, and it need not move. How often it looks for people, in seconds.</summary>
    private const float DoorSeenWithin = 60f, LookEvery = 0.1f, PeopleWithin = 7f;

    private static readonly Dictionary<string, EstateProperty> Ours = new();

    /// <summary>
    /// They exist even when the map module is off, or saving would lose their furniture. But nobody can go there,
    /// so clients, raids and cats must not choose them.
    /// </summary>
    public static bool OutOfReach { get; set; } = true;

    public static bool IsOurs(string code) => Ours.ContainsKey(code);

    /// <summary>In front of its door, if it is one of the town.</summary>
    public static Vector3? DoorOf(string code) => Ours.TryGetValue(code, out var place) ? TownWorld.ToWorld(place.Plan.Doorstep) : null;

    private readonly MelonLogger.Instance _log;
    private GameObject? _root;
    private Property? _property;
    private Business? _business;

    public EstateProperty(MelonLogger.Instance log, IEstate plan, float price)
    {
        _log = log;
        Plan = plan;
        Price = price;
        Ours[Code] = this;
        S1API.Property.PropertyManager.Register(new CustomPropertyDefinition { Code = Code, Name = Name, Price = price, Root = () => _root == null ? null : _root.transform });
    }

    public float Price { get; private set; }
    public IEstate Plan { get; }
    public string Code => Plan.Deed.Code;
    public string Name => Plan.Deed.Name;
    public POI? Marker => _property == null ? null : _property.PoI;
    public bool Exists => _property != null;
    public bool Owned => _property != null && _property.IsOwned;

    /// <summary>Somebody asked the game for it: the estate agent, or a save being loaded.</summary>
    public event Action? Bought;

    /// <summary>A player pressed a light switch.</summary>
    public event Action<int>? Pressed;

    private Fittings? _fittings;
    public int Lights => _fittings?.Lights ?? 0;
    public void SetLight(int index, bool on) => _fittings?.Set(index, on);

    /// <summary>A player hired somebody to work here and paid.</summary>
    public event Action<int>? Hired;

    /// <summary>Somebody asked the game to launder: a player at the counter, who has already paid, or a save being loaded.</summary>
    public event Action<Wash>? Laundered;

    /// <summary>Of a business: how much it launders at a time.</summary>
    public float Capacity => _business == null ? 0f : _business.LaunderCapacity;

    public void SetCapacity(float capacity)
    {
        if (_business != null) _business.LaunderCapacity = capacity;
    }

    public List<Wash> Washes()
    {
        var washes = new List<Wash>();
        for (var i = 0; _business != null && i < _business.LaunderingOperations.Count; i++)
            washes.Add(new Wash(_business.LaunderingOperations[i].amount, _business.LaunderingOperations[i].minutesSinceStarted));
        return washes;
    }

    /// <summary>On this PC only. The game does the rest: time, notice, money.</summary>
    public void Launder(Wash wash) => _business?.RpcLogic___ReceiveLaunderingOperation_1001022388(null, wash.Amount, wash.Minutes);

    /// <summary>
    /// Host only. In the game's own businesses the station is part of a new save: here it is put in place the first time,
    /// and from then on it is saved with the rest. Nobody can take it away.
    /// </summary>
    public bool FitOut()
    {
        if (_business == null || Plan.Counter is not { } counter) return false;
        var items = _business.BuildableItems;
        for (var i = 0; i < items.Count; i++)
            if (items[i] != null && items[i].TryCast<LaunderingStation>() != null) return false;
        var item = Il2CppScheduleOne.Registry.GetItem("launderingstation") ?? throw new InvalidOperationException("the game has no laundering station");
        return NetworkSingleton<BuildManager>.Instance.CreateGridItem(item.GetDefaultInstance(1), _business.Grids[0], new Vector2(counter.X, counter.Y), counter.Degrees) != null;
    }

    private float _nextLook, _passingUntil;

    /// <summary>Somebody is walking through the door, or is about to: staff, visitors, officers, the gang.</summary>
    public bool SomebodyAtDoor(Vector3 player)
    {
        var now = Time.time;
        if (now < _nextLook) return now < _passingUntil;
        _nextLook = now + LookEvery;
        var door = TownWorld.ToWorld(Plan.Front.At(Plan.Door.X, 0f));
        if ((player - door).sqrMagnitude > DoorSeenWithin * DoorSeenWithin) return false;
        var (right, into) = (V(Plan.Front.Right), -V(Plan.Front.Out));
        var way = new Core.Homes.Doorway(0f, Plan.Door.Y);
        var people = NPCManager.NPCRegistry;
        for (var i = 0; i < people.Count; i++)
        {
            var npc = people[i];
            if (npc == null) continue;
            var from = npc.transform.position - door;
            if (from.sqrMagnitude > PeopleWithin * PeopleWithin || Mathf.Abs(from.y) > 2f || npc.isInBuilding) continue;
            // Also right on the PCs of guests, where nobody has a path.
            var speed = npc.Movement.Velocity;
            if (!way.Needed(new(Vector3.Dot(from, right), Vector3.Dot(from, into)), new(Vector3.Dot(speed, right), Vector3.Dot(speed, into)))) continue;
            _passingUntil = now + Core.Homes.Doorway.Lingers;
            break;
        }
        return now < _passingUntil;
    }

    /// <summary>Whether this spot is in one of the places for sale: nobody lies in wait or loiters there.</summary>
    public static bool Indoors(Vector3 at)
    {
        foreach (var place in Ours.Values)
        {
            var plan = place.Plan;
            var from = at - TownWorld.ToWorld(plan.Front.At(0f, 0f));
            float x = Vector3.Dot(from, V(plan.Front.Right)), z = -Vector3.Dot(from, V(plan.Front.Out));
            if (z > -0.2f && z < plan.Depth + 0.3f && x > plan.Left - 0.3f && x < plan.Right + 0.3f && Mathf.Abs(from.y) < plan.Height) return true;
        }
        return false;
    }

    /// <summary>Host only. What the game does with the request of a player.</summary>
    public bool Employ(int kind)
    {
        var type = (EEmployeeType)kind;
        if (!Owned || !Enum.IsDefined(type) || _property!.Employees.Count >= _property.EmployeeCapacity) return false;
        var staff = NetworkSingleton<EmployeeManager>.Instance;
        var male = UnityEngine.Random.value < EmployeeManager.MaleEmployeeChance;
        staff.GenerateRandomName(male, out var first, out var last);
        staff.GetRandomAppearance(male, out var looks, out _);
        var id = $"{first}_{last}".ToLowerInvariant();
        var at = _property.NPCSpawnPoint;
        return staff.CreateEmployee_Server(_property, type, first, last, id, male, looks, at.position, at.rotation, Il2CppSystem.Guid.NewGuid().ToString()) != null;
    }

    /// <summary>Called as soon as the world exists, before the save fills it with furniture.</summary>
    public void Create()
    {
        if (_property != null) return;
        var plan = Plan;
        var model = Find("sweatshop") ?? throw new InvalidOperationException("the property to copy signs and volumes from is missing");
        var root = new GameObject(Code);
        root.SetActive(false);
        var front = plan.Front;
        // Forward is into the house, right is along the street.
        root.transform.SetPositionAndRotation(TownWorld.ToWorld(front.At(0f, 0f)), Quaternion.LookRotation(-V(front.Out), Vector3.up));
        try
        {
            var property = plan.Deed.Trade == Trade.None ? root.AddComponent<Property>() : _business = root.AddComponent<Business>();
            var name = new LocalizableString();
            name.SetNonLocalizedString(Name);
            name.SetMode(LocalizableString.EMode.NonLocalized);
            property._localizedName = name;
            property.propertyCode = Code;
            property.Price = Price;
            property.IsOwnedVariable = "";
            property.OwnedByDefault = false;
            property.EmployeeCapacity = plan.Deed.Staff;
            property.EmployeeIdlePoints = new Il2CppReferenceArray<Transform>(plan.Idle.Select((at, i) => Point($"Idle ({i})", at, 0f)).ToArray());
            property.LoadingDocks = new Il2CppReferenceArray<LoadingDock>(plan.Docks.Select((at, i) => AddDock(root.transform, property, at, plan.Deed.Docks[i])).ToArray());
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
            var marker = Object.Instantiate((_business != null && Find("laundromat") is { } shop && shop.PoI != null ? shop : model).PoI.gameObject, root.transform);
            marker.name = "PoI";
            marker.transform.position = TownTravel.HylandStop;
            property.PoI = marker.GetComponent<POI>();
            property.BoundingBox = AddVolume(model.BoundingBox, root.transform, plan);
            property.Grids ??= new();
            var grid = AddGrid(root.transform, property, plan);
            _fittings = new Fittings(_log, property, plan, index => Pressed?.Invoke(index));

            root.SetActive(true);
            // The grid adds itself when it starts.
            if (property.Grids.Count == 0) property.Grids.Add(grid);
            _root = root;
            _property = property;
            _log.Msg($"{Name}: ready, ${Price}, staff {property.EmployeeCapacity}, docks {property.LoadingDocks.Length}, {grid.Tiles.Count} tiles in {grid.Width}x{grid.Height}, {property.Grids.Count} grids, container {(property.Container == null ? "missing" : "present")}, listed {Property.UnownedProperties.Contains(property)}");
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
        if (_property.ForSaleSign != null) _property.ForSaleSign.SetActive(offered);
        // The estate agent has a list of its own for these.
        if (_business == null) return;
        if (offered && !Business.UnownedBusinesses.Contains(_business)) Business.UnownedBusinesses.Add(_business);
        else if (!offered) Business.UnownedBusinesses.Remove(_business);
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
        if (!Property.OwnedProperties.Contains(_property)) throw new InvalidOperationException($"{Name} is not among the owned properties");
    }

    /// <summary>The world and everything in it is gone.</summary>
    public void Forget()
    {
        _root = null;
        _fittings?.Forget();
        _fittings = null;
        _property = null;
        _business = null;
    }

    /// <summary>A copy of a place for deliveries of the game, with its own identity. The van stands in front of it.</summary>
    private static LoadingDock AddDock(Transform root, Property property, System.Numerics.Vector3 at, (string Dock, string Parking) identity)
    {
        var model = Find("dockswarehouse")?.LoadingDocks?.FirstOrDefault() ?? throw new InvalidOperationException("the loading dock to copy is missing");
        var dock = Object.Instantiate(model.gameObject, root).GetComponent<LoadingDock>();
        dock.name = "Loading Dock";
        dock.transform.position = TownWorld.ToWorld(at);
        // Out of the house.
        dock.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
        dock.BakedGUID = identity.Dock;
        dock.Parking.BakedGUID = identity.Parking;
        dock.ParentProperty = property;
        return dock;
    }

    private static GameObject AddVolume(GameObject model, Transform root, IEstate plan)
    {
        // The game keeps rain and street noise out of these volumes.
        var bounds = Object.Instantiate(model, root);
        bounds.name = "BoundingBox";
        bounds.transform.localPosition = Vector3.zero;
        bounds.transform.localRotation = Quaternion.identity;
        bounds.transform.localScale = Vector3.one;
        var middle = new Vector3((plan.Left + plan.Right) / 2f, plan.Height / 2f, plan.Depth / 2f + 0.15f);
        var size = new Vector3(plan.Right - plan.Left, plan.Height + 0.2f, plan.Depth - 0.3f);
        foreach (var part in bounds.GetComponentsInChildren<Transform>(true))
        {
            if (part == bounds.transform) continue;
            part.localRotation = Quaternion.identity;
            var box = part.GetComponent<BoxCollider>();
            part.localPosition = box == null ? new Vector3(plan.Door.X, 1.1f, 0.2f) : middle;
            if (box == null) continue;
            part.localScale = Vector3.one;
            box.center = Vector3.zero;
            box.size = size;
            box.gameObject.layer = InvisibleLayer;
        }
        return bounds;
    }

    private static Grid AddGrid(Transform root, Property property, IEstate plan)
    {
        var holder = new GameObject("Grid");
        holder.SetActive(false);
        holder.transform.SetParent(root, false);
        holder.transform.position = TownWorld.ToWorld(plan.Tile(0, 0));
        var grid = holder.AddComponent<Grid>();
        grid._parentProperty = property;
        grid._guid = plan.Deed.GridId;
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
    /// The game tells the others through a network object, which ours do not have. This is the call that the
    /// estate agent and the loading of a save have in common: loading does not go through SetOwned.
    /// </summary>
    [HarmonyPatch(typeof(Property), nameof(Property.SetOwned_Server))]
    private static class OwnPatch
    {
        private static bool Prefix(Property __instance)
        {
            var ours = Of(__instance);
            ours?.Bought?.Invoke();
            return ours == null;
        }
    }

    /// <summary>The game sends the property itself over the network. Without a network object that ends the connection.</summary>
    [HarmonyPatch(typeof(EmployeeManager), nameof(EmployeeManager.CreateNewEmployee))]
    private static class HirePatch
    {
        private static bool Prefix(Property property, EEmployeeType type)
        {
            var ours = Of(property);
            ours?.Hired?.Invoke((int)type);
            return ours == null;
        }
    }

    /// <summary>
    /// Here too the game talks to the others through the network object. StartLaunderingOperation itself is never called: it is so
    /// short that the compiler has put this in its place.
    /// </summary>
    [HarmonyPatch(typeof(Business), nameof(Business.RpcWriter___Server_StartLaunderingOperation_1481775633))]
    private static class LaunderPatch
    {
        private static bool Prefix(Business __instance, float amount, int minutesSinceStarted)
        {
            var ours = Of(__instance);
            ours?.Laundered?.Invoke(new Wash(amount, minutesSinceStarted));
            return ours == null;
        }
    }

    /// <summary>The writings lie on the glass of the screen: this far from the middle of the world the glass would show through them.</summary>
    [HarmonyPatch(typeof(LaunderingInterface), nameof(LaunderingInterface.Initialize))]
    private static class ScreenPatch
    {
        private static void Postfix(LaunderingInterface __instance, Business bus)
        {
            if (bus != null && IsOurs(bus.PropertyCode)) __instance.transform.localPosition += Vector3.forward * 0.003f;
        }
    }

    private static EstateProperty? Of(Property? property) =>
        property == null ? null : Ours.Values.FirstOrDefault(e => e._property != null && e._property.Pointer == property.Pointer);
}
