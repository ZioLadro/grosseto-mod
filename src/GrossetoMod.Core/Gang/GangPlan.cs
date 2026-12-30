using System.Numerics;
using GrossetoMod.Core.Clients;

namespace GrossetoMod.Core.Gang;

/// <summary>Where the gang of Grosseto is met.</summary>
public static class GangPlan
{
    /// <summary>A known place of the town: high up, and with only one way in.</summary>
    public const string MeetingPlace = "Cassero Senese";

    /// <summary>The boss is there from nine in the evening to three.</summary>
    public const int From = 21 * 60, Until = 3 * 60;

    /// <summary>How near a player must come to one of <see cref="Ambushes"/>, in metres.</summary>
    public const float Reach = 9f;

    /// <summary>Narrow streets, away from the station, the bus, the shops and the places that can be bought.</summary>
    public static readonly IReadOnlyList<(string Name, Vector2 At)> Ambushes = new (string, Vector2)[]
    {
        ("Chiasso degli Zuavi", new(20f, 80f)),
        ("behind the cathedral", new(-46f, 65f)),
        ("Vicolo del Duomo", new(-7f, 71f)),
        ("Piazza Innocenzo II", new(-4f, 57f)),
        ("Via Garibaldi", new(29f, 110f)),
        ("Via Goldoni", new(-109f, 92f)),
        ("Via dell'Unione", new(60f, 20f)),
        ("under the fortress", new(80f, 110f)),
        ("behind San Francesco", new(60f, 130f)),
        ("the west walls", new(-80f, 60f)),
    };

    public static bool IsMeetingTime(int minute) => minute % GameClock.Day is >= From or < Until;
}
