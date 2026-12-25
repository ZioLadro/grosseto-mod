using System.Security.Cryptography;

namespace GrossetoMod.Core.Poker;

/// <summary>
/// One Jacks or Better machine. The bet is taken before any card is dealt and a hand
/// pays at most once, so closing the window at any moment neither refunds nor
/// duplicates money.
/// </summary>
public sealed class VideoPokerGame
{
    private readonly Func<int, bool> _tryTakeMoney;
    private readonly Action<int> _giveMoney;
    private readonly Func<int, int> _randomBelow;
    private readonly int[] _deck = new int[52];
    private readonly int[] _hand = new int[5];

    /// <param name="tryTakeMoney">Takes the dollars, or returns false and takes nothing.</param>
    /// <param name="randomBelow">Uniform integer in [0, n). Defaults to the system's secure generator.</param>
    public VideoPokerGame(Func<int, bool> tryTakeMoney, Action<int> giveMoney, Func<int, int>? randomBelow = null)
    {
        _tryTakeMoney = tryTakeMoney;
        _giveMoney = giveMoney;
        _randomBelow = randomBelow ?? RandomNumberGenerator.GetInt32;
    }

    public bool HandInProgress { get; private set; }
    public IReadOnlyList<int> Hand => _hand;
    public HandRank Rank => HandEvaluator.Evaluate(_hand);
    public int Coins { get; private set; }
    public int CoinValue { get; private set; }

    /// <summary>False when a hand is already open or the player cannot pay.</summary>
    public bool Deal(int coins, int coinValue)
    {
        if (coins < 1 || coins > PayTable.MaxCoins) throw new ArgumentOutOfRangeException(nameof(coins));
        if (!PayTable.CoinValues.Contains(coinValue)) throw new ArgumentOutOfRangeException(nameof(coinValue));
        if (HandInProgress || !_tryTakeMoney(coins * coinValue)) return false;

        Coins = coins;
        CoinValue = coinValue;
        HandInProgress = true;
        Shuffle();
        Array.Copy(_deck, _hand, 5);
        return true;
    }

    /// <summary>Replaces the cards not held, pays, closes the hand. Returns the dollars won.</summary>
    /// <param name="holdMask">Bit 0 is the first card.</param>
    public int Draw(int holdMask)
    {
        if (!HandInProgress) throw new InvalidOperationException("No hand in progress");
        HandInProgress = false;
        var next = 5;
        for (var i = 0; i < 5; i++)
            if ((holdMask & (1 << i)) == 0) _hand[i] = _deck[next++];
        var won = PayTable.PerCoin(Rank, Coins) * Coins * CoinValue;
        if (won > 0) _giveMoney(won);
        return won;
    }

    /// <summary>The player leaves mid-hand: the bet is lost.</summary>
    public void Abandon() => HandInProgress = false;

    private void Shuffle()
    {
        for (var i = 0; i < _deck.Length; i++) _deck[i] = i;
        for (var i = _deck.Length - 1; i > 0; i--)
        {
            var j = _randomBelow(i + 1);
            (_deck[i], _deck[j]) = (_deck[j], _deck[i]);
        }
    }
}
