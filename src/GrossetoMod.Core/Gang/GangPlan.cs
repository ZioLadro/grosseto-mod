using System.Numerics;
using GrossetoMod.Core.Clients;

namespace GrossetoMod.Core.Gang;

/// <summary>Where the gang of Grosseto is met.</summary>
public static class GangPlan
{
    /// <summary>A known place of the town: high up, and with only one way in.</summary>
    public const string MeetingPlace = "Cassero Senese";

    /// <summary>None of them is about by day: they come out at five in the afternoon and go home at four.</summary>
    public const int NightFrom = 17 * 60, NightUntil = 4 * 60, NightMinutes = GameClock.Day - NightFrom + NightUntil;

    public static bool IsNight(int minute) => minute % GameClock.Day is >= NightFrom or < NightUntil;

    /// <summary>The boss is there from nine in the evening to three.</summary>
    public const int From = 21 * 60, Until = 3 * 60;

    /// <summary>How near a player must come to one of <see cref="Ambushes"/>, in metres.</summary>
    public const float Reach = 9f;

    /// <summary>The walls are theirs: nearly all on top, away from the shops and the places that can be bought. Two below.</summary>
    public static readonly IReadOnlyList<(string Name, Vector2 At, bool OnWalls)> Ambushes = new (string, Vector2, bool)[]
    {
        ("the south-east walls", new(115.1f, -13.6f), true),
        ("the walls above Bastione Maiano", new(146.4f, 15.3f), true),
        ("the east walls", new(157.6f, 66.2f), true),
        ("Porta alla Fortezza", new(173.2f, 104.2f), true),
        ("the walls behind the Cassero", new(116.8f, 152.7f), true),
        ("the north-east walls", new(82.7f, 185.2f), true),
        ("the west walls", new(-114.2f, 105.2f), true),
        ("the walls above Via Amiata", new(-105.7f, 10.6f), true),
        ("Porta Corsica", new(-75.3f, -7.9f), true),
        ("under the fortress", new(80f, 110f), false),
        ("Chiasso degli Zuavi", new(20f, 80f), false),
    };

    /// <summary>Where they walk, all the way round the top of the walls: known places of the town, each next to the one before.</summary>
    public static readonly IReadOnlyList<string> Rounds = new[]
    {
        "Bastione Cavallerizza", "Porta Vecchia, on top", "ramp 0, top", "ramp 1, top", "ramp 2, top", "Bastione Maiano", "ramp 3, top", "Porta alla Fortezza, on top",
        "ramp 4, top", "Cassero Senese", "ramp 5, top", "ramp 6, top", "Monumento ai caduti", "Bastione Rimembranza", "Bastione Garibaldi", "Monumento a Giuseppe Garibaldi",
        "ramp 7, top", "Bastione Mulino a Vento", "Monumento a Giuseppe Mazzini", "ramp 8, top", "Porta Corsica, on top", "ramp 9, top",
    };

    /// <summary>How many groups walk <see cref="Rounds"/> at the same time, three men and two in turn.</summary>
    public const int Patrols = 4;

    public static int SizeOf(int patrol) => patrol % 2 == 0 ? 3 : 2;

    /// <summary>The first man of a patrol, and all of them together.</summary>
    public static int FirstOf(int patrol) => Enumerable.Range(0, patrol).Sum(SizeOf);

    public static readonly int PatrolMen = FirstOf(Patrols);

    /// <summary>Where the dealer stands, one bastion a day, looking at the town: known places of it.</summary>
    public static readonly IReadOnlyList<string> Corners = new[]
    {
        "Bastione Garibaldi", "Bastione Maiano", "Bastione Mulino a Vento", "Bastione Rimembranza", "Bastione Cavallerizza",
    };

    /// <summary>Whoever writes begins between nine in the evening and one: it takes two or three hours.</summary>
    public static bool IsWritingTime(int minute) => minute % GameClock.Day is >= 21 * 60 or < 1 * 60;

    /// <summary>Never the same corner two days running. What starts in the evening belongs to that evening.</summary>
    public static int CornerOf(int minute) => (GameClock.DayOf(minute) - (minute % GameClock.Day < 12 * 60 ? 1 : 0) + Corners.Count) % Corners.Count;

    public static bool IsMeetingTime(int minute) => minute % GameClock.Day is >= From or < Until;
}
