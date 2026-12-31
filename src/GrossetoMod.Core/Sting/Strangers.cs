using GrossetoMod.Core.Clients;

namespace GrossetoMod.Core.Sting;

/// <summary>Written into the save.</summary>
public sealed class StrangerState
{
    /// <summary>0 until the first day.</summary>
    public int Seed { get; set; }
    /// <summary>The last day on which the stranger was served, or was sent away by a blow.</summary>
    public int DoneDay { get; set; } = -1;
}

/// <param name="Who">Which of the strangers.</param>
/// <param name="From">Minute of the day.</param>
/// <param name="Pick">Chooses among the products on sale.</param>
public sealed record StrangerVisit(int Who, string Place, int From, int Until, bool Police, int Quantity, int Pick);

/// <summary>
/// Now and then somebody nobody knows stands in the town and asks for goods, paying more than the price. Some of them are
/// officers in plain clothes: the belt gives them away.
/// </summary>
public static class StrangerPlan
{
    public const int Strangers = 3, Stays = 4 * 60, Premium = 25;
    public static readonly IReadOnlyList<string> Places = new[] { "San Pietro", "San Francesco", "Misericordia", "Pozzo dello Spedale", "Monumento a Giuseppe Mazzini" };

    /// <summary>After the clients, who meet in the same places.</summary>
    public const int SpotNumber = 24;

    public static StrangerVisit? Of(int seed, int day, int dailyPercent, int policePercent)
    {
        var random = new Random(unchecked(seed * 486187739 + day));
        // All drawn at once: other settings do not change the rest.
        var (comes, police) = (random.Next(100) < dailyPercent, random.Next(100) < policePercent);
        var from = 10 * 60 + random.Next(9 * 4) * 15;
        var visit = new StrangerVisit(random.Next(Strangers), Places[random.Next(Places.Count)], from, from + Stays, police, random.Next(1, 5), random.Next(1 << 20));
        return comes ? visit : null;
    }

    public static StrangerVisit? Now(StrangerState state, int minute, int dailyPercent, int policePercent)
    {
        var time = minute % GameClock.Day;
        return state.DoneDay != GameClock.DayOf(minute) && Of(state.Seed, GameClock.DayOf(minute), dailyPercent, policePercent) is { } visit && time >= visit.From && time < visit.Until ? visit : null;
    }

    public static int Price(float listed, int quantity) => (int)MathF.Round(listed * quantity * (100 + Premium) / 100f);
}

public static class Packs
{
    /// <summary>Which packs make up exactly this many units, the largest first: nobody opens one to sell half of it.</summary>
    /// <param name="packs">Units in a pack, and how many there are.</param>
    /// <returns>How many of each, or null.</returns>
    public static int[]? Choose(IReadOnlyList<(int Size, int Count)> packs, int units)
    {
        var taken = new int[packs.Count];
        foreach (var i in Enumerable.Range(0, packs.Count).Where(i => packs[i].Size > 0).OrderByDescending(i => packs[i].Size))
        {
            taken[i] = Math.Min(packs[i].Count, units / packs[i].Size);
            units -= taken[i] * packs[i].Size;
        }
        return units == 0 ? taken : null;
    }
}
