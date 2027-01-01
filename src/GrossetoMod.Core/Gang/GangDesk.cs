using GrossetoMod.Core.Clients;

namespace GrossetoMod.Core.Gang;

/// <param name="Units">Sold in town before the gang takes notice.</param>
/// <param name="TributeLeast">Units asked of a beginner.</param>
/// <param name="TributeMost">Units asked at the highest rank.</param>
/// <param name="TributeDays">From one tribute to the next.</param>
/// <param name="AmbushLeastHours">Between two ambushes.</param>
/// <param name="AmbushMostHours">The same, when the gang is almost finished.</param>
/// <param name="BossHealth">Everybody else has 100.</param>
/// <param name="Prize">Dollars that the boss leaves behind.</param>
/// <param name="PrizeXp">For beating him.</param>
/// <param name="WritingLeastHours">Between two writings on the walls.</param>
/// <param name="ManUnits">On each of the men as they come out, see <see cref="Pockets"/>.</param>
/// <param name="ManCash">On each of them before dawn.</param>
public sealed record GangRules(int Units = 60, int TributeLeast = 10, int TributeMost = 40, int TributeDays = 7, int AmbushLeastHours = 12, int AmbushMostHours = 48,
    int BossHealth = 300, int Prize = 5000, int PrizeXp = 500,
    int WritingLeastHours = 24, int WritingMostHours = 48, int ManUnits = 12, int ManCash = 400, int DealerUnits = 30, int DealerCash = 1500)
{
    /// <summary>The game's own numbers, out of <see cref="GangState.Most"/>.</summary>
    public const int AmbushWon = 100, ClientWon = 75, DealerBeaten = 100;

    /// <summary>A writing that is cleaned away, one that is painted over, and the man stopped before he has finished.</summary>
    public const int WritingCleaned = 25, WritingCovered = 50, WriterStopped = 50;

    /// <summary>One of the four patrols of a night: all of them are an ambush.</summary>
    public const int PatrolWon = 25;

    /// <summary>Hours before the men go round again: the next night if beaten, the same one if whoever they were after got away.</summary>
    public const int PatrolBeatenHours = 12, PatrolLostHours = 3;
    public const int DealerAwayDays = 2;

    /// <summary>After a lost fight the boss is back the next night.</summary>
    public const int DuelAgainHours = 12;

    /// <summary>Game minutes between two sales, and after one that came to nothing.</summary>
    public const int SaleLeast = 120, SaleMost = 300, SaleAgain = 45;

    /// <summary>What the game's own cartel finds worth stealing from a box: things, their value, and game minutes without being touched.</summary>
    public const int TheftItems = 2, TheftValue = 200, TheftStill = 360;

    /// <summary>And from a dealer.</summary>
    public const int RobbedItems = 4, RobbedCash = 100;

    /// <summary>Nights to go and meet the boss, and days to find the tribute.</summary>
    public const int MeetNights = 3, DaysToPay = 3;
    public const int TopRank = 10;

    /// <param name="rank">0 to <see cref="TopRank"/>.</param>
    public int TributeUnits(int rank)
    {
        var units = TributeLeast + (TributeMost - TributeLeast) * Math.Clamp(rank, 0, TopRank) / (double)TopRank;
        return Math.Max(5, (int)Math.Round(units / 5.0) * 5);
    }

    public static bool WorthStealing(int items, float value, int still) => items >= TheftItems && value >= TheftValue && still >= TheftStill;

    /// <summary>
    /// How likely it is that a client buys from the gang's dealer. The game's own rule loses those below a quarter of the
    /// friendship: here a strong gang also tempts those who are only lukewarm.
    /// </summary>
    /// <param name="friendship">0 to 1, or null for who does not buy from the players yet.</param>
    public static double Tempted(double? friendship, int influence)
    {
        if (friendship is not { } known) return 1;
        var limit = 0.25 + 0.35 * Math.Clamp(influence, 0, GangState.Most) / GangState.Most;
        return Math.Clamp(1 - known / limit, 0, 1);
    }

    /// <summary>Game minutes to the next ambush: the stronger the gang, the sooner.</summary>
    /// <param name="roll">0 to 1.</param>
    public int AmbushDelay(int influence, double roll)
    {
        // Half way down, like in the game, at full strength.
        var most = AmbushMostHours - (AmbushMostHours - AmbushLeastHours) * 2 / 3.0 * Math.Clamp(influence, 0, GangState.Most) / GangState.Most;
        return (int)((AmbushLeastHours + (most - AmbushLeastHours) * roll) * 60);
    }
}

public sealed record Product(string Id, string Name);

/// <summary>What the desk asks of whoever knows the game.</summary>
public interface IGangOutput
{
    /// <summary>A message of the boss.</summary>
    /// <param name="canRefuse">With a reply to break the truce.</param>
    void Say(string textKey, object[] args, bool canRefuse);

    /// <summary>The replies to the old messages no longer make sense.</summary>
    void ClearReplies();

    /// <summary>The gang has lost ground.</summary>
    void Weaker(int before, int now);

