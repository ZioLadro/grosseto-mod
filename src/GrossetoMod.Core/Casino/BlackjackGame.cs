namespace GrossetoMod.Core.Casino;

public enum BlackjackTurn { Betting, Player, Dealer }

public enum BlackjackResult { None, Bust, Lost, Push, Won, Blackjack }

/// <summary>
/// The blackjack of the casino in Hyland Point: one pack for each round, the dealer stops at 17, nobody holds more than six
/// cards, a blackjack pays 3 to 2. The bet is taken before the cards and a round pays at most once.
/// </summary>
public sealed class BlackjackGame
{
    public const int MostCards = 6;
    private const int DealerStops = 17;

    private readonly Func<int, bool> _tryTakeMoney;
    private readonly Action<int> _giveMoney;
    private readonly Func<int, int>? _randomBelow;
    private readonly List<int> _player = new(), _dealer = new();
    private Deck _deck = null!;

    public BlackjackGame(Func<int, bool> tryTakeMoney, Action<int> giveMoney, Func<int, int>? randomBelow = null)
    {
        _tryTakeMoney = tryTakeMoney;
        _giveMoney = giveMoney;
        _randomBelow = randomBelow;
    }

    public BlackjackTurn Turn { get; private set; }
    public BlackjackResult Result { get; private set; }
    public int Bet { get; private set; }
    /// <summary>What the last round gave back, the bet included.</summary>
    public int Paid { get; private set; }
    public IReadOnlyList<int> Player => _player;
    /// <summary>The second card stays face down until the dealer's turn.</summary>
    public IReadOnlyList<int> Dealer => _dealer;

    /// <summary>False when a round is open or the player cannot pay.</summary>
    public bool Deal(int bet)
    {
        Deck.CheckBet(bet);
        if (Turn != BlackjackTurn.Betting || !_tryTakeMoney(bet)) return false;
        (Bet, Paid, Result) = (bet, 0, BlackjackResult.None);
        _deck = new Deck(_randomBelow);
        _player.Clear();
        _dealer.Clear();
        for (var i = 0; i < 2; i++)
        {
            _player.Add(_deck.Draw());
            _dealer.Add(_deck.Draw());
        }
        Turn = Score(_player) == 21 ? BlackjackTurn.Dealer : BlackjackTurn.Player;
        return true;
    }

    public void Hit()
    {
        if (Turn != BlackjackTurn.Player) throw new InvalidOperationException("Not the player's turn");
        _player.Add(_deck.Draw());
        var score = Score(_player);
        if (score > 21) End(BlackjackResult.Bust, 0);
        else if (score == 21 || _player.Count == MostCards) Turn = BlackjackTurn.Dealer;
    }

    public void Stand()
    {
        if (Turn != BlackjackTurn.Player) throw new InvalidOperationException("Not the player's turn");
        Turn = BlackjackTurn.Dealer;
    }

    /// <summary>One card at a time, so that it can be shown. False when the dealer has stopped: then the round is over and paid.</summary>
    public bool DealerDraws()
    {
        if (Turn != BlackjackTurn.Dealer) throw new InvalidOperationException("Not the dealer's turn");
        var dealer = Score(_dealer);
        if (dealer < DealerStops && _dealer.Count < MostCards)
        {
            _dealer.Add(_deck.Draw());
            return true;
        }
        var player = Score(_player);
        if (player == 21 && _player.Count == 2 && dealer != 21) End(BlackjackResult.Blackjack, Bet * 5 / 2);
        else if (dealer > 21 || player > dealer) End(BlackjackResult.Won, Bet * 2);
        else if (player == dealer) End(BlackjackResult.Push, Bet);
        else End(BlackjackResult.Lost, 0);
        return false;
    }

    /// <summary>Whoever leaves the table during a round loses the bet.</summary>
    public void Abandon() => Turn = BlackjackTurn.Betting;

    public static int Score(IEnumerable<int> cards)
    {
        int score = 0, aces = 0;
        foreach (var card in cards)
        {
            var value = Deck.ValueOf(card);
            if (value == 14) aces++;
            score += value == 14 ? 11 : Math.Min(10, value);
        }
        for (; score > 21 && aces > 0; aces--) score -= 10;
        return score;
    }

    private void End(BlackjackResult result, int paid)
    {
        (Turn, Result, Paid) = (BlackjackTurn.Betting, result, paid);
        if (paid > 0) _giveMoney(paid);
    }
}
