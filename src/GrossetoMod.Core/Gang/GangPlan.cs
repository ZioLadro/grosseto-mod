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

    /// <summary>The men walk the town from nine in the evening to four.</summary>
    public const int PatrolFrom = 21 * 60, PatrolUntil = 4 * 60;

    /// <summary>Where they walk, in any order: known places of the town.</summary>
    public static readonly IReadOnlyList<string> Rounds = new[]
    {
        "Via Garibaldi", "Misericordia", "Pozzo dello Spedale", "San Francesco", "Corso Carducci", "San Pietro", "Via Mazzini", "Chiesa dei Bigi", "Pozzo della Bufala",
    };

    /// <summary>Their dealer sells from five in the afternoon to one.</summary>
    public const int DealerFrom = 17 * 60, DealerUntil = 1 * 60;

    /// <summary>Where the dealer stands, one corner a day, with a wall behind him.</summary>
    public static readonly IReadOnlyList<(string Name, Vector2 At, float Degrees)> Corners = new (string, Vector2, float)[]
    {
        ("Via Mazzini", new(-82.3f, 110.6f), 90f),
        ("Misericordia", new(64.3f, 70.6f), 0f),
        ("San Pietro", new(-35.6f, 149.8f), 270f),
        ("Pozzo dello Spedale", new(43.8f, 149.7f), 180f),
        ("Chiesa dei Bigi", new(-7.1f, 132.1f), 270f),
        ("San Francesco", new(9.3f, 163.4f), 270f),
    };

    /// <summary>Whoever writes begins between nine in the evening and one: it takes two or three hours.</summary>
    public static bool IsWritingTime(int minute) => minute % GameClock.Day is >= 21 * 60 or < 1 * 60;

    public static bool IsPatrolTime(int minute) => minute % GameClock.Day is >= PatrolFrom or < PatrolUntil;

    public static bool IsDealerTime(int minute) => minute % GameClock.Day is >= DealerFrom or < DealerUntil;

    /// <summary>Never the same corner two days running. What starts in the evening belongs to that evening.</summary>
    public static int CornerOf(int minute) => (GameClock.DayOf(minute) - (minute % GameClock.Day < 12 * 60 ? 1 : 0) + Corners.Count) % Corners.Count;

    public static bool IsMeetingTime(int minute) => minute % GameClock.Day is >= From or < Until;
}
