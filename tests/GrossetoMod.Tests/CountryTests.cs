using System.Numerics;
using GrossetoMod.Core.Map;

internal static class CountryTests
{
    private static readonly string Layout = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "map.json"));
    private static readonly MapMesh Town = OldTown.Build(Layout);
    private static readonly Rampart Walls = Rampart.Plan(MapLayout.Read(Layout, OldTown.Scale));
    private static readonly Shelter Roofs = new(Town);

    public static void GrassGrowsOnlyOnLawns()
    {
        var mesh = new MapMesh();
        Vector2[] all = { new(-10f, -10f), new(10f, -10f), new(10f, 10f), new(-10f, 10f) };
        mesh.Face(Vector3.UnitY, Paint.Grass, all.Select(p => Shapes.Ground(p)).ToArray());
        // A path over half of it, and something that only stands in from afar.
        mesh.Face(Vector3.UnitY, Paint.Gravel, new Vector3(0f, 0.02f, -10f), new Vector3(10f, 0.02f, -10f), new Vector3(10f, 0.02f, 10f), new Vector3(0f, 0.02f, 10f));
        mesh.At(Detail.Far, () => mesh.Face(Vector3.UnitY, Paint.Gravel, all.Select(p => Shapes.Ground(p, 1f)).ToArray()));
        var tufts = Meadow.Sow(mesh, all);
        Check.True(tufts.Count is > 300 and < 500, $"{tufts.Count} tufts");
        Check.True(tufts.All(t => t.X <= 0f && t.Y == 0f), "grass on the path");
    }

    public static void GrassLeavesTheTownWalkable()
    {
        Check.True(Town.Tufts.Count is > 50_000 and < 200_000, $"{Town.Tufts.Count} tufts");
        foreach (var gate in Walls.Passages) Check.True(!Town.Tufts.Any(t => t.Y < 2f && gate.Contains(new Vector2(t.X, t.Z), -0.3f)), $"grass in {gate.Name}");
    }

    public static void PlantsAreSoundAndNotTooMany()
    {
        Check.True(Town.Plants.All(p => p.Size.X > 0f && p.Size.Y > 0f && MathF.Abs(p.Turn.Length() - 1f) < 0.01f && float.IsFinite(p.At.Y)), "a plant without a shape");
        // Seen all together from the walls, at 470 corners each.
        var far = Town.Plants.Count(p => p.Detail != Detail.Near);
        Check.True(far < 2500, $"{far} plants from afar");
        foreach (var place in Town.Places)
        {
            var near = Town.Plants.Count(p => p.Detail == Detail.Near && Vector3.Distance(p.At, place.At) < 60f);
            Check.True(near < 900, $"{near} plants around {place.Name}");
        }
    }

    public static void HillsCloseTheHorizon()
    {
        // From the top of the walls, wherever one looks, there is land above the line of the eyes and no gap below it.
        var eye = new Vector2(OldTown.Middle.X, OldTown.Middle.Y);
        for (var i = 0; i < 120; i++)
        {
            var way = new Vector2(MathF.Cos(i * MathF.PI / 60f), MathF.Sin(i * MathF.PI / 60f));
            Check.True(Enumerable.Range(20, 80).Any(k => (eye + way * k * 12f).Length() < 1250f && Country.Height(eye + way * k * 12f) > Rampart.Height + 3f), $"the world ends at step {i}");
        }
        Check.True(Country.Height(new Vector2(300f, 0f)) < 0f, "hills come through the fields");
    }

    public static void RoofsStopTheRain()
    {
        // In the arcades of Piazza Dante and in the middle of the square.
        Check.Equal(1f, Roofs.Cover(new Vector3(-15.5f, 1.7f, 0f)));
        Check.Equal(0f, Roofs.Cover(new Vector3(5f, 1.7f, 6f)));
        foreach (var gate in Walls.Passages) Check.True(Roofs.Cover(new Vector3(gate.Middle(gate.Length / 2f).X, 1.7f, gate.Middle(gate.Length / 2f).Y)) > 0.9f, $"it rains in {gate.Name}");
        foreach (var eye in new[] { new Vector3(-15.5f, 1.7f, 0f), new Vector3(5f, 1.7f, 6f) })
        {
            var seen = 0;
            for (var i = 0; i < 6000; i++)
                if (Drops.At(i, 1234.5 + i * 0.01, eye, Roofs) is { } drop)
                {
                    seen++;
                    Check.True(MathF.Abs(drop.At.X - eye.X) < Drops.Side / 2f + 3f && MathF.Abs(drop.At.Z - eye.Z) <= Drops.Side / 2f + 0.01f, "a drop too far away");
                    if (drop.Splashed == 0f) Check.True(drop.At.Y >= Roofs.Top(drop.At.X, drop.At.Z) - 0.01f, "a drop underground");
                    Check.True(drop.Splashed < 1f, "a splash that stays");
                }
            Check.True(seen > 1000, $"{seen} drops around {eye}");
        }
    }

    public static void DropsStayInTheirPlaceWhileOneWalks()
    {
        var shelter = Roofs;
        int same = 0, falling = 0;
        for (var i = 0; i < 500; i++)
        {
            if (Drops.At(i, 50.0, new Vector3(3f, 1.7f, 5f), shelter) is not { Splashed: 0f } a) continue;
            falling++;
            if (Drops.At(i, 50.0, new Vector3(3.3f, 1.7f, 5f), shelter) is { Splashed: 0f } b && Vector3.Distance(a.At, b.At) < 0.001f) same++;
        }
        Check.True(falling > 150 && same > falling * 0.95f, $"{same} drops keep their place");
    }
}
