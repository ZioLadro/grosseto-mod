namespace GrossetoMod.Core.Clients;

public enum VisitStage { Offered, ChoosingPlace, Scheduled, Waiting }

/// <summary>Saved with the game: only add members, and raise ClientsState.Version if a meaning changes.</summary>
public sealed class Visit
{
    public string ClientId { get; set; } = "";
    public VisitStage Stage { get; set; }
    public string ProductId { get; set; } = "";
    public string ProductName { get; set; } = "";
    public int Quantity { get; set; }
    public int MinQuality { get; set; }
    public int Price { get; set; }
    public double MarketValue { get; set; }
    /// <summary>The time agreed with the player.</summary>
    public int ArrivalMinute { get; set; }
    /// <summary>When the client really turns up.</summary>
    public int ActualArrivalMinute { get; set; }
    /// <summary>End of the answer time first, end of the wait at the door later.</summary>
    public int DeadlineMinute { get; set; }
    public string PlaceCode { get; set; } = "";
    /// <summary>The client will not talk about the price any more.</summary>
    public bool PriceDiscussed { get; set; }
    public int PriceRounds { get; set; }
    public bool TimeDiscussed { get; set; }
}

/// <summary>Everything the clients module saves.</summary>
public sealed class ClientsState
{
    /// <summary>1: the clients were not customers of the game.</summary>
    public const int Current = 2;

    public int Version { get; set; } = Current;
    public int LastMinute { get; set; }
    public int CountedDay { get; set; }
    public int RequestsThatDay { get; set; }
    public Dictionary<string, int> NextRequest { get; set; } = new();
    public List<Visit> Visits { get; set; } = new();
    /// <summary>Visits agreed for each day, finished ones included.</summary>
    public Dictionary<int, int> VisitsOn { get; set; } = new();
    /// <summary>Clients who have been good enough friends to come home, see <see cref="Clients.HomeVisits"/>.</summary>
    public List<string> HomeVisits { get; set; } = new();
    public List<string> VisitsSuspended { get; set; } = new();
    /// <summary>Clients who have told the player who they are. For ever, whatever happens to the relation.</summary>
    public List<string> Saved { get; set; } = new();
}

public sealed record ProductOption(string Id, string Name, string Drug, double MarketValue, bool IsHash = false);

public sealed record Place(string Code, string Name);

/// <summary>A reply button. Text is used as it is when there is no key.</summary>
public sealed record Choice(string Label, string TextKey, string Text = "");

public interface IVisitOutput
{
    /// <param name="textKey">Looked up as "clientId.textKey".</param>
    void Say(string clientId, string textKey, object[] args, IReadOnlyList<Choice> choices);

    /// <summary>The buttons on the phone no longer apply.</summary>
    void ClearChoices(string clientId);

    void AddRelation(string clientId, double change);
}

/// <summary>What the clients can see of the game right now.</summary>
public sealed record Surroundings(int Minute, IReadOnlyList<ProductOption> Products, IReadOnlyList<Place> Places);

/// <summary>
/// Requests, bargaining and appointments. It knows nothing about walking or screens:
/// the caller reports arrivals and deals, and shows what comes out of <see cref="IVisitOutput"/>.
/// </summary>
public sealed class VisitDesk
{
    public const string Accept = "accept";
    public const string Reject = "reject";
    public const string HigherPrice = "price";
    public const string LaterTime = "later";
    public const string PlacePrefix = "place:";

    private const int AnswerMinutes = 240;
    /// <summary>Walking to the door takes about this long.</summary>
    private const int WalkMinutes = 45;
    private const double AskedIncrease = 1.1;

    private readonly Dictionary<string, ClientProfile> _profiles;
    private readonly ClientsState _state;
    private readonly IVisitOutput _output;
    private readonly int _maxActive;
    private readonly int _maxPerDay;
    private readonly int _maxVisits;
    private readonly Func<int, int> _random;

    /// <param name="randomBelow">Returns 0..n-1.</param>
    public VisitDesk(IEnumerable<ClientProfile> profiles, ClientsState state, IVisitOutput output,
        int maxActive, int maxPerDay, int maxVisits, Func<int, int> randomBelow)
    {
        _profiles = profiles.ToDictionary(p => p.Id);
        _state = state;
        _output = output;
        _maxActive = maxActive;
        _maxPerDay = maxPerDay;
        _maxVisits = maxVisits;
        _random = randomBelow;
    }

    /// <summary>Goods handed over at the door: client, units.</summary>
    public Action<string, int> UnitsSold { get; set; } = (_, _) => { };

