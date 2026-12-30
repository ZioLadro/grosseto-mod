using GrossetoMod.Core.Clients;

namespace GrossetoMod.Core.Gang;

/// <param name="Units">Sold in town before the gang takes notice.</param>
/// <param name="TributeLeast">Units asked of a beginner.</param>
/// <param name="TributeMost">Units asked at the highest rank.</param>
/// <param name="TributeDays">From one tribute to the next.</param>
/// <param name="AmbushLeastHours">Between two ambushes.</param>
/// <param name="AmbushMostHours">The same, when the gang is almost finished.</param>
public sealed record GangRules(int Units = 60, int TributeLeast = 10, int TributeMost = 40, int TributeDays = 7, int AmbushLeastHours = 12, int AmbushMostHours = 48)
{
    /// <summary>The game's own numbers, out of <see cref="GangState.Most"/>.</summary>
    public const int AmbushWon = 100, ClientWon = 75;

    /// <summary>Nights to go and meet the boss, and days to find the tribute.</summary>
    public const int MeetNights = 3, DaysToPay = 3;
    public const int TopRank = 10;

    /// <param name="rank">0 to <see cref="TopRank"/>.</param>
    public int TributeUnits(int rank)
    {
        var units = TributeLeast + (TributeMost - TributeLeast) * Math.Clamp(rank, 0, TopRank) / (double)TopRank;
        return Math.Max(5, (int)Math.Round(units / 5.0) * 5);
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
    public bool IsWaiting(int now) => State.Standing == Standing.Invited && now < State.MeetBy && GangPlan.IsMeetingTime(now);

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
            case Standing.Truce when now >= State.NextTribute && Writes(now):
                Ask(now, rank);
                break;
        }
    }

    /// <summary>What the player tells the boss in person.</summary>
    /// <returns>Whether he was waiting for an answer.</returns>
    public bool Answer(int now, bool pays)
    {
        if (!IsWaiting(now)) return false;
        if (pays)
        {
            State.Standing = Standing.Truce;
            // The first one as soon as it is day.
            State.NextTribute = now;
        }
        else Fight(now, null);
        return true;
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

    public bool AmbushReady(int now) => State.Standing == Standing.War && State.Influence > 0 && now >= State.NextAmbush;

    public void AmbushSprung(int now) => State.NextAmbush = now + _rules.AmbushDelay(State.Influence, _random.NextDouble());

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
        _output.ClearReplies();
        if (message != null) _output.Say(message, Array.Empty<object>(), false);
    }

    private static bool Writes(int now) => now % GameClock.Day is >= WritesFrom and < WritesUntil;
}
