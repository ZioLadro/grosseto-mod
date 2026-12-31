using System.Security.Cryptography;
using System.Text;
using GrossetoMod.Core.Localization;
using Il2CppScheduleOne.Economy;
using Il2CppScheduleOne.Property;
using Il2CppScheduleOne.Quests;
using MelonLoader;
using S1API.Entities;
using UnityEngine;
using UnityEngine.AI;
using Object = UnityEngine.Object;

namespace GrossetoMod.Game;

/// <summary>
/// The doors of the player's places as meeting places of the game: whoever comes home has an appointment like any other,
/// which only happens to be there. On every PC, with the same ids.
/// </summary>
internal static class HomeDoors
{
    /// <summary>Metres on foot from where a client who is too far away appears.</summary>
    private const float LongestWay = 50f;

    private static readonly Dictionary<string, DeliveryLocation> Doors = new();
    private static readonly Dictionary<string, string> Codes = new();
    private static readonly HashSet<string> Known = new();
    private static MelonLogger.Instance _log = null!;
    private static GameObject? _root;

    /// <summary>When the world is there and the save has not been read yet: it may hold appointments at these doors.</summary>
    public static void Prepare(MelonLogger.Instance log, Localizer texts)
    {
        Forget();
        _log = log;
        _root = new GameObject("GrossetoMod_Doors");
        _root.SetActive(false);
        foreach (var property in Object.FindObjectsOfType<Property>(true))
        {
            var code = property.PropertyCode;
            if (string.IsNullOrEmpty(code) || Doors.ContainsKey(code)) continue;
            // Written into save files: never change how it is made.
            var id = new Guid(MD5.HashData(Encoding.UTF8.GetBytes("grossetomod.home." + code))).ToString();
            var door = TownPeople.NewMeeting(_root.transform, id, "home_" + code, texts.Get("home.name", property.PropertyName), texts.Get("home.where", property.PropertyName));
            var at = property.SpawnPoint != null ? property.SpawnPoint : property.transform;
            door.transform.SetPositionAndRotation(at.position, at.rotation);
            Doors[code] = door;
            Codes[id] = code;
        }
        _root.SetActive(true);
        log.Msg($"Town: {Doors.Count} doors where clients can come");
    }

    public static void Forget()
    {
        if (_root != null) Object.Destroy(_root);
        _root = null;
        Doors.Clear();
        Codes.Clear();
        Known.Clear();
    }

    /// <summary>The player's place an appointment is at, or null if it is somewhere in town.</summary>
    public static string? CodeOf(string? locationId) => locationId != null && Codes.TryGetValue(locationId.ToLowerInvariant(), out var code) ? code : null;

    public static string? CodeOf(Contract? contract) =>
        contract == null || contract.DeliveryLocation is not { } location || location == null ? null : CodeOf(location.GUID.ToString());

    public static bool Expected(string code) => Doors.TryGetValue(code, out var door) && door.ScheduledContracts.Count > 0;

    public static string IdOf(string code) => Doors[code].GUID.ToString();

    /// <summary>Has the appointment here.</summary>
    public static void Move(ContractInfo offer, string code)
    {
        offer.DeliveryLocationGUID = IdOf(code);
        offer.DeliveryLocation = Doors[code];
    }

    /// <summary>
    /// Finds where the client stands, out of the way of the door, and where to appear if the walk is too long. To be called
    /// once for every visit, when the ground is there.
    /// </summary>
    public static void Settle(string code, NPC client)
    {
        if (!Doors.TryGetValue(code, out var door) || door == null) return;
        var agent = client.gameObject.GetComponentInChildren<NavMeshAgent>(true);
        var property = GameApi.OwnedPlaces().FirstOrDefault(p => p.PropertyCode == code);
        if (agent == null || property == null) return;
        if (!Doorstep.TryFind(property, agent, Array.Empty<Vector3>(), out var spot, out var lookAt, out var source))
        {
            if (Known.Add(code)) _log.Warning($"{code}: no ground at the door, clients stand where the game puts the player");
            return;
        }
        door.CustomerStandPoint.SetPositionAndRotation(spot, Quaternion.LookRotation((lookAt - spot) with { y = 0f }, Vector3.up));
        door.TeleportPoint.position = Doorstep.TryFindStart(agent, spot, GameApi.PlayerPosition, LongestWay, out var start) ? start : spot;
        if (Known.Add(code)) _log.Msg($"{code}: clients stand at {spot}, {source}, from {door.TeleportPoint.position}");
    }
}
