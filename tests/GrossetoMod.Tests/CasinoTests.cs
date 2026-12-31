using GrossetoMod.Core.Casino;

public static class CasinoTests
{
    private sealed class Wallet
    {
        public int Cash = 1000;
        public bool TryTake(int amount) { if (Cash < amount) return false; Cash -= amount; return true; }
        public void Give(int amount) => Cash += amount;
    }

    private static int Card(string c) => "23456789TJQKA".IndexOf(c[0]) * 4 + "CDHS".IndexOf(c[1]);

    /// <summary>Makes a pack give exactly these cards, in this order.</summary>
    private static Func<int, int> Stacked(string cards)
    {
        var left = Enumerable.Range(0, 52).ToList();
        var next = new Queue<int>(cards.Split(' ').Select(Card));
        return _ =>
        {
            var at = left.IndexOf(next.Dequeue());
            left.RemoveAt(at);
            return at;
        };
    }

    private static (BlackjackGame, Wallet) Table(string cards)
    {
        var wallet = new Wallet();
        var game = new BlackjackGame(wallet.TryTake, wallet.Give, Stacked(cards));
        Check.True(game.Deal(100), "deal refused");
        Check.Equal(900, wallet.Cash);
        return (game, wallet);
    }

    private static void Finish(BlackjackGame game) { while (game.DealerDraws()) { } }

    public static void AcesCountElevenUntilTheyAreTooMuch()
    {
        int Score(string cards) => BlackjackGame.Score(cards.Split(' ').Select(Card));
        Check.Equal(21, Score("AS KD"));
        Check.Equal(12, Score("AS AD"));
        Check.Equal(21, Score("AS AD 9C"));
        Check.Equal(13, Score("AS TD 2C"));
        Check.Equal(30, Score("KS QD JC"));
    }

    public static void BlackjackPaysThreeToTwoAtOnce()
    {
        var (game, wallet) = Table("AS 9D KS 8D");
        Check.Equal(BlackjackTurn.Dealer, game.Turn);
        Finish(game);
        Check.Equal(BlackjackResult.Blackjack, game.Result);
        Check.Equal(1150, wallet.Cash);
        (game, wallet) = Table("AS AD KS KD");
        Finish(game);
        Check.Equal(BlackjackResult.Push, game.Result);
        Check.Equal(1000, wallet.Cash);
    }

    public static void ABustLosesBeforeTheDealerPlays()
    {
        var (game, wallet) = Table("TS 9D 6S 8D KC");
        game.Hit();
        Check.Equal(BlackjackResult.Bust, game.Result);
        Check.Equal(BlackjackTurn.Betting, game.Turn);
        Check.Equal(2, game.Dealer.Count);
        Check.Equal(900, wallet.Cash);
    }

    public static void TheDealerDrawsToSixteenAndStandsOnSeventeen()
    {
        var (game, wallet) = Table("TS 9D 8S 7D TC");
        game.Stand();
        Check.True(game.DealerDraws(), "stopped at 16");
        Check.True(!game.DealerDraws(), "went on after 26");
        Check.Equal(BlackjackResult.Won, game.Result);
        Check.Equal(1100, wallet.Cash);
        (game, wallet) = Table("TS TD 6S 7D");
        game.Stand();
        Check.True(!game.DealerDraws(), "drew at 17");
        Check.Equal(BlackjackResult.Lost, game.Result);
        Check.Equal(900, wallet.Cash);
    }

    public static void TwentyOneWithThreeCardsIsNotABlackjack()
    {
        var (game, wallet) = Table("7S TD 7H TC 7D");
        game.Hit();
        Check.Equal(BlackjackTurn.Dealer, game.Turn);
        Finish(game);
        Check.Equal(BlackjackResult.Won, game.Result);
        Check.Equal(1100, wallet.Cash);
    }

    public static void NobodyHoldsMoreThanSixCards()
    {
        var (game, _) = Table("2S TD 2H 9D 2C 3S 3H 2D");
        for (var i = 0; i < 4; i++) game.Hit();
        Check.Equal(6, game.Player.Count);
        Check.Equal(BlackjackTurn.Dealer, game.Turn);
    }

