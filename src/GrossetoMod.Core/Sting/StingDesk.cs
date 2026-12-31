using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Police;

namespace GrossetoMod.Core.Sting;

/// <summary>A text to look up, with its arguments.</summary>
public sealed record Line(string Key, params object[] Args);

public interface IStingOutput
{
    /// <summary>A spare conversation passes to a new number: what is in it belongs to somebody else.</summary>
    void NewNumber(int line);

    /// <summary>One message from a spare conversation. Returns it as the player reads it.</summary>
    string Say(int line, IReadOnlyList<Line> lines, IReadOnlyList<Choice> choices);

    void ClearChoices(int line);

    /// <summary>After a report, never before: the player learns who it was.</summary>
    void Reported(string clientId, bool police);

    /// <summary>Adds an agreed visit. False if the client cannot come.</summary>
    bool Book(Order order, Place place);
}

/// <param name="Percent">How many messages out of a hundred come from the police.</param>
/// <param name="QuietDays">Without traps, from the first day with the mod.</param>
/// <param name="HonestPercent">How many come from the real client with another number.</param>
/// <param name="HonestDays">Between two of those from the same client.</param>
/// <param name="Friends">Clients who must be coming to the player's door before the police start.</param>
public sealed record StingRules(int Percent = 10, int QuietDays = 5, int DaysBetweenRaids = 4, int HonestPercent = 5, int HonestDays = 7, int Friends = 2);

/// <summary>
/// Messages from a number never seen before: sometimes the police, sometimes one of the clients for real.
/// Whoever has told the player their name always writes from the saved contact, so nobody can pretend to be them.
/// It only decides and remembers; the raid itself is carried out by the caller.
/// </summary>
public sealed class StingDesk
{
    public const string Accept = "accept";
    public const string PlacePrefix = "place:";
    public const string Verify = "verify";
    public const string Block = "block";
    public const string Ignore = "ignore";

    /// <summary>Spare conversations. The phone keeps this many old ones.</summary>
    public const int LineCount = 4;

    /// <summary>As long as the game leaves an offer open.</summary>
    private const int AnswerMinutes = 600;
    /// <summary>The police are never at the door the moment one says yes.</summary>
    private const int WalkMinutes = 45;
    /// <summary>A raid this late belongs to a time when the module was off.</summary>
    private const int ForgetMinutes = 2 * GameClock.Day;

    private readonly StingState _state;
    private readonly IStingOutput _output;
    private readonly StingRules _rules;
    private readonly Func<int, int> _random;

    /// <param name="randomBelow">Returns 0..n-1.</param>
    public StingDesk(StingState state, IStingOutput output, StingRules rules, Func<int, int> randomBelow)
    {
        _state = state;
        _output = output;
        _rules = rules with { Percent = Math.Clamp(rules.Percent, 0, 50), HonestPercent = Math.Clamp(rules.HonestPercent, 0, 50) };
        _random = randomBelow;
        while (_state.Lines.Count < LineCount) _state.Lines.Add(new SpareLine());
    }

    /// <summary>How many clients come to the player's door at present.</summary>
    public Func<int> Friends { get; set; } = () => 0;

    /// <summary>Whether the player has this client among the contacts.</summary>
    public Func<string, bool> IsSaved { get; set; } = _ => false;

    /// <summary>The clients' own numbers, which no other can have.</summary>
    public IReadOnlyCollection<string> TakenNumbers { get; set; } = Array.Empty<string>();

    public void Tick(int minute)
    {
        _state.FirstMinute ??= minute;
        if (_state.Contact is { } contact && minute >= contact.Order.DeadlineMinute) End();
        if (_state.Raid is { } raid && minute > raid.Minute + ForgetMinutes) _state.Raid = null;
    }

    /// <summary>A client is about to write. True if the message comes from a new number instead.</summary>
    public bool Divert(Order order, int minute)
    {
        if (_state.Contact != null || IsSaved(order.ClientId)) return false;
        var roll = _random(100);
        if (roll >= _rules.Percent + _rules.HonestPercent) return false;
        var police = roll < _rules.Percent;
        if (police ? !TrapAllowed(minute) : !NewNumberAllowed(order.ClientId, minute)) return false;
        Open(order, police, minute);
        return true;
    }

    /// <summary>Between two raids, if more than the rules say.</summary>
    public int LeastDays { get; set; }

