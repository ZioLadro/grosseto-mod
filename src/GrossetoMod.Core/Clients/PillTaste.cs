using GrossetoMod.Core.Pills;

namespace GrossetoMod.Core.Clients;

/// <summary>What the clients who take pills think of them.</summary>
/// <param name="Share">How many of their orders are for pills, 0 to 1, when the player also sells something else.</param>
/// <param name="Bonus">Over the price, for the favourite color and again for the favourite stamp: 0.1 is 10% more.</param>
public sealed record PillTaste(double Share, double Bonus)
{
    public static readonly PillTaste None = new(0, 0);

    private const double Step = 5;

    /// <param name="roll">0 to 1, below 1. What is left of it serves the next choice, so that one roll is enough.</param>
    /// <returns>Whether this order is for pills, or null if there is nothing to choose between.</returns>
    public bool? Choose(bool pillsOnSale, bool othersOnSale, ref double roll)
    {
        if (!pillsOnSale || !othersOnSale || Share <= 0) return null;
        if (roll < Share)
        {
            roll /= Share;
            return true;
        }
        roll = (roll - Share) / (1 - Share);
        return false;
    }

    /// <summary>From 0 to 2: how much a pill is like the favourite one.</summary>
    public static int Match(PillLook? likes, PillLook? pill) =>
        likes == null || pill == null ? 0 : (likes.Color == pill.Color ? 1 : 0) + (likes.Stamp == pill.Stamp ? 1 : 0);

    /// <summary>An order the game has already priced, in its steps of five.</summary>
    public float Payment(float asked, int match) =>
        match <= 0 || Bonus <= 0 ? asked : (float)Math.Max(asked, Math.Round(asked * (1 + Bonus * match) / Step, MidpointRounding.AwayFromZero) * Step);
}
