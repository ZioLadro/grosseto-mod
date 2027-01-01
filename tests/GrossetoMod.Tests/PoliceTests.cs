using System.Numerics;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Police;
using GrossetoMod.Core.Shops;

public static class PoliceTests
{
    /// <summary>One for all the tests, which only look at it: it takes seconds to build.</summary>
    internal static readonly Lazy<MapMesh> Town = new(() => OldTown.Build(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "map.json"))));

    private static int At(int day, int hour, int minute = 0) => day * 1440 + hour * 60 + minute;

    private static Vector3 Place(string name) => Town.Value.Places.First(p => p.Name == name).At;

    public static void NightsAreWatchedMoreThanDays()
    {
        int Out(int from, int to) => Enumerable.Range(from, to - from).Sum(m => Enumerable.Range(0, PatrolPlan.Pairs).Count(p => PatrolPlan.Of(p, m) != null));
        // From five in the morning to eight in the evening, and the rest.
        double day = Out(At(5, 5), At(5, 20)) / 900.0, night = Out(At(5, 20), At(6, 5)) / 540.0;
        Check.True(day > 0.3 && night > day * 2, $"{day:0.00} pairs by day, {night:0.00} by night");
        Check.Equal(0, Out(At(5, 5), At(5, 9)));
    }

    public static void ANightHasOneBeatUntilDawn()
    {
        for (var day = 1; day < 12; day++)
        {
            var evening = PatrolPlan.Of(1, At(day, 21))!;
            foreach (var minute in new[] { At(day, 23, 59), At(day + 1, 0), At(day + 1, 4, 29) }) Check.Equal(evening.Name, PatrolPlan.Of(1, minute)?.Name);
            Check.Equal<Beat?>(null, PatrolPlan.Of(1, At(day + 1, 4, 30)));
        }
        Check.Equal<Beat?>(null, PatrolPlan.Of(PatrolPlan.Pairs, At(3, 22)));
    }

    public static void TheMarketIsPassedEveryThirdNight()
    {
        var market = Place("shop " + TownShops.Market);
        bool Passes(Beat beat)
        {
            var corners = beat.Places.Select(Place).ToList();
            return Enumerable.Range(0, corners.Count).Any(i =>
            {
                Vector3 a = corners[i], b = corners[(i + 1) % corners.Count];
                var t = Math.Clamp(Vector3.Dot(market - a, b - a) / (b - a).LengthSquared(), 0f, 1f);
                return Vector3.Distance(a + (b - a) * t, market) < 32f;
            });
        }
        var nights = Enumerable.Range(1, 9).Count(d => Enumerable.Range(0, PatrolPlan.Pairs).Any(p => Passes(PatrolPlan.Of(p, At(d, 23))!)));
        Check.Equal(9 / PatrolPlan.MarketNight, nights);
    }

    public static void TheCurfewHasMorePairsOnlyInItsHours()
    {
        for (var pair = 0; pair < PatrolPlan.Night.Count; pair++)
        {
            foreach (var hour in new[] { 5, 12, 20 }) Check.Equal<Beat?>(null, PatrolPlan.AtNight(pair, At(3, hour)));
            foreach (var hour in new[] { 21, 0, 4 }) Check.Equal(PatrolPlan.Night[pair].Name, PatrolPlan.AtNight(pair, At(3, hour))?.Name);
        }
        Check.Equal<Beat?>(null, PatrolPlan.AtNight(PatrolPlan.Night.Count, At(3, 23)));
        // The player must be able to count on the nights without a patrol at the market.
        var market = Place("shop " + TownShops.Market);
        foreach (var beat in PatrolPlan.Night)
            foreach (var name in beat.Places) Check.True(Vector3.Distance(Place(name), market) > 40f, $"{beat.Name}: {name} is at the market");
    }

    public static void EveryBeatUsesKnownPlaces()
    {
        foreach (var beat in PatrolPlan.Beats)
            foreach (var name in beat.Places) Check.True(Town.Value.Places.Any(p => p.Name == name), $"{beat.Name}: unknown place '{name}'");
    }

    public static void TheStationIsByPortaNuovaWithAFreeWayOut()
    {
        var station = Town.Value.Station ?? throw new Exception("no station");
        Check.True(Vector3.Distance(station.Door.At, Place("Porta Nuova")) < 20f, "far from the gate");
        Check.Equal(2, Town.Value.Props.Count(p => p.Kind == Prop.PoliceCar && Vector3.Distance(p.At, station.Door.At) < 12f));
        // Nobody else's home, nothing on the way out.
        Check.True(Town.Value.Doors.All(d => Vector3.Distance(d.At, station.Door.At) > 6f), "somebody lives in the station");
        for (var z = 0.5f; z < 9f; z += 0.5f)
        {
            var at = station.Door.At + station.Door.Out * z;
            Check.True(Town.Value.Props.All(p => Vector3.Distance(p.At, at) > 2.6f), $"something in the way after {z} m");
        }
    }
}
