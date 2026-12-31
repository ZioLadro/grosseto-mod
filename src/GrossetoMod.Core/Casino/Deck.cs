using System.Security.Cryptography;

namespace GrossetoMod.Core.Casino;

/// <summary>One pack of 52, from which cards leave at random as at the tables of the game. Cards are numbered as in <see cref="Poker.HandEvaluator"/>.</summary>
public sealed class Deck
{
    /// <summary>What one can put on a table of the casino.</summary>
    public const int LeastBet = 10, MostBet = 1000, BetStep = 10;

    private readonly Func<int, int> _randomBelow;
    private readonly List<int> _left = Enumerable.Range(0, 52).ToList();

    /// <param name="randomBelow">Uniform integer in [0, n). Defaults to the system's secure generator.</param>
    public Deck(Func<int, int>? randomBelow = null) => _randomBelow = randomBelow ?? RandomNumberGenerator.GetInt32;

    public int Draw()
    {
        var at = _randomBelow(_left.Count);
        var card = _left[at];
        _left.RemoveAt(at);
        return card;
    }

    /// <summary>2 to 14, the ace.</summary>
    public static int ValueOf(int card) => card / 4 + 2;

    public static Suit SuitOf(int card) => (Suit)(card % 4);

    internal static void CheckBet(int bet)
    {
        if (bet < LeastBet || bet > MostBet || bet % BetStep != 0) throw new ArgumentOutOfRangeException(nameof(bet));
    }
}

public enum Suit { Clubs, Diamonds, Hearts, Spades }
