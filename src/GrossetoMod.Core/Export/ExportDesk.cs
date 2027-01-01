using GrossetoMod.Core.Clients;

namespace GrossetoMod.Core.Export;

/// <summary>What the desk needs to know of something on sale.</summary>
/// <param name="Value">Dollars for one unit, as the game values it: what the player asks does not count.</param>
public sealed record ExportGoods(string Id, string Name, float Value);

/// <param name="Rank">From which the port writes, 0 to <see cref="TopRank"/>.</param>
/// <param name="ValueLeast">What a load is worth for who has just been noticed.</param>
/// <param name="ValueMost">The same at the highest rank.</param>
/// <param name="SeizedPercent">How often the load never gets there.</param>
/// <param name="RestDays">At least, from the end of one load to the next request.</param>
public sealed record ExportRules(int Rank = 3, int ValueLeast = 4000, int ValueMost = 12000, int SeizedPercent = 10, int RestDays = 3)
{
    public const int TopRank = 10;
    public const int UnitsLeast = 40, UnitsMost = 200, Step = 10;

    /// <summary>Of the value, from the worst quality to the best. Clients pay all of it.</summary>
    private static readonly int[] Percents = { 70, 74, 78, 82, 85 };

    /// <summary>To say yes or no, and to fill the crate.</summary>
    public const int AnswerMinutes = 8 * 60, FillDays = 4;

    /// <summary>At sea.</summary>
    public const int DaysLeast = 2, DaysMost = 4;

    /// <summary>More, when the police have their eyes on the player: out of 100, with the attention at its highest.</summary>
    public const int SeizedMore = 15;

    /// <param name="quality">0 to 4, as the game numbers it.</param>
    public static int Percent(double quality)
    {
        var at = Math.Clamp(quality, 0, Percents.Length - 1);
        var low = Math.Min((int)at, Percents.Length - 2);
        return (int)Math.Round(Percents[low] + (Percents[low + 1] - Percents[low]) * (at - low));
    }

    public static int Pay(float value, int units, double quality) => (int)Math.Round(value * units * Percent(quality) / 1000.0) * 10;

    public int ValueAt(int rank) => ValueLeast + (ValueMost - ValueLeast) * Math.Clamp(rank - Rank, 0, TopRank) / Math.Max(1, TopRank - Rank);

    /// <summary>How many of them make a load. Null for what is too dear to be shipped by the crate.</summary>
    public int? Units(float value, int rank)
    {
        if (!(value > 0f)) return null;
        var units = (int)(ValueAt(rank) / value) / Step * Step;
        return units < UnitsLeast ? null : Math.Min(units, UnitsMost);
    }

    /// <param name="attention">Of the most watched place, 0 to 100.</param>
    public int Seized(double attention) => SeizedPercent <= 0 ? 0 : Math.Min(100, SeizedPercent + (int)(SeizedMore * Math.Clamp(attention, 0, 100) / 100));
}

/// <summary>What the port has asked for.</summary>
public sealed class ExportOrder
{
    public string ProductId { get; set; } = "";
    public string ProductName { get; set; } = "";
    /// <summary>Single doses, whatever the packaging.</summary>
    public int Units { get; set; }
    /// <summary>Dollars for one, when it was asked for.</summary>
    public float Value { get; set; }
    /// <summary>For the answer, then for the crate. Absolute game minute.</summary>
    public int By { get; set; }
    public bool Accepted { get; set; }
}

/// <summary>A load at sea.</summary>
public sealed class ExportLoad
{
    public string ProductName { get; set; } = "";
    public int Units { get; set; }
    public int Pay { get; set; }
    /// <summary>When something is heard of it. Absolute game minute.</summary>
    public int Back { get; set; }
    /// <summary>Settled when it leaves: loading the save again does not change it.</summary>
    public bool Seized { get; set; }
}

/// <summary>Everything saved about the port: only add members.</summary>
public sealed class ExportState
{
    public int Version { get; set; } = 1;
    public ExportOrder? Order { get; set; }
    public ExportLoad? Load { get; set; }
    /// <summary>Dollars still to be put in the crate: it was full, or open.</summary>
    public int Owed { get; set; }
    /// <summary>There is money in the crate that nobody has taken yet.</summary>
    public bool PaidThere { get; set; }
    /// <summary>When the port can ask. 0 as long as it does not know the player.</summary>
    public int Next { get; set; }
    /// <summary>Loads that got there.</summary>
    public int Done { get; set; }
    /// <summary>The last minute the module was at work: while it is off no time goes by.</summary>
    public int? Seen { get; set; }
}

public interface IExportOutput
{
    void Say(string textKey, object[] args, bool canAnswer);
    void ClearAnswers();

    /// <returns>False if the money cannot be put in the crate now: it is asked again.</returns>
    bool Leave(int dollars);
}