    /// <summary>Clients who cannot lose patience right now, because a sale is going on.</summary>
    public Func<string, bool> Busy { get; set; } = _ => false;

    /// <summary>Offered every new request before it is written. True takes it over: the client stays silent.</summary>
    public Func<Visit, int, bool> Divert { get; set; } = (_, _) => false;

    public HashTaste Taste { get; set; } = HashTaste.None;

    /// <summary>Appointments of the game itself that are still open: they share the limits.</summary>
    public Func<int> OpenAppointments { get; set; } = () => 0;

    /// <summary>The clients have asked for enough: nobody writes for now.</summary>
    public bool Full => _state.Visits.Count + OpenAppointments() >= _maxActive || _state.RequestsThatDay >= _maxPerDay;

    /// <summary>A client has asked for an appointment of the game.</summary>
    public void AppointmentOffered() => _state.RequestsThatDay++;

    public Visit? VisitOf(string clientId) => _state.Visits.Find(v => v.ClientId == clientId);

    /// <param name="relation">0 (hates the player) to 1 (best friend), or null for a client who is not in this save.</param>
    public void Tick(Surroundings now, Func<string, double?> relation)
    {
        _state.LastMinute = now.Minute;
        foreach (var visit in _state.Visits.ToList())
        {
            // The place may be gone since: a property out of reach with the map module off.
            if (visit.Stage is VisitStage.Scheduled or VisitStage.Waiting && now.Places.All(p => p.Code != visit.PlaceCode)) End(visit, "cancelled");
            else if (!Busy(visit.ClientId)) ExpireIfLate(visit, now);
        }

        if (_state.CountedDay != GameClock.DayOf(now.Minute))
        {
            _state.CountedDay = GameClock.DayOf(now.Minute);
            _state.RequestsThatDay = 0;
            foreach (var day in _state.VisitsOn.Keys.Where(d => d < _state.CountedDay).ToList()) _state.VisitsOn.Remove(day);
        }
        // Whoever has been waiting longest goes first, or the limits would always favour the same clients.
        foreach (var profile in _profiles.Values.OrderBy(p => _state.NextRequest.GetValueOrDefault(p.Id, int.MaxValue)).ToList())
        {
            if (VisitOf(profile.Id) != null || relation(profile.Id) is not { } liking) continue;
            if (!_state.NextRequest.TryGetValue(profile.Id, out var due))
            {
                // The first client comes soon, the others turn up over the following days.
                _state.NextRequest[profile.Id] = now.Minute + 60 + _random(_state.NextRequest.Count == 0 ? 120 : 3 * GameClock.Day);
                continue;
            }
            if (now.Minute < due) continue;
            var time = now.Minute % GameClock.Day;
            if (time < 9 * 60 || time > 19 * 60) continue;
            if (Full) continue;
            var arrival = GameClock.NextVisitTime(now.Minute + 120 + _random(180));
            if (_state.VisitsOn.GetValueOrDefault(GameClock.DayOf(arrival)) >= _maxVisits) continue;
            if (Draft(profile, now, arrival) is not { } visit) continue;
            if (!Divert(visit, now.Minute)) Request(visit, now.Minute);
            _state.RequestsThatDay++;
            ScheduleNext(profile, now.Minute, liking, 1);
        }
    }

    /// <summary>Debug: a request at once, for a visit within the hour. False if nothing can be asked for.</summary>
    public bool Force(string clientId, Surroundings now) =>
        VisitOf(clientId) == null && DraftNow(clientId, now) is { } visit && Request(visit, now.Minute);

    /// <summary>Debug: what the client would ask for, for a visit within the hour. Nothing is written.</summary>
    public Visit? DraftNow(string clientId, Surroundings now) => Draft(_profiles[clientId], now, now.Minute + 60);

    /// <summary>A visit agreed elsewhere. False if the client is already busy with another one.</summary>
    public bool Book(Visit visit, Place place)
    {
        if (VisitOf(visit.ClientId) != null) return false;
        visit.Stage = VisitStage.Scheduled;
        visit.PlaceCode = place.Code;
        _state.Visits.Add(visit);
        Count(visit);
        return true;
    }

    /// <summary>Debug: the client leaves home now.</summary>
    public bool Hurry(string clientId, int minute)
    {
        var visit = VisitOf(clientId);
        if (visit is not { Stage: VisitStage.Scheduled }) return false;
        visit.ArrivalMinute = visit.ActualArrivalMinute = minute;
        return true;
    }

