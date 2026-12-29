using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Map;
using S1API.Map;
using UnityEngine;

namespace GrossetoMod.Game;

/// <summary>Who the clients are and where they live. Ready before S1API prepares the characters, which happens in the menu.</summary>
internal static class ClientBook
{
    private static IReadOnlyDictionary<string, MapMesh.Door>? _homes;

    public static IReadOnlyList<ClientProfile> Profiles { get; private set; } = Array.Empty<ClientProfile>();

    /// <summary>The town in the game's contacts. Open from the start: whoever finds the bus can work there.</summary>
    public static RegionHandle Region { get; private set; } = null!;

    public static IReadOnlyDictionary<string, MapMesh.Door> Homes => _homes ??= TownHomes.Assign(TownPlan.Map, Profiles);

    public static void Open(string json)
    {
        Profiles = ClientProfile.Parse(json);
        const float half = OldTown.Reach;
        Vector2 Corner(float x, float z) => new(TownWorld.Origin.x + OldTown.Middle.X + x * half, TownWorld.Origin.z + OldTown.Middle.Y + z * half);
        // The id is written into save files: never change it.
        Region = Regions.Register(new RegionDefinition
        {
            Id = "grossetomod_grosseto", Name = "Grosseto",
            Polygon = new[] { Corner(-1f, -1f), Corner(-1f, 1f), Corner(1f, 1f), Corner(1f, -1f) },
        });
    }

    public static ClientProfile Of(string clientId) => Profiles.First(p => p.Id == clientId);

    /// <summary>In front of the door, in the world.</summary>
    public static Vector3 Doorstep(string clientId)
    {
        var door = Homes[clientId];
        return TownWorld.ToWorld(door.At + door.Out * 1.1f);
    }

    public static Vector3 Spot(string clientId, string place)
    {
        var number = 0;
        while (Profiles[number].Id != clientId) number++;
        return TownWorld.ToWorld(TownHomes.Spot(TownPlan.Map, place, number));
    }

    /// <summary>Name of the building for the characters' schedules: nobody sees it.</summary>
    public static string HouseOf(string clientId) => "grossetomod_home_" + clientId;
}