/// <summary>The sales abroad: one request at a time, a crate to fill, and the money days later. Host only.</summary>
public sealed class ExportDesk
{
    /// <summary>Nobody writes at night: the message would be lost in the sleep.</summary>
    private const int WritesFrom = 9 * 60, WritesUntil = 20 * 60;

    private readonly ExportRules _rules;
    private readonly IExportOutput _output;
    private readonly Random _random;
    private readonly Func<IReadOnlyList<ExportGoods>> _goods;

    public ExportDesk(ExportState state, ExportRules rules, IExportOutput output, Random random, Func<IReadOnlyList<ExportGoods>> goods) =>
        (State, _rules, _output, _random, _goods) = (state, rules, output, random, goods);

    public ExportState State { get; }

    /// <summary>What goes in the crate, once the request is accepted.</summary>
    public ExportOrder? Wanted => State.Order is { Accepted: true } order ? order : null;

    public void Resume(int now)
    {
        if (State.Seen is { } seen && now > seen)
        {
            if (State.Next != 0) State.Next += now - seen;
            if (State.Order != null) State.Order.By += now - seen;
            if (State.Load != null) State.Load.Back += now - seen;
        }
        State.Seen = now;
    }

    /// <param name="known">Somebody in the town already buys from the player: word gets to the port.</param>
    public void Update(int now, int rank, bool known)
    {
        State.Seen = now;
        if (State.Owed > 0 && _output.Leave(State.Owed)) (State.Owed, State.PaidThere) = (0, true);
        if (State.Load is { } load)
        {
            if (now >= load.Back) Arrive(load, now);
            return;
        }
        if (State.Order is { } order)
        {
            if (now < order.By) return;
            if (order.Accepted) _output.Say("late", new object[] { order.Units, order.ProductName }, false);
            else _output.ClearAnswers();
            State.Order = null;
            Plan(now);
            return;
        }
        if (State.Next == 0)
        {
            // The first time it does not take long.
            if (known && rank >= _rules.Rank) State.Next = now + 60 + _random.Next(GameClock.Day / 2);
            return;
        }
        if (now < State.Next || now % GameClock.Day is < WritesFrom or >= WritesUntil) return;
        // First the money: it takes up the crate.
        if (State.Owed > 0 || State.PaidThere)
        {
            State.Next = now + 60;
            return;
        }
        var fits = _goods().Select(g => (Goods: g, Units: _rules.Units(g.Value, rank))).Where(g => g.Units != null).ToList();
        if (fits.Count == 0)
        {
            State.Next = now + GameClock.Day;
            return;
        }
        var (what, units) = fits[_random.Next(fits.Count)];
        State.Order = new ExportOrder { ProductId = what.Id, ProductName = what.Name, Units = units!.Value, Value = what.Value, By = now + ExportRules.AnswerMinutes };
        _output.Say(State.Done == 0 ? "first" : "ask", new object[] { units.Value, what.Name, ExportRules.Pay(what.Value, units.Value, 0), ExportRules.Pay(what.Value, units.Value, 4), ExportRules.FillDays }, true);
    }

    /// <returns>False when it makes no sense any more.</returns>
    public bool Answer(bool yes, int now)
    {
        if (State.Order is not { Accepted: false } order) return false;
        _output.ClearAnswers();
        _output.Say(yes ? "yes.reply" : "no.reply", Array.Empty<object>(), false);
        if (yes) (order.Accepted, order.By) = (true, now + ExportRules.FillDays * GameClock.Day);
        else
        {
            State.Order = null;
            Plan(now);
        }
        return true;
    }

    /// <summary>The crate leaves as soon as it holds enough.</summary>
    /// <param name="inside">Units of the product in the crate.</param>
    /// <param name="quality">On average, 0 to 4.</param>
    /// <returns>How many to take. 0 if it does not leave.</returns>
    public int Ship(int inside, double quality, double attention, int now)
    {
        if (Wanted is not { } order || inside < order.Units) return 0;
        State.Load = new ExportLoad
        {
            ProductName = order.ProductName, Units = order.Units, Pay = ExportRules.Pay(order.Value, order.Units, quality),
            Back = now + _random.Next(ExportRules.DaysLeast * GameClock.Day, ExportRules.DaysMost * GameClock.Day + 1),
            Seized = _random.Next(100) < _rules.Seized(attention),
        };
        State.Order = null;
        _output.Say("left", new object[] { order.Units, order.ProductName, State.Load.Pay }, false);
        return order.Units;
    }

    private void Arrive(ExportLoad load, int now)
    {
        State.Load = null;
        if (load.Seized) _output.Say("seized", new object[] { load.Units, load.ProductName }, false);
        else
        {
            State.Done++;
            State.Owed += load.Pay;
            _output.Say("paid", new object[] { load.Pay }, false);
        }
        Plan(now);
    }

    private void Plan(int now) => State.Next = now + _rules.RestDays * GameClock.Day + _random.Next(2 * GameClock.Day);
}