    public bool TrapAllowed(int minute) =>
        _state.Raid == null
        && Friends() >= _rules.Friends
        && _state.FirstMinute is { } first && minute >= first + _rules.QuietDays * GameClock.Day
        && Rested(minute);

    /// <summary>Whether a raid without a message may be planned. Not while a trap is open: it could bring a second one.</summary>
    public bool RaidAllowed(int minute) => _state.Raid == null && _state.Contact is not { Police: true } && Rested(minute);

    private bool Rested(int minute) => _state.LastRaidMinute is not { } last || minute >= last + Math.Max(_rules.DaysBetweenRaids, LeastDays) * GameClock.Day;

    /// <summary>A raid nobody warned about: the place has been noticed.</summary>
    public void PlanRaid(Place place, int minute, IEnumerable<Cause> causes) =>
        _state.Raid = new Raid { PlaceCode = place.Code, PlaceName = place.Name, Minute = minute, Causes = causes.ToList() };

    private bool NewNumberAllowed(string clientId, int minute) =>
        !_state.NewNumbers.TryGetValue(clientId, out var last) || minute >= last + _rules.HonestDays * GameClock.Day;

    /// <summary>Debug: a police message now, whatever the calendar says.</summary>
    public bool ForceTrap(Order order, int minute)
    {
        if (_state.Contact != null || _state.Raid != null || IsSaved(order.ClientId)) return false;
        Open(order, true, minute);
        return true;
    }

    /// <summary>Debug: the planned raid, or one at this place, starts now.</summary>
    public void ForceRaid(Place place, int minute)
    {
        _state.Raid ??= new Raid { PlaceCode = place.Code, PlaceName = place.Name };
        _state.Raid.Minute = minute;
    }

    /// <summary>The player pressed a reply button. Buttons that no longer apply do nothing.</summary>
    public void Choose(string label, Surroundings now)
    {
        if (_state.Contact is not { } contact) return;
        if (contact.ChoosingPlace)
        {
            if (!label.StartsWith(PlacePrefix)) return;
            var code = label[PlacePrefix.Length..];
            if (now.Places.FirstOrDefault(p => p.Code == code) is { } place) Agree(contact, place, now.Minute);
            else AskPlace(contact, now);
            return;
        }
        switch (label)
        {
            case Accept when now.Places.Count == 1: Agree(contact, now.Places[0], now.Minute); break;
            case Accept when now.Places.Count > 1: AskPlace(contact, now); break;
            case Verify when !contact.Checked: Answer(contact); break;
            case Block:
                End();
                _output.Reported(contact.Order.ClientId, contact.Police);
                break;
            case Ignore: End(); break;
        }
    }

    public bool RaidDue(int minute) => _state.Raid is { } raid && minute >= raid.Minute;

    /// <summary>Call it in the same frame that removes the goods, so that no save can hold one without the other.</summary>
    public RaidReport RaidDone(int cash, IEnumerable<LostGoods> goods, int minute)
    {
        var raid = _state.Raid ?? throw new InvalidOperationException("no raid is going on");
        _state.Raid = null;
        _state.LastRaidMinute = minute;
        return _state.Report = new RaidReport
        {
            PlaceName = raid.PlaceName,
            Cash = cash,
            Goods = goods.GroupBy(g => g.Name).Select(g => new LostGoods { Name = g.Key, Units = g.Sum(x => x.Units) })
                .OrderByDescending(g => g.Units).ToList(),
            Clues = raid.Clues,
            Messages = raid.Messages,
            Causes = raid.Causes,
        };
    }

    public void CancelRaid() => _state.Raid = null;

    public void ReportRead() => _state.Report = null;

    private void Open(Order order, bool police, int minute)
    {
        order.DeadlineMinute = minute + AnswerMinutes;
        var contact = new Contact { Order = order, Police = police, Line = NewLine(minute) };
        contact.Clues = PickClues(contact);
        if (contact.Clues.Contains(Clue.Price)) order.Price = (int)Math.Round(order.Price * (police ? 1.7 : 1.4));
        if (contact.Clues.Contains(Clue.Quantity))
        {
            order.Quantity *= 4;
            order.Price *= 4;
        }
        _state.Contact = contact;
        if (!police) _state.NewNumbers[order.ClientId] = minute;
        _output.NewNumber(contact.Line);

        var ownStyle = !contact.Clues.Contains(Clue.Style);
        var lines = new List<Line>
        {
            new(ownStyle ? order.ClientId + ".newNumber" : "sting.new" + Pick3(), OldNumber(order)),
            new((ownStyle ? order.ClientId + ".offer" : "sting.order") + Pick3(), order.Quantity, order.ProductName, order.Price),
        };
        // The other clues show in the lines above.
        lines.AddRange(contact.Clues
            .Where(c => c is Clue.Questions or Clue.Bureaucratic or Clue.Hurry or Clue.WrongDetail)
            .Select(c => new Line($"sting.{c}{Pick3()}")));
        contact.Messages.Add(_output.Say(contact.Line, lines, Replies(contact)));
    }

