using GrossetoMod.Core.Clients;

namespace GrossetoMod.Core.Shops;

/// <param name="Surcharge">0.25 is 25% more than in Hyland Point.</param>
/// <param name="Nights">Nights with the same goods.</param>
/// <param name="ShutMinutes">How long a patrol keeps it shut.</param>
public sealed record MarketRules(double Surcharge, int Nights, int ShutMinutes)
{
    /// <summary>In whole dollars, as in all the shops of the game.</summary>
    public float Price(float normal) => MathF.Max(1f, MathF.Round((float)(normal * (1 + Surcharge)), MidpointRounding.AwayFromZero));
}

/// <summary>Something the market may have.</summary>
/// <param name="Rank">The rank of the player from which it turns up: 0 Street Rat, 5 Enforcer, 10 Kingpin.</param>
/// <param name="Always">Every time from that rank on, not one of the rarities drawn by lot.</param>
public sealed record MarketOffer(string Id, int Stock, int Rank = 0, bool Always = false);

public sealed class MarketGood
{
    public string Id { get; set; } = "";
    public int Stock { get; set; }
}

/// <summary>Part of the save.</summary>
public sealed class MarketState
{
    /// <summary>The night of the goods on the table, see <see cref="MarketDesk.NightOf"/>. Negative before the first.</summary>
    public int Since { get; set; } = -1;
    public List<MarketGood> Goods { get; set; } = new();
    /// <summary>Absolute minutes: a patrol was here.</summary>
    public int ShutUntil { get; set; }
    /// <summary>Absolute minutes: open out of hours, for tests.</summary>
    public int ForcedUntil { get; set; }
    /// <summary>Somebody has been there, or has been told.</summary>
    public bool Known { get; set; }
}

public enum MarketNewsKind { Restocked, Shut }

/// <summary>The black market: when it is open and what it has. Only the host runs it.</summary>
public sealed class MarketDesk
{
    /// <summary>Rarities on the table at the same time.</summary>
    public const int Rarities = 5;

    /// <summary>The ids are the game's. What the game itself locks behind a rank stays locked here too.</summary>
    public static readonly IReadOnlyList<MarketOffer> Offers = new MarketOffer[]
    {
        new("grossetomod:autopress", 1, Always: true),
        new("grossetomod:weedscraps", 40, Always: true),
        new("grossetomod:pillbase", 40, Always: true), new("grossetomod:pillbaselow", 40, Always: true), new("grossetomod:pillbasehigh", 20, Always: true),
        new("grossetomod:heroinbase", 10, 4, Always: true), new("grossetomod:heroinbaselow", 10, 4, Always: true), new("grossetomod:heroinbasehigh", 5, 4, Always: true),
        new("artworkbeachday", 1), new("antiquewalllamp", 2), new("metalsign", 2), new("fryingpan", 1), new("lightweightskateboard", 1), new("artworkmenace", 1),
        new("chateaulapeepee", 1, 1), new("oldmanjimmys", 1, 1), new("persianrug", 1, 1), new("garbagethrone", 1, 1), new("silverwatch", 1, 1),
        new("brutdugloop", 1, 2), new("offroadskateboard", 1, 2), new("artworklines", 1, 2), new("silverchain", 1, 2), new("artworkoffer", 1, 2),
        new("grandfatherclock", 1, 3), new("goldenskateboard", 1, 3), new("goldwatch", 1, 3), new("artworkrapscallion", 1, 3),
        new("jukebox", 1, 4), new("goldchain", 1, 4), new("artworkmillie", 1, 4),
        new("goldbar", 1, 5), new("goldentoilet", 1, 6),
    };

    private readonly MarketRules _rules;
    private readonly Random _random;
    private readonly Func<string, bool> _exists;

    /// <param name="exists">Whether an item can be sold in this game: an update or a module switched off may have taken it away.</param>
    public MarketDesk(MarketState state, MarketRules rules, Random random, Func<string, bool> exists)
    {
        State = state;
        _rules = rules;
        _random = random;
        _exists = exists;
    }

    public MarketState State { get; }

    /// <summary>The evening and the small hours after it are one night.</summary>
    public static int NightOf(int minute) => (minute + GameClock.Day / 2) / GameClock.Day;

    public static bool IsOpen(MarketState state, int minute) =>
        minute >= state.ShutUntil && (minute < state.ForcedUntil || TownShops.HoursOf(TownShops.Market).IsOpen(minute));

    /// <param name="rank">Of the player.</param>
    /// <param name="patrol">The police can see the table.</param>
    public MarketNewsKind? Update(int minute, int rank, bool patrol)
    {
        // The clock can only go back in a test: without this the market would stay shut for days.
        if (State.ShutUntil > minute + _rules.ShutMinutes) State.ShutUntil = 0;
        var night = NightOf(minute);
        if (State.Since < 0 || State.Goods.Count == 0 || night >= State.Since + _rules.Nights || night < State.Since - 1)
        {
            State.Since = night;
            State.Goods = Draw(rank);
            return MarketNewsKind.Restocked;
        }
        if (!patrol || !IsOpen(State, minute)) return null;
        State.ShutUntil = minute + _rules.ShutMinutes;
        return MarketNewsKind.Shut;
    }

    /// <summary>For tests: open for some hours, whatever the time and the police.</summary>
    public void Force(int minute, int minutes)
    {
        State.ShutUntil = 0;
        State.ForcedUntil = minute + minutes;
    }

    private List<MarketGood> Draw(int rank)
    {
        var last = State.Goods.Select(g => g.Id).ToHashSet();
        var possible = Offers.Where(o => _exists(o.Id)).ToList();
        // What was there last time comes back only if there is nothing else.
        var rare = possible.Where(o => !o.Always && o.Rank <= rank).OrderBy(o => last.Contains(o.Id)).ThenBy(_ => _random.Next()).Take(Rarities);
        return possible.Where(o => o.Always && o.Rank <= rank).Concat(rare).Select(o => new MarketGood { Id = o.Id, Stock = o.Stock }).ToList();
    }
}
