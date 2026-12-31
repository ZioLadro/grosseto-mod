namespace GrossetoMod.Core.Clients;

/// <summary>Everything the clients module saves: only add members, and raise <see cref="Current"/> if a meaning changes.</summary>
public sealed class ClientsState
{
    /// <summary>1: the clients were not customers of the game. 2: the visits home were not appointments of the game.</summary>
    public const int Current = 3;

    public int Version { get; set; } = Current;
    public int CountedDay { get; set; }
    public int RequestsThatDay { get; set; }
    public int VisitsThatDay { get; set; }
    /// <summary>Clients who have been good enough friends to come home, see <see cref="Clients.HomeVisits"/>.</summary>
    public List<string> HomeVisits { get; set; } = new();
    public List<string> VisitsSuspended { get; set; } = new();
    /// <summary>Clients who have told the player who they are. For ever, whatever happens to the relation.</summary>
    public List<string> Saved { get; set; } = new();
}

public sealed record Place(string Code, string Name);

/// <summary>A reply button. Text is used as it is when there is no key.</summary>
public sealed record Choice(string Label, string TextKey, string Text = "");

/// <summary>What the clients can see of the game right now.</summary>
public sealed record Surroundings(int Minute, IReadOnlyList<Place> Places);

/// <summary>What a client asks for from a number the player does not know. Saved with <see cref="Sting.StingState"/>.</summary>
public sealed class Order
{
    public string ClientId { get; set; } = "";
    public string ProductId { get; set; } = "";
    public string ProductName { get; set; } = "";
    public int Quantity { get; set; }
    public int MinQuality { get; set; }
    public int Price { get; set; }
    public int ArrivalMinute { get; set; }
    /// <summary>End of the time to answer.</summary>
    public int DeadlineMinute { get; set; }
}

/// <summary>
/// The game makes the clients order, bargain, wait and pay. This decides how many may write, and which of their
/// appointments are at the player's door instead of in town.
/// </summary>
public sealed class ClientDesk
{
    private readonly ClientsState _state;
    private readonly int _maxOpen, _maxPerDay, _maxVisits;
    private readonly Func<int, int> _random;

    /// <param name="randomBelow">Returns 0..n-1.</param>
    public ClientDesk(ClientsState state, int maxOpen, int maxPerDay, int maxVisits, Func<int, int> randomBelow)
    {
        _state = state;
        _maxOpen = maxOpen;
        _maxPerDay = Math.Max(1, maxPerDay);
        _maxVisits = maxVisits;
        _random = randomBelow;
    }

    /// <summary>The clients have asked for enough: nobody writes for now.</summary>
    /// <param name="open">Requests and appointments still open.</param>
    public bool Full(int minute, int open)
    {
        Turn(minute);
        return open >= _maxOpen || _state.RequestsThatDay >= _maxPerDay;
    }

    /// <summary>
    /// How long a client waits before writing again, in minutes: with many friends everybody writes less often, or those who
    /// write early in the day would take all the room.
    /// </summary>
    public int Rest(int friends) => Math.Max(0, friends * GameClock.Day / _maxPerDay - 2 * 60);

    /// <summary>A client has written.</summary>
    public void Asked(int minute)
    {
        Turn(minute);
        _state.RequestsThatDay++;
    }

    /// <summary>Which of the player's places the client would rather come to, or null to meet in town.</summary>
    /// <param name="places">Those where nobody is expected yet.</param>
    public Place? Home(ClientProfile client, int minute, IReadOnlyList<Place> places)
    {
        Turn(minute);
        if (places.Count == 0 || _state.VisitsThatDay >= _maxVisits || !HomeVisits.Comes(_state, client.Id)
            || _random(100) >= client.HomePercent) return null;
        _state.VisitsThatDay++;
        return places[_random(places.Count)];
    }

    private void Turn(int minute)
    {
        if (_state.CountedDay == GameClock.DayOf(minute)) return;
        _state.CountedDay = GameClock.DayOf(minute);
        _state.RequestsThatDay = _state.VisitsThatDay = 0;
    }
}
