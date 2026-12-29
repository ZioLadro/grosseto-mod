using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Map;

/// <summary>Whether Dude, who walks and starts late, still serves everybody the player entrusts to him.</summary>
public static class RoundsTests
{
    private const int Days = 280, Window = 360;
    /// <summary>The game lets a dealer have so many customers.</summary>
    private const int MostCustomers = 10;
    /// <summary>Measured in the game: 138 minutes between the two places furthest from each other.</summary>
    private const double LongestWalk = 138;
    /// <summary>For the talk and the exchange.</summary>
    private const int Handover = 5;

    private static readonly Lazy<MapMesh> Town = new(() => OldTown.Build(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "map.json"))));

    private static (int orders, int missed) Work(int late, int seed)
    {
        var rules = new Partnership(40, 5f, 2000, late);
        var map = Town.Value;
        var places = Meeting.All.Select(m => map.Places.First(p => p.Name == m.Place).At).ToList();
        var longest = places.Max(a => places.Max(b => (a - b).Length()));
        double Walk(System.Numerics.Vector3 a, System.Numerics.Vector3 b) => (a - b).Length() / longest * LongestWalk;
        // The hungriest of the town.
        var customers = ClientProfile.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "clients.json")))
            .Where(p => p.Id != Partnership.Who).OrderByDescending(p => p.OrdersPerWeekMax).Take(MostCustomers).ToList();
        var random = new Random(seed);
        var (orders, missed) = (0, 0);
        var where = places[0];
        double free = 0;
        for (var day = 0; day < Days; day++)
            // The four parts of the day. An order is for the one after next at the earliest, so all are known when it begins.
            foreach (var group in customers.Where(c => random.NextDouble() < c.OrdersPerWeekMax / 7.0).GroupBy(_ => random.Next(4)).OrderBy(g => g.Key))
            {
                double start = day * 1440 + group.Key * Window, end = start + Window;
                foreach (var _ in group)
                {
                    orders++;
                    free = Math.Max(free, start);
                    while (!rules.Leaves((int)(end - free), Window)) free++;
                    var to = places[random.Next(places.Count)];
                    var there = free + Walk(where, to);
                    if (there > end) { missed++; continue; }
                    (where, free) = (to, there + Handover);
                }
            }
        return (orders, missed);
    }

    public static void ALateDealerMissesAlmostNothing()
    {
        var (orders, missed) = Work(45, 5);
        var prompt = Work(0, 5);
        Console.WriteLine($"  {MostCustomers} customers: {orders / (Days / 7.0):0.0} orders a week, missed {100.0 * missed / orders:0.0}% ({100.0 * prompt.missed / prompt.orders:0.0}% if he were on time)");
        Check.True(missed <= orders * 0.03, $"{missed} of {orders} missed");
    }
}
