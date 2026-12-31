using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Map;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppScheduleOne.Core.Localization;
using Il2CppScheduleOne.DevUtilities;
using Il2CppScheduleOne.Doors;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.Localization;
using Il2CppScheduleOne.Map;
using Il2CppScheduleOne.NPCs;
using MelonLoader;
using UnityEngine;
using UnityEngine.Localization;
using UnityEngine.Localization.Settings;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>What the clients of the town need from the game: a house with a door to knock on, and places to meet the player.</summary>
internal static class TownPeople
{
    private static GameObject? _root;
    private static DeliveryLocation? _model;
    private static readonly Dictionary<string, string> ShopHouses = new();

    public static void Create(MelonLogger.Instance log, Localizer texts)
    {
        Forget();
        _root = new GameObject("GrossetoMod_People");
        // Everything is filled in first and wakes up at the end: that is when the game registers it.
        _root.SetActive(false);
        var homes = AddHouses();
        var meetings = AddMeetings(texts);
        _root.SetActive(true);
        AddSteps();

        var region = Singleton<Map>.Instance.GetRegionData((EMapRegion)(int)ClientBook.Region.Value);
        if (region == null) throw new InvalidOperationException("the town is not on the game's list of regions");
        region.RegionDeliveryLocations = new Il2CppReferenceArray<DeliveryLocation>(meetings.ToArray());
        log.Msg($"Town: {homes} houses and {meetings.Count} meeting places, region {ClientBook.Region.Value}");
    }

    public static void Forget()
    {
        TakeStepsAway();
        if (_root != null) Object.Destroy(_root);
        _root = null;
        ShopHouses.Clear();
        Station = null;
    }

    /// <summary>The id of the police station, or null without the town.</summary>
    public static string? Station { get; private set; }

    /// <summary>The id of the building behind a shop, or null without the town.</summary>
    public static string? ShopHouse(string shop) => ShopHouses.GetValueOrDefault(shop);

    /// <summary>
    /// Whoever looks for the player in person first appears at the nearest of these points, and the game only has them in
    /// Hyland Point. In the town people come out of the houses.
    /// </summary>
    private static void AddSteps()
    {
        if (NetworkSingleton<NPCManager>.Instance is not { } people || people == null) throw new InvalidOperationException("the game has no list of its people yet");
        var steps = new List<Transform>();
        foreach (var (client, _) in ClientBook.Homes)
        {
            var step = new GameObject("Step " + client).transform;
            step.SetParent(_root!.transform, false);
            step.position = ClientBook.Doorstep(client);
            steps.Add(step);
        }
        people._npcsWarpPoints = new Il2CppReferenceArray<Transform>(people._npcsWarpPoints.Concat(steps).ToArray());
    }

    private static void TakeStepsAway()
    {
        if (_root == null || NetworkSingleton<NPCManager>.Instance is not { } people || people == null || people._npcsWarpPoints == null) return;
        people._npcsWarpPoints = new Il2CppReferenceArray<Transform>(people._npcsWarpPoints.Where(p => p != null && p.parent != _root.transform).ToArray());
    }