    /// <summary>The player pressed a reply button. Buttons that no longer apply do nothing.</summary>
    public void Choose(string clientId, string label, Surroundings now)
    {
        var visit = VisitOf(clientId);
        if (visit == null) return;
        if (visit.Stage == VisitStage.Offered)
        {
            switch (label)
            {
                case Accept: AcceptOffer(visit, now); break;
                case Reject:
                    _output.AddRelation(clientId, -0.05);
                    End(visit, "rejected");
                    break;
                case HigherPrice when !visit.PriceDiscussed: AskHigherPrice(visit); break;
                case LaterTime when !visit.TimeDiscussed: AskLaterTime(visit); break;
            }
        }
        else if (visit.Stage == VisitStage.ChoosingPlace && label.StartsWith(PlacePrefix))
        {
            var code = label[PlacePrefix.Length..];
            var place = now.Places.FirstOrDefault(p => p.Code == code);
            if (place != null) Schedule(visit, place, now.Minute);
            else AskPlace(visit, now);
        }
    }

    /// <summary>The client is at the door.</summary>
    public void Arrived(string clientId, int minute)
    {
        var visit = VisitOf(clientId);
        if (visit is not { Stage: VisitStage.Scheduled }) return;
        visit.Stage = VisitStage.Waiting;
        visit.DeadlineMinute = minute + _profiles[clientId].PatienceMinutes;
        _output.Say(clientId, "door", new object[] { GameClock.Format(visit.DeadlineMinute) }, Array.Empty<Choice>());
    }

    /// <param name="quality">The lowest quality handed over.</param>
    public void Sold(string clientId, int quality)
    {
        var visit = VisitOf(clientId);
        if (visit is not { Stage: VisitStage.Waiting }) return;
        UnitsSold(clientId, visit.Quantity);
        _output.AddRelation(clientId, quality > visit.MinQuality ? 0.25 : 0.15);
        End(visit, "sold");
    }

    /// <summary>The player refused at the door.</summary>
    public void SentAway(string clientId)
    {
        var visit = VisitOf(clientId);
        if (visit is not { Stage: VisitStage.Waiting }) return;
        Offend(visit, 0.3, "sentAway");
    }

    /// <summary>The visit cannot go on and it is nobody's fault, or the client was hurt.</summary>
    public void Cancel(string clientId)
    {
        var visit = VisitOf(clientId);
        if (visit != null) End(visit, "cancelled");
    }

    private Visit? Draft(ClientProfile profile, Surroundings now, int arrival)
    {
        if (now.Places.Count == 0) return null;
        var product = PickProduct(profile, now.Products);
        if (product == null) return null;

        var weekly = profile.WeeklyBudgetMin + _random(profile.WeeklyBudgetMax - profile.WeeklyBudgetMin + 1);
        // The bonus is in the value from here on, never added again.
        var value = Taste.Value(product.MarketValue, product.IsHash);
        var unit = value * profile.PriceFactor;
        var quantity = Math.Clamp((int)(weekly / (double)profile.VisitsPerWeek / unit), 1, 20);
        return new Visit
        {
            ClientId = profile.Id,
            Stage = VisitStage.Offered,
            ProductId = product.Id,
            ProductName = product.Name,
            Quantity = quantity,
            MinQuality = profile.MinQuality,
            MarketValue = value * quantity,
            Price = Math.Max(1, (int)Math.Round(unit * quantity)),
            ArrivalMinute = arrival,
            // No answer is an answer once the time has come.
            DeadlineMinute = Math.Min(now.Minute + AnswerMinutes, arrival),
        };
    }

    private bool Request(Visit visit, int minute)
    {
        _state.Visits.Add(visit);
        Offer(visit, "offer" + (1 + _random(3)), minute);
        return true;
    }

    private ProductOption? PickProduct(ClientProfile profile, IReadOnlyList<ProductOption> products)
    {
        const int precision = 1000;
        var usable = products.Where(p => p.MarketValue > 0).ToList();
        if (usable.Any(p => p.IsHash) && usable.Any(p => !p.IsHash) && Taste.Choose(true, true, _random(precision) / (double)precision) is { } hash)
        {
            usable.RemoveAll(p => p.IsHash != hash);
            if (hash) return usable[_random(usable.Count)];
        }
        foreach (var drug in profile.Drugs)
        {
            var liked = usable.Where(p => p.Drug == drug).ToList();
            if (liked.Count > 0) return liked[_random(liked.Count)];
        }
        return usable.Count == 0 ? null : usable[_random(usable.Count)];
    }

