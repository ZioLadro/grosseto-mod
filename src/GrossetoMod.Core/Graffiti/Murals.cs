using GrossetoMod.Core.Clients;

namespace GrossetoMod.Core.Graffiti;

/// <param name="LeastDays">From the end of one order to the next.</param>
/// <param name="PayLeast">Dollars for a beginner.</param>
/// <param name="PayMost">The same at the highest rank.</param>
public sealed record MuralRules(int LeastDays = 2, int MostDays = 4, int PayLeast = 150, int PayMost = 600)
{
    /// <summary>To say yes or no, and to paint.</summary>
    public const int AnswerMinutes = 6 * 60, PaintMinutes = 2 * GameClock.Day;

    /// <summary>How much of the wall must be painted, and how much of the paint must be of the colour asked for. Out of 100.</summary>
    public const int Surface = 25, OfColor = 50;

    /// <summary>The game's own, from Street Rat to Kingpin.</summary>
    public const int HighestRank = 10;

    public int Pay(int rank) => (PayLeast + (PayMost - PayLeast) * Math.Clamp(rank, 0, HighestRank) / HighestRank + 5) / 10 * 10;
}

/// <summary>A drawing that somebody has asked for.</summary>
public sealed class MuralOrder
{
    /// <summary>A client, or a shopkeeper: see <see cref="MuralDesk.Clerk"/>.</summary>
    public string From { get; set; } = "";
    /// <summary>One of <see cref="PaintWalls.All"/>, by key.</summary>
    public string Wall { get; set; } = "";
    /// <summary>As the game numbers them, from 1 to 8.</summary>
    public int Color { get; set; }
    public int Pay { get; set; }
    /// <summary>For the answer, then for the drawing. Absolute game minute.</summary>
    public int By { get; set; }
    public bool Accepted { get; set; }
}

/// <summary>Everything saved about the orders: only add members.</summary>
public sealed class MuralState
{
    public int Version { get; set; } = 1;
    public MuralOrder? Order { get; set; }
    /// <summary>When somebody else can ask. 0 as long as nobody has ever painted.</summary>
    public int Next { get; set; }
    /// <summary>The last minute the module was at work.</summary>
    public int? Seen { get; set; }
}

public interface IMuralOutput
{
    /// <summary>A message from whoever placed the order.</summary>
    void Say(string from, string textKey, object[] args, bool canAnswer);
    void ClearAnswers(string from);
    void Pay(int dollars);
}

/// <summary>What is on a wall, in parts of 100.</summary>
/// <param name="Surface">Of the wall that is painted.</param>
/// <param name="OfColor">Of the paint that has one colour.</param>
public readonly record struct Coat(int Surface, int OfColor)
{
    /// <summary>Points: fine enough for the thinnest stroke.</summary>
    private const int Cell = 3;

    public bool IsEnough => Surface >= MuralRules.Surface && OfColor >= MuralRules.OfColor;

    public static Coat Of(IEnumerable<Line> lines, int width, int height, int color)
    {
        int across = width / Cell, up = height / Cell;
        var paint = new byte[across * up];
        foreach (var l in lines)
        {
            // The last stroke is the one that is seen.
            var half = l.Size / 2f;
            int left = Math.Max(0, (int)((Math.Min(l.X1, l.X2) - half) / Cell)), right = Math.Min(across - 1, (int)((Math.Max(l.X1, l.X2) + half) / Cell));
            int low = Math.Max(0, (int)((Math.Min(l.Y1, l.Y2) - half) / Cell)), high = Math.Min(up - 1, (int)((Math.Max(l.Y1, l.Y2) + half) / Cell));
            float dx = l.X2 - l.X1, dy = l.Y2 - l.Y1, square = dx * dx + dy * dy;
            for (var row = low; row <= high; row++)
                for (var column = left; column <= right; column++)
                {
                    float x = (column + 0.5f) * Cell - l.X1, y = (row + 0.5f) * Cell - l.Y1;
                    var along = square == 0f ? 0f : Math.Clamp((x * dx + y * dy) / square, 0f, 1f);
                    float offX = x - along * dx, offY = y - along * dy;
                    if (offX * offX + offY * offY <= half * half) paint[row * across + column] = (byte)l.Color;
                }
        }
        int all = paint.Count(p => p != 0), mine = paint.Count(p => p == color);
        return new Coat(all * 100 / paint.Length, all == 0 ? 0 : mine * 100 / all);
    }
}

/// <summary>Now and then somebody of the town asks for a drawing on a wall. One order at a time. Host only.</summary>
public sealed class MuralDesk
{
    /// <summary>In front of the shop, for the orders of the shopkeepers.</summary>
    public const string Clerk = "clerk:";
    public const int Colors = 8;

