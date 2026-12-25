using GrossetoMod.Core.Poker;

public static class PokerTests
{
    /// <summary>"AS TD 9C": rank then suit.</summary>
    private static int[] Cards(string text) => text.Split(' ')
        .Select(c => "23456789TJQKA".IndexOf(c[0]) * 4 + "CDHS".IndexOf(c[1])).ToArray();

    public static void EveryFiveCardHandIsCountedCorrectly()
    {
        var counts = new int[10];
        Span<int> hand = stackalloc int[5];
        for (hand[0] = 0; hand[0] < 48; hand[0]++)
        for (hand[1] = hand[0] + 1; hand[1] < 49; hand[1]++)
        for (hand[2] = hand[1] + 1; hand[2] < 50; hand[2]++)
        for (hand[3] = hand[2] + 1; hand[3] < 51; hand[3]++)
        for (hand[4] = hand[3] + 1; hand[4] < 52; hand[4]++)
            counts[(int)HandEvaluator.Evaluate(hand)]++;

        Check.Equal(2_598_960, counts.Sum());
        Check.Equal(4, counts[(int)HandRank.RoyalFlush]);
        Check.Equal(36, counts[(int)HandRank.StraightFlush]);
        Check.Equal(624, counts[(int)HandRank.FourOfAKind]);
        Check.Equal(3_744, counts[(int)HandRank.FullHouse]);
        Check.Equal(5_108, counts[(int)HandRank.Flush]);
        Check.Equal(10_200, counts[(int)HandRank.Straight]);
        Check.Equal(54_912, counts[(int)HandRank.ThreeOfAKind]);
        Check.Equal(123_552, counts[(int)HandRank.TwoPair]);
        Check.Equal(337_920, counts[(int)HandRank.JacksOrBetter]);
    }

    public static void EdgeHandsInAnyOrder()
    {
        Check.Equal(HandRank.RoyalFlush, HandEvaluator.Evaluate(Cards("TS AS QS KS JS")));
        Check.Equal(HandRank.StraightFlush, HandEvaluator.Evaluate(Cards("5H AH 3H 2H 4H")));
        Check.Equal(HandRank.Straight, HandEvaluator.Evaluate(Cards("AS TD QC KH JS")));
        Check.Equal(HandRank.Nothing, HandEvaluator.Evaluate(Cards("QS KD AC 2H 3S")));
        Check.Equal(HandRank.JacksOrBetter, HandEvaluator.Evaluate(Cards("JS JD 2C 5H 9S")));
        Check.Equal(HandRank.Nothing, HandEvaluator.Evaluate(Cards("TS TD 2C 5H 9S")));
    }

    public static void PayTableMatchesTheSpecification()
    {
        var expected = new[] { 0, 1, 2, 3, 4, 6, 9, 25, 50, 250 };
        foreach (var rank in Enum.GetValues<HandRank>()) Check.Equal(expected[(int)rank], PayTable.PerCoin(rank, 1));
        Check.Equal(250, PayTable.PerCoin(HandRank.RoyalFlush, 4));
        Check.Equal(800, PayTable.PerCoin(HandRank.RoyalFlush, 5));
    }

    private sealed class Wallet
    {
        public int Cash;
        public bool TryTake(int amount) { if (Cash < amount) return false; Cash -= amount; return true; }
        public void Give(int amount) => Cash += amount;
    }

    public static void MoneyIsExactOverManyHands()
    {
        var random = new Random(1);
        var wallet = new Wallet { Cash = 10_000_000 };
        var game = new VideoPokerGame(wallet.TryTake, wallet.Give, random.Next);
        for (var i = 0; i < 20_000; i++)
        {
            var coins = random.Next(1, 6);
            var value = PayTable.CoinValues[random.Next(3)];
            var before = wallet.Cash;
            Check.True(game.Deal(coins, value), "deal refused");
            Check.Equal(before - coins * value, wallet.Cash);
            var hold = random.Next(32);
            var dealt = game.Hand.ToArray();
            var won = game.Draw(hold);
            Check.Equal(before - coins * value + won, wallet.Cash);
            Check.Equal(PayTable.PerCoin(game.Rank, coins) * coins * value, won);
            for (var c = 0; c < 5; c++)
            {
                if ((hold & (1 << c)) != 0) Check.Equal(dealt[c], game.Hand[c]);
                else Check.True(!dealt.Contains(game.Hand[c]), "a discarded card came back");
            }
            Check.Equal(5, game.Hand.Distinct().Count());
        }
    }

    public static void NoMoneyNoCards()
    {
        var wallet = new Wallet { Cash = 24 };
        var game = new VideoPokerGame(wallet.TryTake, wallet.Give);
        Check.True(!game.Deal(1, 25), "dealt without money");
        Check.Equal(24, wallet.Cash);
        Check.True(!game.HandInProgress, "hand opened without money");
    }

    public static void AHandCannotBePaidTwiceOrRefunded()
    {
        var wallet = new Wallet { Cash = 1000 };
        var game = new VideoPokerGame(wallet.TryTake, wallet.Give);
        game.Deal(5, 5);
        Check.True(!game.Deal(5, 5), "second deal during a hand");
        Check.Equal(975, wallet.Cash);
        game.Abandon();
        Check.Equal(975, wallet.Cash);
        try { game.Draw(31); }
        catch (InvalidOperationException) { return; }
        throw new Exception("draw allowed after leaving the hand");
    }

    public static void ShuffleIsUniform()
    {
        // With the real generator: each card should be dealt first about equally often.
        const int hands = 104_000;
        var seen = new int[52];
        var game = new VideoPokerGame(_ => true, _ => { });
        for (var i = 0; i < hands; i++)
        {
            game.Deal(1, 5);
            seen[game.Hand[0]]++;
            game.Abandon();
        }
        const double expected = hands / 52.0;
        var chiSquare = seen.Sum(n => (n - expected) * (n - expected) / expected);
        // 51 degrees of freedom: a fair shuffle exceeds 120 about once in ten million runs.
        Check.True(chiSquare < 120, $"chi-square {chiSquare:0.0}");
    }
}