    public static void MoneyOfBlackjackIsExactOverManyRounds()
    {
        var random = new Random(3);
        var wallet = new Wallet { Cash = 10_000_000 };
        var game = new BlackjackGame(wallet.TryTake, wallet.Give, random.Next);
        long bets = 0, paid = 0;
        for (var i = 0; i < 60_000; i++)
        {
            var before = wallet.Cash;
            Check.True(game.Deal(100), "deal refused");
            while (game.Turn == BlackjackTurn.Player)
                if (BlackjackGame.Score(game.Player) < 16) game.Hit(); else game.Stand();
            if (game.Turn == BlackjackTurn.Dealer) Finish(game);
            Check.Equal(before - 100 + game.Paid, wallet.Cash);
            Check.Equal(game.Player.Count + game.Dealer.Count, game.Player.Concat(game.Dealer).Distinct().Count());
            (bets, paid) = (bets + 100, paid + game.Paid);
        }
        var back = paid / (double)bets;
        Check.True(back is > 0.9 and < 1.0, $"gives back {back:0.000}");
    }

    public static void TheWholeRideMultipliesByTwenty()
    {
        var wallet = new Wallet();
        var game = new RideTheBusGame(wallet.TryTake, wallet.Give, Stacked("5H 9S 7C KD"));
        Check.True(game.Start(50), "refused");
        Check.Equal(50, game.Worth);
        Check.True(game.Answer(0), "red");
        Check.Equal(100, game.Worth);
        Check.True(game.Answer(0), "higher");
        Check.Equal(150, game.Worth);
        Check.True(game.Answer(0), "inside");
        Check.Equal(200, game.Worth);
        Check.Equal(950, wallet.Cash);
        Check.True(game.Answer(2), "diamonds");
        Check.Equal(1950, wallet.Cash);
        Check.True(!game.Riding, "still riding");
        Check.Equal(0, game.Leave());
        Check.Equal(1950, wallet.Cash);
    }

    public static void EqualCardsCountAsHigherAndInside()
    {
        var wallet = new Wallet();
        var game = new RideTheBusGame(wallet.TryTake, wallet.Give, Stacked("9H 9S 9C 2D"));
        game.Start(10);
        Check.True(game.Answer(0) && game.Answer(0) && game.Answer(0), "equal cards");
    }

    public static void LeavingTheBusPaysAndAWrongOrLateAnswerDoesNot()
    {
        var wallet = new Wallet();
        var game = new RideTheBusGame(wallet.TryTake, wallet.Give, Stacked("5H 9S"));
        game.Start(100);
        game.Answer(0);
        Check.Equal(200, game.Leave());
        Check.Equal(1100, wallet.Cash);

        game = new RideTheBusGame(wallet.TryTake, wallet.Give, Stacked("5H 9S"));
        game.Start(100);
        Check.True(!game.Answer(1), "black was right");
        Check.Equal(0, game.Leave());
        Check.Equal(1000, wallet.Cash);

        game = new RideTheBusGame(wallet.TryTake, wallet.Give, Stacked("5H 9S"));
        game.Start(100);
        Check.True(!game.Answer(null), "no answer was right");
        Check.Equal(900, wallet.Cash);
    }

    public static void EveryPullOfTheReelsPaysLikeTheMachine()
    {
        var count = new int[5];
        var paid = 0;
        for (var a = 0; a < 6; a++)
        for (var b = 0; b < 6; b++)
        for (var c = 0; c < 6; c++)
        {
            var next = new Queue<int>(new[] { a, b, c });
            var wallet = new Wallet { Cash = 5 };
            var game = new SlotGame(wallet.TryTake, wallet.Give, _ => next.Dequeue());
            Check.True(game.Pull(5), "refused");
            Check.Equal(0, wallet.Cash);
            Check.True(!game.Pull(5), "pulled twice");
            var won = game.Collect();
            Check.Equal(0, game.Collect());
            Check.Equal(won, wallet.Cash);
            count[(int)game.Prize]++;
            paid += won / 5;
        }
        Check.Equal("150,60,4,1,1", string.Join(",", count));
        // The machine of the game gives back more than it takes: 285 for every 216.
        Check.Equal(285, paid);
    }

    public static void WithoutMoneyNothingStarts()
    {
        var wallet = new Wallet { Cash = 4 };
        Check.True(!new SlotGame(wallet.TryTake, wallet.Give).Pull(5), "slot");
        Check.True(!new BlackjackGame(wallet.TryTake, wallet.Give).Deal(10), "blackjack");
        Check.True(!new RideTheBusGame(wallet.TryTake, wallet.Give).Start(10), "bus");
        Check.Equal(4, wallet.Cash);
    }
}
