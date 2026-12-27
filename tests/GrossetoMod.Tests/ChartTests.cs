using System.Numerics;
using GrossetoMod.Core.Map;

public static class ChartTests
{
    private static readonly Lazy<string> Json = new(() => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "map.json")));
    private static readonly Lazy<TownChart> Chart = new(() => TownChart.Draw(Json.Value));

    private static uint At(Vector2 town)
    {
        var p = (TownChart.Place(town) + new Vector2(0.5f)) * TownChart.Size;
        return Chart.Value.Pixels[(int)p.Y * TownChart.Size + (int)p.X];
    }

    public static void ThePhoneMapHoldsTheWholeTown()
    {
        var layout = MapLayout.Read(Json.Value, OldTown.Scale);
        // The barrier stands 14 m from the walls.
        foreach (var p in OldTown.Edge(layout.OuterWall, 14f))
        {
            var on = TownChart.Place(p);
            Check.True(MathF.Abs(on.X) < 0.5f && MathF.Abs(on.Y) < 0.5f, $"{p} is off the map");
        }
        Check.True(TownChart.Place(TownChart.Middle) == Vector2.Zero, "the middle is not in the middle");
        Check.True(TownChart.Place(TownChart.Middle + new Vector2(10f, 5f)) is { X: > 0f, Y: > 0f }, "east or north is upside down");
    }

    public static void ThePhoneMapShowsWhatIsThere()
    {
        var layout = MapLayout.Read(Json.Value, OldTown.Scale);
        var flat = new Flat(layout);
        uint inside = At(new Vector2(flat.Inside.X, flat.Inside.Z)), street = At(new Vector2(flat.Doorstep.X, flat.Doorstep.Z));
        Check.True(inside != street, "the flat looks like the street");
        Check.True(At(new Vector2(5f, 5f)) != inside, "the square looks like a house");
        Check.True(At(TownChart.Middle - new Vector2(220f, 220f)) != street, "the country looks like the town");
    }

    public static void NamesOnThePhoneMapAreKnownAndApart()
    {
        var spots = Chart.Value.Spots;
        foreach (var name in new[] { "Piazza Dante", "Duomo", "Fortezza", "San Francesco", "Porta Vecchia", "Porta Corsica", "Porta Nuova", "Cassero Senese" })
            Check.True(spots.Count(s => s.Name == name) == 1, $"{name} is missing or there twice");
        var main = spots.Where(s => s.Main).ToList();
        foreach (var a in main)
        foreach (var b in main.Where(b => b != a))
            Check.True(Vector2.Distance(a.At, b.At) > 10f, $"{a.Name} is on top of {b.Name}");
    }
}
