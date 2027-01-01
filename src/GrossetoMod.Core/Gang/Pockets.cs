using GrossetoMod.Core.Clients;

namespace GrossetoMod.Core.Gang;

/// <summary>What one of the gang has on him: full of goods in the afternoon, full of money before dawn.</summary>
/// <param name="Units">As he comes out.</param>
/// <param name="Cash">Dollars, when he goes home.</param>
public sealed record Pockets(int Units, int Cash)
{
    /// <summary>Of the goods, still unsold at the end; of the money, already there at the beginning.</summary>
    public const double UnitsLeft = 0.1, CashFirst = 0.05;

    /// <summary>Not everybody has the same: the poorest, out of 1.</summary>
    public const double Poorest = 0.75;

    /// <summary>How much of the night is gone, 0 to 1. Before it begins nothing is, after the end all of it.</summary>
    public static double Gone(int minute)
    {
        var clock = minute % GameClock.Day;
        if (clock >= GangPlan.NightFrom) clock -= GangPlan.NightFrom;
        else if (clock < GameClock.Day / 2) clock += GameClock.Day - GangPlan.NightFrom;
        else return 0;
        return Math.Min(1, clock / (double)GangPlan.NightMinutes);
    }

    /// <param name="roll">0 to 1: how well off he is.</param>
    public (int Units, int Cash) At(int minute, double roll)
    {
        var (gone, share) = (Gone(minute), Poorest + (1 - Poorest) * roll);
        return ((int)Math.Round(Units * share * Left(gone)), (int)Math.Round(Cash * share * (CashFirst + (1 - CashFirst) * gone)));
    }

    /// <summary>
    /// What he sells of what he still has, from one moment to another of the same night, and what he gets for it. Who has
    /// been robbed sells less: nothing comes out of nowhere.
    /// </summary>
    public (int Units, int Cash) Sell(int units, int from, int to)
    {
        var (before, after) = (Gone(from), Gone(to));
        if (after <= before || units <= 0 || Units <= 0) return (0, 0);
        var sold = units - (int)Math.Round(units * Left(after) / Left(before));
        return (sold, (int)Math.Round(sold * Cash * (1 - CashFirst) / (Units * (1 - UnitsLeft))));
    }

    private static double Left(double gone) => 1 - (1 - UnitsLeft) * gone;
}
