namespace GrossetoMod.Core.Poker;

public static class PayTable
{
    public const int MaxCoins = 5;
    public static readonly IReadOnlyList<int> CoinValues = new[] { 5, 25, 100 };

    /// <summary>Coins paid for each coin bet.</summary>
    public static int PerCoin(HandRank rank, int coins) => rank switch
    {
        HandRank.RoyalFlush => coins == MaxCoins ? 800 : 250,
        HandRank.StraightFlush => 50,
        HandRank.FourOfAKind => 25,
        HandRank.FullHouse => 9,
        HandRank.Flush => 6,
        HandRank.Straight => 4,
        HandRank.ThreeOfAKind => 3,
        HandRank.TwoPair => 2,
        HandRank.JacksOrBetter => 1,
        _ => 0,
    };
}
