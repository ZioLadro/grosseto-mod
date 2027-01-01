using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Map;

namespace GrossetoMod.Core.Police;

/// <summary>Known places of the town, one after the other and then again from the first. The officers find the streets by themselves.</summary>
public sealed record Beat(string Name, IReadOnlyList<string> Places);

/// <summary>
/// Who walks where, and when. Two officers go together. One pair is out for some hours of the day, both for most of
/// the night. Now and then a night beat passes the black market.
/// </summary>
public static class PatrolPlan
{
    public const int Pairs = 2, PairSize = 2, Most = Pairs * PairSize;

    /// <summary>One night in this many the eastern beat takes in the market.</summary>
    public const int MarketNight = 3;

    private static readonly Beat
        Corso = new("corso", new[] { "Corso Carducci", "San Pietro", "Monumento a Ettore Socci", "Piazza Dante", "Porta Vecchia, inside", "flat, door", "Monumento ad Andrea da Grosseto", "San Francesco" }),
        West = new("west", new[] { "Corso Carducci", "Via Mazzini", "Porta Corsica, inside", "Piazza Dante", "Monumento a Ettore Socci", "San Pietro" }),
        East = new("east", new[] { "San Francesco", "Pozzo dello Spedale", "Misericordia", "flat, door", "Piazza Dante", "Monumento ad Andrea da Grosseto" }),
        Market = new("market", new[] { "San Francesco", "Pozzo dello Spedale", "shop market", "Misericordia", "flat, door", "Piazza Dante", "Monumento ad Andrea da Grosseto" });

    /// <summary>Only while there is a curfew: a pair for each part of the town that the others leave alone. None of them passes the market.</summary>
    public static readonly IReadOnlyList<Beat> Night = new Beat[]
    {
        new("north", new[] { "Porta Nuova", "shop tattoo", "shop grocery", "wall carducci", "wall popolo" }),
        new("under the east walls", new[] { "grossetomod_garage, lookout", "grossetomod_carwash, lookout", "wall saffi", "wall mura_est", "ramp 1, bottom" }),
        new("under the west walls", new[] { "ramp 7, bottom", "grossetomod_warehouse, lookout", "wall goldoni", "Porta Corsica, inside", "ramp 8, bottom" }),
    };

    public static int NightMost => Night.Count * PairSize;

    public static readonly IReadOnlyList<Beat> Beats = new[] { Corso, West, East, Market }.Concat(Night).ToArray();

    /// <summary>The same as <see cref="Of"/> for the pairs of the curfew, in its hours.</summary>
    public static Beat? AtNight(int pair, int minute) => minute % GameClock.Day is >= CurfewPlan.From or < CurfewPlan.Until ? Night.ElementAtOrDefault(pair) : null;

    /// <summary>Where a pair should be walking, or null if it stays at the station.</summary>
    /// <param name="minute">Absolute, see <see cref="GameClock"/>.</param>
    public static Beat? Of(int pair, int minute)
    {
        var time = minute % GameClock.Day;
        // What starts in the evening belongs to that evening until dawn.
        var night = GameClock.DayOf(minute) - (time < 12 * 60 ? 1 : 0);
        return pair switch
        {
            0 when time >= 20 * 60 || time < 4 * 60 => Corso,
            0 when time is >= 9 * 60 and < 13 * 60 => Corso,
            0 when time is >= 15 * 60 and < 19 * 60 => West,
            1 when time >= 21 * 60 || time < 4 * 60 + 30 => night % MarketNight == MarketNight - 1 ? Market : East,
            _ => null,
        };
    }
}
