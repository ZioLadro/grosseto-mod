using System.Security.Cryptography;

namespace GrossetoMod.Core.Casino;

/// <summary>In the order in which they follow each other on a reel of the game.</summary>
public enum SlotSymbol { Seven, Watermelon, Cherry, Bell, Lemon, Grape }

public enum SlotPrize { None, Mini, Small, Big, Jackpot }

/// <summary>
/// The slot machine of the casino in Hyland Point: three reels, six symbols equally likely. The result is known as soon as the
/// handle is pulled; the money comes when the reels stop, or when the player leaves before that.
/// </summary>
public sealed class SlotGame
{
    public const int Reels = 3;
    public static readonly IReadOnlyList<int> Bets = new[] { 5, 10, 25, 50, 100 };

    private readonly Func<int, bool> _tryTakeMoney;
    private readonly Action<int> _giveMoney;
    private readonly Func<int, int> _randomBelow;
    private readonly SlotSymbol[] _symbols = new SlotSymbol[Reels];
    private int _due;

    public SlotGame(Func<int, bool> tryTakeMoney, Action<int> giveMoney, Func<int, int>? randomBelow = null)
    {
        _tryTakeMoney = tryTakeMoney;
        _giveMoney = giveMoney;
        _randomBelow = randomBelow ?? RandomNumberGenerator.GetInt32;
    }

    public bool Spinning { get; private set; }
    public IReadOnlyList<SlotSymbol> Symbols => _symbols;
    public SlotPrize Prize { get; private set; }

    /// <summary>False while the reels turn or when the player cannot pay.</summary>
    public bool Pull(int bet)
    {
        if (!Bets.Contains(bet)) throw new ArgumentOutOfRangeException(nameof(bet));
        if (Spinning || !_tryTakeMoney(bet)) return false;
        for (var i = 0; i < Reels; i++) _symbols[i] = (SlotSymbol)_randomBelow(6);
        Prize = PrizeFor(_symbols);
        _due = bet * Multiplier(Prize);
        Spinning = true;
        return true;
    }

    /// <summary>Pays what is due, once.</summary>
    /// <returns>The dollars won.</returns>
    public int Collect()
    {
        if (!Spinning) return 0;
        Spinning = false;
        if (_due > 0) _giveMoney(_due);
        return _due;
    }

    public static int Multiplier(SlotPrize prize) => prize switch
    {
        SlotPrize.Mini => 2,
        SlotPrize.Small => 10,
        SlotPrize.Big => 25,
        SlotPrize.Jackpot => 100,
        _ => 0,
    };

    public static SlotPrize PrizeFor(IReadOnlyList<SlotSymbol> symbols)
    {
        if (symbols.All(s => s == symbols[0]))
            return symbols[0] switch { SlotSymbol.Seven => SlotPrize.Jackpot, SlotSymbol.Bell => SlotPrize.Big, _ => SlotPrize.Small };
        return symbols.Any(s => s is SlotSymbol.Seven or SlotSymbol.Bell) ? SlotPrize.None : SlotPrize.Mini;
    }
}
