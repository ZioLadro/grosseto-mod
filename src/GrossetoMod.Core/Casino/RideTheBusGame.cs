namespace GrossetoMod.Core.Casino;

public enum BusQuestion { RedOrBlack, HigherOrLower, InsideOrOutside, Suit }

/// <summary>
/// The Ride the Bus of the casino in Hyland Point: four questions about the next card, each worth more. Before each answer one
/// may leave with what is already won; a wrong or a late answer loses everything.
/// </summary>
public sealed class RideTheBusGame
{
    public const float SecondsToAnswer = 6f;
    /// <summary>What the bet becomes after each right answer.</summary>
    public static readonly IReadOnlyList<int> Multipliers = new[] { 2, 3, 4, 20 };
    /// <summary>The answers about the suit, in the order of the game.</summary>
    public static readonly IReadOnlyList<Suit> Suits = new[] { Suit.Hearts, Suit.Clubs, Suit.Diamonds, Suit.Spades };

    private readonly Func<int, bool> _tryTakeMoney;
    private readonly Action<int> _giveMoney;
    private readonly Func<int, int>? _randomBelow;
    private readonly List<int> _cards = new();
    private Deck _deck = null!;

    public RideTheBusGame(Func<int, bool> tryTakeMoney, Action<int> giveMoney, Func<int, int>? randomBelow = null)
    {
        _tryTakeMoney = tryTakeMoney;
        _giveMoney = giveMoney;
        _randomBelow = randomBelow;
    }

    public bool Riding { get; private set; }
    public int Bet { get; private set; }
    public IReadOnlyList<int> Cards => _cards;
    public BusQuestion Question => (BusQuestion)_cards.Count;
    /// <summary>What one takes home by leaving now.</summary>
    public int Worth => _cards.Count == 0 ? Bet : Bet * Multipliers[_cards.Count - 1];

    /// <summary>False when a ride is open or the player cannot pay.</summary>
    public bool Start(int bet)
    {
        Deck.CheckBet(bet);
        if (Riding || !_tryTakeMoney(bet)) return false;
        _deck = new Deck(_randomBelow);
        _cards.Clear();
        (Bet, Riding) = (bet, true);
        return true;
    }

    public static int AnswersTo(BusQuestion question) => question == BusQuestion.Suit ? 4 : 2;

    /// <summary>Turns the next card. After the last right answer the prize is paid.</summary>
    /// <param name="answer">Counted from 0. Null if the time ran out.</param>
    public bool Answer(int? answer)
    {
        if (!Riding) throw new InvalidOperationException("No ride in progress");
        var card = _deck.Draw();
        var right = Right(card) == answer;
        _cards.Add(card);
        if (!right) Riding = false;
        else if (_cards.Count == Multipliers.Count) Leave();
        return right;
    }

    /// <summary>Takes home what the ride is worth.</summary>
    /// <returns>The dollars paid, 0 without a ride.</returns>
    public int Leave()
    {
        if (!Riding) return 0;
        Riding = false;
        _giveMoney(Worth);
        return Worth;
    }

    private int Right(int card)
    {
        var value = Deck.ValueOf(card);
        switch (Question)
        {
            case BusQuestion.RedOrBlack:
                return Deck.SuitOf(card) is Suit.Hearts or Suit.Diamonds ? 0 : 1;
            case BusQuestion.HigherOrLower:
                // A card of the same value counts as higher, and on the edge as inside.
                return value >= Deck.ValueOf(_cards[0]) ? 0 : 1;
            case BusQuestion.InsideOrOutside:
                var (a, b) = (Deck.ValueOf(_cards[0]), Deck.ValueOf(_cards[1]));
                return value >= Math.Min(a, b) && value <= Math.Max(a, b) ? 0 : 1;
            default:
                return Suits.ToList().IndexOf(Deck.SuitOf(card));
        }
    }
}