    /// <summary>The conversation that has been quiet for longest, with digits nobody else has.</summary>
    private int NewLine(int minute)
    {
        var line = _state.Lines.OrderBy(l => l.Digits.Length > 0).ThenBy(l => l.LastUse).First();
        string digits;
        do digits = _random(1000).ToString("000");
        while (TakenNumbers.Contains(digits) || _state.Lines.Any(l => l.Digits == digits));
        line.Digits = digits;
        line.LastUse = minute;
        return _state.Lines.IndexOf(line);
    }

    private List<Clue> PickClues(Contact contact)
    {
        var pool = new List<Clue> { Clue.Questions, Clue.Bureaucratic, Clue.Hurry, _random(2) == 0 ? Clue.Price : Clue.Quantity };
        // Only somebody pretending to be the client can get these wrong.
        if (contact.Police) pool.AddRange(new[] { Clue.Style, Clue.WrongDetail });
        // An honest client never asks for more than usual: the goods must really be delivered.
        if (!contact.Police) pool.Remove(Clue.Quantity);
        var count = contact.Police ? 2 + _random(2) : _random(2);
        var clues = new List<Clue>();
        while (clues.Count < count)
        {
            var clue = pool[_random(pool.Count)];
            pool.Remove(clue);
            clues.Add(clue);
        }
        return clues;
    }

    private void Answer(Contact contact)
    {
        contact.Checked = true;
        // One answer in five proves nothing either way.
        Line line;
        if (_random(100) >= 80) line = new Line("sting.vague" + Pick3());
        else if (contact.Police)
        {
            line = new Line("sting.bad" + Pick3());
            contact.Clues.Add(Clue.Answer);
        }
        else line = new Line(contact.Order.ClientId + ".check");
        contact.Messages.Add(_output.Say(contact.Line, new[] { line }, Replies(contact)));
    }

    private void AskPlace(Contact contact, Surroundings now)
    {
        contact.ChoosingPlace = true;
        _output.Say(contact.Line, new[] { new Line("sting.where") },
            now.Places.Select(p => new Choice(PlacePrefix + p.Code, "", p.Name)).ToList());
    }

    private void Agree(Contact contact, Place place, int minute)
    {
        var order = contact.Order;
        order.ArrivalMinute = GameClock.NextWindow(minute);
        var agreed = contact.Police || _output.Book(order, place);
        if (contact.Police)
            _state.Raid = new Raid
            {
                PlaceCode = place.Code, PlaceName = place.Name, Minute = Math.Max(order.ArrivalMinute, minute + WalkMinutes),
                Clues = contact.Clues, Messages = contact.Messages,
            };
        _state.Contact = null;
        // The same words in both cases: nothing gives the police away.
        _output.Say(contact.Line, new[] { agreed ? new Line("sting.confirmed", GameClock.Format(order.ArrivalMinute), place.Name) : new Line("sting.cancelled") },
            Array.Empty<Choice>());
    }

    private void End()
    {
        if (_state.Contact is not { } contact) return;
        _state.Contact = null;
        _output.ClearChoices(contact.Line);
    }

    private static List<Choice> Replies(Contact contact)
    {
        var replies = new List<Choice> { new(Accept, "reply.accept") };
        if (!contact.Checked) replies.Add(new Choice(Verify, "reply.verify"));
        replies.Add(new Choice(Block, "reply.block"));
        replies.Add(new Choice(Ignore, "reply.ignore"));
        return replies;
    }

    /// <summary>The caller replaces it with the number the client usually writes from: no message says a name.</summary>
    private static string OldNumber(Order order) => "@" + order.ClientId;

    private int Pick3() => 1 + _random(3);
}