    /// <summary>Puts money in the box of the tribute.</summary>
    /// <returns>False if it cannot be done now: it is asked again.</returns>
    bool LeavePrize(int dollars);
}

/// <summary>What the gang decides. Host only.</summary>
public sealed class GangDesk
{
    /// <summary>Nobody writes at night: the message would be lost in the sleep.</summary>
    private const int WritesFrom = 9 * 60, WritesUntil = 21 * 60;

    private readonly GangRules _rules;
    private readonly IGangOutput _output;
    private readonly Random _random;
    private readonly Func<IReadOnlyList<Product>> _products;

    /// <param name="products">What the players sell now.</param>
    public GangDesk(GangState state, GangRules rules, IGangOutput output, Random random, Func<IReadOnlyList<Product>> products)
    {
        (State, _rules, _output, _random, _products) = (state, rules, output, random, products);
        state.Influence = Math.Clamp(state.Influence, 0, GangState.Most);
    }

    public GangState State { get; }

    /// <summary>The boss is waiting, now.</summary>
    public bool IsWaiting(int now) => GangPlan.IsMeetingTime(now) && (State.Standing == Standing.Invited && now < State.MeetBy || State.Standing == Standing.Showdown && now >= State.DuelFrom);

    public void Sold(int units) => State.Sold += Math.Max(0, units);

    /// <summary>The module starts again: the time it was off does not count.</summary>
    public void Resume(int now)
    {
        if (State.Seen is { } seen && now > seen)
        {
            var off = now - seen;
            State.MeetBy += off;
            State.NextTribute += off;
            State.NextAmbush += off;
            if (State.NextTheft != 0) State.NextTheft += off;
            if (State.NextWriting != 0) State.NextWriting += off;
            State.NextPatrol += off;
            for (var i = 0; i < State.PatrolsBack.Count; i++) State.PatrolsBack[i] += off;
            State.DealerBack += off;
            State.NextSale += off;
            State.DuelFrom += off;
            if (State.Tribute != null) State.Tribute.Due += off;
        }
        State.Seen = now;
    }

    public void Update(int now, int rank)
    {
        State.Seen = now;
        switch (State.Standing)
        {
            case Standing.Unknown when State.Sold >= _rules.Units && Writes(now):
                State.Standing = Standing.Invited;
                State.MeetBy = (GameClock.DayOf(now) + GangRules.MeetNights) * GameClock.Day + GangPlan.Until;
                _output.Say("invite", Array.Empty<object>(), false);
                break;
            case Standing.Invited when now >= State.MeetBy:
                Fight(now, "ignored");
                break;
            case Standing.Truce when State.Tribute is { } tribute:
                if (now >= tribute.Due + GameClock.Day) Fight(now, "unpaid");
                else if (now >= tribute.Due && !tribute.Late)
                {
                    tribute.Late = true;
                    _output.Say("late", new object[] { tribute.Units, tribute.ProductName }, false);
                }
                break;
            case Standing.War when State.Influence <= 0:
                // Nothing left in the streets: only he remains. He writes by day, for the same night.
                if (!Writes(now)) break;
                State.Standing = Standing.Showdown;
                State.DuelFrom = now;
                _output.ClearReplies();
                _output.Say("duel", Array.Empty<object>(), false);
                break;
            case Standing.Beaten when !State.Paid && Writes(now) && _output.LeavePrize(_rules.Prize):
                State.Paid = State.PrizeThere = true;
                _output.Say("farewell", Array.Empty<object>(), false);
                break;
            case Standing.War when State.NextTheft == 0:
                Stolen(now);
                break;
            case Standing.War when State.NextWriting == 0:
                Wrote(now);
                break;
            case Standing.Truce when now >= State.NextTribute && Writes(now):
                Ask(now, rank);
                break;
        }
    }

    /// <summary>What the player tells the boss in person.</summary>
    /// <returns>Whether he was waiting for an answer.</returns>
    public bool Answer(int now, bool pays)
    {
        if (State.Standing != Standing.Invited || !IsWaiting(now)) return false;
        if (pays)
        {
            State.Standing = Standing.Truce;
            // The first one as soon as it is day.
            State.NextTribute = now;
        }
        else Fight(now, null);
        return true;
    }

    /// <summary>The last fight can begin.</summary>
    public bool DuelReady(int now) => State.Standing == Standing.Showdown && IsWaiting(now);

    /// <summary>The last fight is over.</summary>
    public void DuelOver(int now, bool won)
    {
        if (State.Standing != Standing.Showdown) return;
        if (won) State.Standing = Standing.Beaten;
        else
        {
            State.DuelFrom = now + GangRules.DuelAgainHours * 60;
            _output.Say("duel.lost", Array.Empty<object>(), false);
        }
    }

    /// <summary>The player no longer wants to pay.</summary>
    public void Break(int now)
    {
        if (State.Standing == Standing.Truce) Fight(now, "broken");
    }