    private void Offer(Visit visit, string textKey, int minute)
    {
        var tomorrow = GameClock.DayOf(visit.ArrivalMinute) > GameClock.DayOf(minute);
        var choices = new List<Choice> { new(Accept, "reply.accept") };
        if (!visit.PriceDiscussed) choices.Add(new Choice(HigherPrice, "reply.price"));
        if (!visit.TimeDiscussed) choices.Add(new Choice(LaterTime, "reply.later"));
        choices.Add(new Choice(Reject, "reply.reject"));
        _output.Say(visit.ClientId, textKey + (tomorrow ? ".tomorrow" : ".today"),
            new object[] { visit.Quantity, visit.ProductName, visit.Price, GameClock.Format(visit.ArrivalMinute) }, choices);
    }

    private void AskHigherPrice(Visit visit)
    {
        var profile = _profiles[visit.ClientId];
        var asked = (int)Math.Ceiling(visit.Price * AskedIncrease);
        var agreed = asked <= visit.MarketValue * profile.MaxPriceFactor;
        if (agreed) visit.Price = asked;
        visit.PriceRounds++;
        visit.PriceDiscussed = !agreed || visit.PriceRounds >= profile.PriceRounds;
        // "priceYes", then "priceYes2" and so on for those who go on haggling.
        var yes = visit.PriceRounds > 1 ? $"priceYes{visit.PriceRounds}" : "priceYes";
        Offer(visit, agreed ? yes : "priceNo", _state.LastMinute);
    }

    private void AskLaterTime(Visit visit)
    {
        visit.TimeDiscussed = true;
        visit.ArrivalMinute = GameClock.NextVisitTime(visit.ArrivalMinute + 180);
        Offer(visit, "laterYes", _state.LastMinute);
    }

    private void AcceptOffer(Visit visit, Surroundings now)
    {
        if (now.Places.Count == 0) End(visit, "cancelled");
        else if (now.Places.Count == 1) Schedule(visit, now.Places[0], now.Minute);
        else AskPlace(visit, now);
    }

    private void AskPlace(Visit visit, Surroundings now)
    {
        visit.Stage = VisitStage.ChoosingPlace;
        _output.Say(visit.ClientId, "where", Array.Empty<object>(),
            now.Places.Select(p => new Choice(PlacePrefix + p.Code, "", p.Name)).ToList());
    }

    private void Schedule(Visit visit, Place place, int minute)
    {
        visit.Stage = VisitStage.Scheduled;
        visit.PlaceCode = place.Code;
        visit.ArrivalMinute = Math.Max(visit.ArrivalMinute, minute + WalkMinutes);
        Count(visit);
        var late = _random(100) >= _profiles[visit.ClientId].PunctualityPercent;
        visit.ActualArrivalMinute = visit.ArrivalMinute + (late ? 15 + _random(45) : 0);
        _output.Say(visit.ClientId, "confirmed", new object[] { GameClock.Format(visit.ArrivalMinute), place.Name }, Array.Empty<Choice>());
    }

    private void Count(Visit visit)
    {
        var day = GameClock.DayOf(visit.ArrivalMinute);
        _state.VisitsOn[day] = _state.VisitsOn.GetValueOrDefault(day) + 1;
    }

    private void ExpireIfLate(Visit visit, Surroundings now)
    {
        switch (visit.Stage)
        {
            case VisitStage.Offered or VisitStage.ChoosingPlace when now.Minute >= visit.DeadlineMinute:
                _output.ClearChoices(visit.ClientId);
                End(visit, "noAnswer");
                break;
            case VisitStage.Waiting when now.Minute >= visit.DeadlineMinute:
            // The time jumped past the whole visit, usually because the player slept. A slow walk is not the player's fault.
            case VisitStage.Scheduled when now.Minute > visit.ActualArrivalMinute + 2 * WalkMinutes + _profiles[visit.ClientId].PatienceMinutes:
                Offend(visit, 0.5, "stoodUp");
                break;
        }
    }

    private void Offend(Visit visit, double relationLoss, string textKey)
    {
        _output.AddRelation(visit.ClientId, -relationLoss);
        // An offended client takes about twice as long to write again.
        ScheduleNext(_profiles[visit.ClientId], _state.LastMinute, 0.5, 2);
        End(visit, textKey);
    }

    private void End(Visit visit, string textKey)
    {
        _state.Visits.Remove(visit);
        _output.Say(visit.ClientId, textKey, Array.Empty<object>(), Array.Empty<Choice>());
    }

    private void ScheduleNext(ClientProfile profile, int minute, double relation, int factor)
    {
        var average = 7 * GameClock.Day / profile.VisitsPerWeek;
        var mood = 1.4 - 0.8 * Math.Clamp(relation, 0, 1);
        _state.NextRequest[profile.Id] = minute + (int)(average * mood * factor * (75 + _random(51)) / 100);
    }
}
