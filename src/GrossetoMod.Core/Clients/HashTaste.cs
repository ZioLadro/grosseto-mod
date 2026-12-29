namespace GrossetoMod.Core.Clients;

/// <summary>The clients of the town would rather have hash than weed, and pay it more.</summary>
/// <param name="Share">How many orders are for hash, 0 to 1, when the player sells both.</param>
/// <param name="Bonus">Over the market value: 0.15 is 15% more.</param>
public sealed record HashTaste(double Share, double Bonus)
{
    public static readonly HashTaste None = new(0, 0);

    /// <summary>The game writes its prices in steps of five.</summary>
    private const double Step = 5;

    /// <param name="roll">0 to 1, below 1.</param>
    /// <returns>Whether this order is for hash, or null if there is nothing to choose between.</returns>
    public bool? Choose(bool hashOnSale, bool othersOnSale, double roll) => hashOnSale && othersOnSale && Share > 0 ? roll < Share : null;

    public double Value(double marketValue, bool isHash) => isHash ? marketValue * (1 + Bonus) : marketValue;

    /// <summary>An order the game has already priced.</summary>
    public float Payment(float asked, bool isHash) =>
        !isHash || Bonus <= 0 ? asked : (float)Math.Max(asked, Math.Round(Value(asked, true) / Step, MidpointRounding.AwayFromZero) * Step);
}
