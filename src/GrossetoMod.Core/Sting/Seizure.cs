namespace GrossetoMod.Core.Sting;

public static class Seizure
{
    public const double CashShare = 0.5;
    public const double GoodsShare = 0.7;

    /// <summary>
    /// How many packages to take from each stack, so that every stack is hit in proportion and the
    /// total of doses is the wanted share, give or take one package.
    /// </summary>
    /// <param name="stacks">Doses in a package, and packages.</param>
    public static int[] Goods(IReadOnlyList<(int units, int packages)> stacks, double share = GoodsShare)
    {
        var taken = new int[stacks.Count];
        double owed = 0;
        for (var i = 0; i < stacks.Count; i++)
        {
            var (units, packages) = stacks[i];
            if (units <= 0 || packages <= 0) continue;
            owed += units * packages * share;
            // What rounding leaves behind is settled with the next stacks.
            taken[i] = Math.Clamp((int)Math.Floor(owed / units + 0.5), 0, packages);
            owed -= taken[i] * units;
        }
        return taken;
    }

    /// <summary>Whole dollars.</summary>
    public static int Cash(double balance, double share = CashShare) => balance <= 0 ? 0 : (int)Math.Floor(balance * share);
}