    private readonly MuralRules _rules;
    private readonly IMuralOutput _output;
    private readonly Random _random;

    public MuralState State { get; }

    public MuralDesk(MuralState state, MuralRules rules, IMuralOutput output, Random random) => (State, _rules, _output, _random) = (state, rules, output, random);

    /// <summary>The wall to paint, once the order is accepted: whoever paints there has permission.</summary>
    public PaintWall? Ordered => State.Order is { Accepted: true } order ? PaintWalls.All.FirstOrDefault(w => w.Key == order.Wall) : null;

    /// <summary>Whoever is waiting for a yes or a no: nobody should ask them anything else.</summary>
    public string? Waiting => State.Order is { Accepted: false } order ? order.From : null;

    /// <summary>While the module was off no time has gone by.</summary>
    public void Resume(int now)
    {
        if (State.Seen is { } seen && now > seen)
        {
            if (State.Next != 0) State.Next += now - seen;
            if (State.Order != null) State.Order.By += now - seen;
        }
        State.Seen = now;
    }

    /// <param name="known">Somebody has painted in the town: before that nobody would think of asking.</param>
    /// <param name="askers">Who can write now.</param>
    /// <param name="walls">Where one can paint, and the colours that are already the main one there.</param>
    /// <returns>Whether there is a new order.</returns>
    public bool Update(int now, int rank, bool known, Func<IReadOnlyList<string>> askers, Func<IReadOnlyList<(PaintWall Wall, int Color)>> walls)
    {
        State.Seen = now;
        if (State.Order is { } order)
        {
            if (now < order.By) return false;
            if (order.Accepted) _output.Say(order.From, "late", Array.Empty<object>(), false);
            else _output.ClearAnswers(order.From);
            Close(now);
            return false;
        }
        if (State.Next == 0)
        {
            if (known) Plan(now);
            return false;
        }
        if (now < State.Next || now % GameClock.Day is < 9 * 60 or >= 20 * 60) return false;
        var (who, where) = (askers(), walls());
        if (who.Count == 0 || where.Count == 0)
        {
            State.Next = now + 60;
            return false;
        }
        var (wall, there) = where[_random.Next(where.Count)];
        // Never the colour that is already there: a dot would be enough.
        var color = 1 + _random.Next(there == 0 ? Colors : Colors - 1);
        if (there != 0 && color >= there) color++;
        State.Order = order = new MuralOrder { From = who[_random.Next(who.Count)], Wall = wall.Key, Color = color, Pay = _rules.Pay(rank), By = now + MuralRules.AnswerMinutes };
        _output.Say(order.From, "ask", new object[] { wall.Street, new ColorName(color), order.Pay }, true);
        return true;
    }

    public bool Answer(string from, bool yes, int now)
    {
        if (State.Order is not { Accepted: false } order || order.From != from) return false;
        _output.ClearAnswers(from);
        if (yes)
        {
            order.Accepted = true;
            order.By = now + MuralRules.PaintMinutes;
            _output.Say(from, "yes.reply", new object[] { new ColorName(order.Color) }, false);
            return true;
        }
        _output.Say(from, "no.reply", Array.Empty<object>(), false);
        Close(now);
        return true;
    }

    /// <summary>Somebody has painted on the wall and has put the can away.</summary>
    /// <param name="tell">Say what is missing.</param>
    /// <returns>Whether the order is done.</returns>
    public bool Judge(Coat coat, int now, bool tell)
    {
        if (State.Order is not { Accepted: true } order) return false;
        if (!coat.IsEnough)
        {
            if (tell && coat.Surface < MuralRules.Surface) _output.Say(order.From, "more", new object[] { coat.Surface, MuralRules.Surface }, false);
            else if (tell) _output.Say(order.From, "color", new object[] { new ColorName(order.Color) }, false);
            return false;
        }
        _output.Pay(order.Pay);
        _output.Say(order.From, "done", new object[] { order.Pay }, false);
        Close(now);
        return true;
    }

    private void Close(int now)
    {
        State.Order = null;
        Plan(now);
    }

    private void Plan(int now) => State.Next = now + (int)((_rules.LeastDays + (_rules.MostDays - _rules.LeastDays) * _random.NextDouble()) * GameClock.Day);
}

/// <summary>To be written in the language of the player.</summary>
public readonly record struct ColorName(int Color)
{
    public string TextKey => "color." + Color;

    /// <summary>For the log.</summary>
    public override string ToString() => TextKey;
}