    /// <summary>What is in the box now. Takes the tribute if it is all there.</summary>
    /// <returns>How many units to take away.</returns>
    public int Collect(int units)
    {
        if (State.Standing != Standing.Truce || State.Tribute is not { } tribute || units < tribute.Units) return 0;
        State.Tribute = null;
        _output.ClearReplies();
        _output.Say("paid", Array.Empty<object>(), false);
        return tribute.Units;
    }

    public bool AmbushReady(int now) => AtWar && now >= State.NextAmbush && GangPlan.IsNight(now);

    public void AmbushSprung(int now) => State.NextAmbush = now + _rules.AmbushDelay(State.Influence, _random.NextDouble());

    /// <summary>Something of the players' can disappear.</summary>
    public bool TheftReady(int now) => AtWar && State.NextTheft != 0 && now >= State.NextTheft && GangPlan.IsNight(now);

    public void Stolen(int now) => State.NextTheft = now + _rules.AmbushDelay(State.Influence, _random.NextDouble());

    /// <summary>One of them can go and write on a wall.</summary>
    public bool WritingReady(int now) => AtWar && State.NextWriting != 0 && now >= State.NextWriting && GangPlan.IsWritingTime(now);

    /// <summary>He is on his way: the next one comes a day or two later.</summary>
    public void Wrote(int now) => State.NextWriting = now + (int)((_rules.WritingLeastHours + (_rules.WritingMostHours - _rules.WritingLeastHours) * _random.NextDouble()) * 60);

    public void WriterStopped() => Lose(GangRules.WriterStopped);

    /// <param name="covered">Painted over, not only cleaned.</param>
    public void WritingGone(bool covered) => Lose(covered ? GangRules.WritingCovered : GangRules.WritingCleaned);

    /// <summary>One of the patrols walks the walls.</summary>
    public bool PatrolOut(int now, int patrol) => AtWar && now >= State.NextPatrol && now >= State.PatrolsBack.ElementAtOrDefault(patrol) && GangPlan.IsNight(now);

    public void PatrolOver(int now, int patrol, bool won)
    {
        while (State.PatrolsBack.Count <= patrol) State.PatrolsBack.Add(0);
        State.PatrolsBack[patrol] = now + (won ? GangRules.PatrolBeatenHours : GangRules.PatrolLostHours) * 60;
        if (won) Lose(GangRules.PatrolWon);
    }

    /// <summary>One of <see cref="GangPlan.Corners"/>, or null when their dealer is not at work.</summary>
    public int? DealerAt(int now) => AtWar && now >= State.DealerBack && GangPlan.IsNight(now) ? GangPlan.CornerOf(now) : null;

    public void DealerBeaten(int now)
    {
        State.DealerBack = now + GangRules.DealerAwayDays * GameClock.Day;
        Lose(GangRules.DealerBeaten);
    }

    public bool SaleReady(int now) => DealerAt(now) != null && now >= State.NextSale;

    public void SaleOver(int now, bool sold) => State.NextSale = now + (sold ? _random.Next(GangRules.SaleLeast, GangRules.SaleMost + 1) : GangRules.SaleAgain);

    /// <summary>Which client goes to their dealer, if any. The nearest ones first.</summary>
    public string? Tempt(IEnumerable<(string Id, double? Friendship)> clients)
    {
        foreach (var (id, friendship) in clients)
            if (_random.NextDouble() < GangRules.Tempted(friendship, State.Influence)) return id;
        return null;
    }

    private bool AtWar => State.Standing == Standing.War && State.Influence > 0;

    public void AmbushWon() => Lose(GangRules.AmbushWon);

    public void ClientWon() => Lose(GangRules.ClientWon);

    private void Lose(int ground)
    {
        if (State.Standing != Standing.War || State.Influence == 0) return;
        var before = State.Influence;
        State.Influence = Math.Max(0, before - ground);
        _output.Weaker(before, State.Influence);
    }

    private void Ask(int now, int rank)
    {
        var products = _products();
        if (products.Count == 0) return;
        var wanted = products[_random.Next(products.Count)];
        State.Tribute = new Tribute
        {
            ProductId = wanted.Id, ProductName = wanted.Name, Units = _rules.TributeUnits(rank),
            Due = (GameClock.DayOf(now) + GangRules.DaysToPay) * GameClock.Day + WritesUntil,
        };
        State.NextTribute = now + _rules.TributeDays * GameClock.Day;
        _output.Say("tribute", new object[] { State.Tribute.Units, wanted.Name, GangRules.DaysToPay }, true);
    }

    private void Fight(int now, string? message)
    {
        State.Standing = Standing.War;
        State.Tribute = null;
        State.NextAmbush = now + _rules.AmbushLeastHours * 60;
        State.NextPatrol = State.DealerBack = State.NextSale = now;
        State.PatrolsBack.Clear();
        Stolen(now);
        Wrote(now);
        _output.ClearReplies();
        if (message != null) _output.Say(message, Array.Empty<object>(), false);
    }

    private static bool Writes(int now) => now % GameClock.Day is >= WritesFrom and < WritesUntil;
}