    private static int AddHouses()
    {
        var doors = Object.FindObjectsOfType<StaticDoor>(true);
        var model = doors.FirstOrDefault(d => d.IntObj != null && d.AccessPoint != null && d.KnockSound != null && d.EnterSound != null)
            ?? throw new InvalidOperationException("there is no door to copy");
        var number = 0;
        foreach (var (client, place) in ClientBook.Homes) Add(ClientBook.HouseOf(client), place, ClientBook.Doorstep(client), 0, true);
        var homes = number;
        number = 0;
        foreach (var front in TownPlan.Map.Fronts)
            // Behind the counter nobody knocks: it opens when it opens.
            ShopHouses[front.Shop] = Add(ClerkNpc.HouseOf(front.Shop), front.Door, TownWorld.ToWorld(front.Clerk), 100, false);
        number = 0;
        if (TownPlan.Map.Station is { } station) Station = Add("grossetomod_station", station.Door, TownWorld.ToWorld(station.Step), 200, false);
        return homes;

        string Add(string buildingName, MapMesh.Door place, Vector3 step, int series, bool knock)
        {
            number++;
            var house = new GameObject(buildingName);
            house.transform.SetParent(_root!.transform, false);
            house.transform.SetPositionAndRotation(TownWorld.ToWorld(place.At), Quaternion.LookRotation(new Vector3(place.Out.X, place.Out.Y, place.Out.Z), Vector3.up));
            var building = house.AddComponent<NPCEnterableBuilding>();
            building.BakedGUID = $"6f1b1a52-7c1e-4d0b-9a36-{series + number:000000000000}";
            building._legacyName = house.name;
            var name = new LocalizableString();
            name.SetNonLocalizedString("Grosseto");
            name.SetMode(LocalizableString.EMode.NonLocalized);
            building._localizedName = name;
            building._visibleOnMapApp = false;

            // The town already has the picture of the door: only what makes it work is taken from the game.
            var door = Object.Instantiate(model.gameObject, house.transform).GetComponent<StaticDoor>();
            door.name = "Door";
            door.transform.localPosition = Vector3.zero;
            door.transform.localRotation = Quaternion.identity;
            foreach (var renderer in door.GetComponentsInChildren<Renderer>(true)) renderer.enabled = false;
            // As on the doors of the game, it looks into the house: who comes out turns the other way.
            door.AccessPoint.SetPositionAndRotation(step, Quaternion.LookRotation(-house.transform.forward, Vector3.up));
            door.Building = building;
            door.Usable = true;
            door.CanKnock = knock;
            door.gameObject.SetActive(true);
            building.Doors = new Il2CppReferenceArray<StaticDoor>(new[] { door });
            return building.BakedGUID;
        }
    }

    private static List<DeliveryLocation> AddMeetings(Localizer texts)
    {
        var known = TownPlan.Map.Places;
        var all = new List<DeliveryLocation>();
        foreach (var meeting in Meeting.All)
        {
            var (_, at, degrees) = known.First(p => p.Name == meeting.Place);
            var location = NewMeeting(_root!.transform, meeting.Id, meeting.Key, texts.Get($"meeting.{meeting.Key}.name"), texts.Get($"meeting.{meeting.Key}.where"));
            location.transform.SetPositionAndRotation(TownWorld.ToWorld(at), Quaternion.Euler(0f, degrees, 0f));
            all.Add(location);
        }
        return all;
    }

    /// <summary>A place where the game can send a customer. The parent must be asleep: the game registers it when it wakes up.</summary>
    internal static DeliveryLocation NewMeeting(Transform parent, string id, string key, string name, string where)
    {
        if (_model == null) _model = Object.FindObjectsOfType<DeliveryLocation>(true).FirstOrDefault(l => l.LocalizedName is { IsEmpty: false } && l.LocalizedDescription is { IsEmpty: false })
            ?? throw new InvalidOperationException("there is no meeting place to copy");
        var holder = new GameObject("Meeting " + key);
        holder.transform.SetParent(parent, false);
        Transform Point(string pointName)
        {
            var point = new GameObject(pointName).transform;
            point.SetParent(holder.transform, false);
            return point;
        }
        var location = holder.AddComponent<DeliveryLocation>();
        location.StaticGUID = id;
        location._locationId = "grossetomod_" + key;
        location.LocalizedName = Tell(_model.LocalizedName, $"grossetomod.meeting.{key}.name", name);
        location.LocalizedDescription = Tell(_model.LocalizedDescription, $"grossetomod.meeting.{key}.where", where);
        location.CustomerStandPoint = Point("CustomerStandPoint");
        location.TeleportPoint = Point("TeleportPoint");
        return location;
    }

    /// <summary>
    /// The game shows its places through its own translation tables: ours are added to them in memory, never on disk.
    /// The first language of the game is the one it falls back on when it is played in another.
    /// </summary>
    internal static LocalizedString Tell(LocalizedString model, string key, string text)
    {
        var database = LocalizationSettings.StringDatabase;
        foreach (var locale in new[] { LocalizationUtility.SourceLocale, LocalizationSettings.SelectedLocale })
            if (locale != null) database.GetTable(model.TableReference, locale)?.AddEntry(key, text);
        var told = new LocalizedString();
        told.SetReference(model.TableReference, key);
        return told;
    }
}
