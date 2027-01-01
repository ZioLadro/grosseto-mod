using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Sting;

/// <summary>
/// Weeks played by a machine that says yes to everybody and always has the goods. The clients order as the game makes
/// them: on their days, from their hour on, one offer at least 600 minutes after the last.
/// </summary>
public sealed class PlayedTown
{
    private sealed record Deal(string Client, string? Place, int From, int Price);

    private readonly List<ClientProfile> _profiles = ClientProfile.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "clients.json")));
    private readonly Dictionary<string, int> _last = new();
    private readonly List<Deal> _deals = new();
    private readonly Random _random;
    private readonly ClientDesk _desk;
    private readonly Place[] _places;
    private readonly double _relation;

    public ClientsState State { get; } = new();
    public StingState Trouble { get; } = new();
    public StingDesk Sting { get; }
    public int MostOpen { get; private set; }
    public int MostPerDay { get; private set; }
    public Dictionary<string, (int Town, int Home, int Money)> Sold { get; } = new();

    /// <summary>Called for each client at a door. False: the player lets them wait.</summary>
    public Func<string, int, int, bool> Serve { get; set; } = (_, _, _) => true;

    public PlayedTown(int seed, double relation, params Place[] places)
    {
        _random = new Random(seed);
        _relation = relation;
        _places = places;
        _desk = new ClientDesk(State, 3, 8, 2, _random.Next);
        Sting = new StingDesk(Trouble, 4);
        foreach (var p in _profiles)
        {
            State.HomeVisits.Add(p.Id);
            Sold[p.Id] = default;
            _last[p.Id] = -GameClock.Day;
        }
    }

    public void Step(int minute)
    {
        Sting.Tick(minute);
        foreach (var deal in _deals.Where(d => minute >= d.From).ToList())
        {
            if (deal.Place != null && !Serve(deal.Place, minute, deal.From + 360)) continue;
            _deals.Remove(deal);
            var (town, home, money) = Sold[deal.Client];
            Sold[deal.Client] = (town + (deal.Place == null ? 1 : 0), home + (deal.Place == null ? 0 : 1), money + deal.Price);
        }
        int Since(ClientProfile p) => (minute - GameClock.Absolute(GameClock.DayOf(minute), p.OrderTime) + GameClock.Day) % GameClock.Day;
        foreach (var p in _profiles.Where(p => Since(p) <= 120).OrderBy(_ => _random.Next()).ToList())
        {
            var days = OrderDays(p);
            if (!days.Contains(GameClock.DayOf(minute) % 7) || minute - _last[p.Id] < Math.Max(700, _desk.Rest(_profiles.Count)) || _deals.Any(d => d.Client == p.Id)) continue;
            if (_desk.Full(minute, _deals.Count)) continue;
            _last[p.Id] = minute;
            _desk.Asked(minute);
            MostPerDay = Math.Max(MostPerDay, State.RequestsThatDay);
            var price = (int)((p.WeeklyBudgetMin + (p.BudgetOfAFriend - p.WeeklyBudgetMin) * _relation) / days.Count);
            var place = _desk.Home(p, minute, _places.Where(h => _deals.All(d => d.Place != h.Code)).ToList());
            _deals.Add(new Deal(p.Id, place?.Code, GameClock.NextWindow(minute), price));
            MostOpen = Math.Max(MostOpen, _deals.Count);
        }
    }

    /// <summary>As the game counts them.</summary>
    private List<int> OrderDays(ClientProfile p)
    {
        var orders = (int)Math.Round(p.OrdersPerWeekMin + (p.OrdersOfAFriend - p.OrdersPerWeekMin) * _relation);
        var every = Math.Max(1, (int)Math.Round(7.0 / orders));
        return Enumerable.Range(0, 7).Where(d => d % every == 0).ToList();
    }
}
