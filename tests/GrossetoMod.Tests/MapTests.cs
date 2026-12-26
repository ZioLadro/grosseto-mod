using System.Numerics;
using GrossetoMod.Core.Map;

public static class MapTests
{
    private static readonly string Layout = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "map.json"));
    private static readonly MapMesh Town = PiazzaDante.Build(Layout);

    public static void LayoutHasTheKnownPlaces()
    {
        var layout = MapLayout.Read(Layout, 1f);
        Check.True(layout.Buildings.Any(b => b.Id == Cathedral.OsmId), "the cathedral is missing");
        Check.True(layout.Buildings.Any(b => b.Id == ProvincePalace.OsmId), "the palace is missing");
        Check.True(layout.Squares.Any(s => s.Name == "Piazza Dante"), "the square is missing");
        foreach (var b in layout.Buildings) Check.True(Outline.Area(b.Outline) > 0f, $"building {b.Id} is not counter-clockwise");
    }

    public static void ScaleShrinksThePlan()
    {
        var (full, half) = (MapLayout.Read(Layout, 1f), MapLayout.Read(Layout, 0.5f));
        Check.True(Math.Abs(Outline.Area(half.Buildings[0].Outline) * 4f / Outline.Area(full.Buildings[0].Outline) - 1f) < 0.05f, "half the scale is not a quarter of the area");
    }

    public static void EveryFaceIsSound()
    {
        foreach (var t in Town.Triangles)
        foreach (var p in new[] { t.A, t.B, t.C })
            Check.True(float.IsFinite(p.X + p.Y + p.Z), "a corner is not a number");
        var flat = Town.Triangles.Count(t => Vector3.Cross(t.B - t.A, t.C - t.A).Length() < 1e-9f);
        Check.Equal(0, flat);
        Check.Equal(0, Town.Solid.Count % 3);
        Check.True(Town.Triangles.All(t => t.Color >= 0 && t.Color < Town.Colors.Count), "a colour is missing");
    }

    public static void StaysWithinItsBudget()
    {
        Check.True(Town.Triangles.Count < 320_000, $"{Town.Triangles.Count} triangles");
        Check.True(Town.Colors.Count <= 256, $"{Town.Colors.Count} colours");
    }

    public static void ArrivalIsFreeAndOnTheGround()
    {
        var feet = PiazzaDante.Arrival + Vector3.UnitY * 0.3f;
        Check.True(Hit(feet, -Vector3.UnitY) < 1f, "no ground under the arrival");
        for (var i = 0; i < 16; i++)
            Check.True(Hit(feet, Towards(i, 16)) > 0.6f, "something stands on the arrival");
    }

    public static void NobodyCanLeaveTheSquare()
    {
        foreach (var height in new[] { 0.5f, 1.5f, 8f, 25f })
            for (var i = 0; i < 180; i++)
                Check.True(Hit(new Vector3(8f, height, -3f), Towards(i, 180)) <= PiazzaDante.Reach * 2f, $"a gap at step {i}, height {height}");
    }

    private static Vector3 Towards(int i, int count) => new(MathF.Cos(i * MathF.Tau / count), 0f, MathF.Sin(i * MathF.Tau / count));

    /// <summary>Distance to the first solid face looking at the ray, as the game sees them.</summary>
    private static float Hit(Vector3 from, Vector3 towards)
    {
        var best = float.PositiveInfinity;
        for (var i = 0; i < Town.Solid.Count; i += 3)
        {
            Vector3 a = Town.Solid[i], ab = Town.Solid[i + 1] - a, ac = Town.Solid[i + 2] - a;
            var normal = Vector3.Cross(ab, ac);
            var facing = Vector3.Dot(normal, towards);
            if (facing >= 0f) continue;
            var distance = Vector3.Dot(normal, a - from) / facing;
            if (distance < 0f || distance >= best) continue;
            var p = from + towards * distance - a;
            var size = normal.LengthSquared();
            float u = Vector3.Dot(Vector3.Cross(p, ac), normal) / size, v = Vector3.Dot(Vector3.Cross(ab, p), normal) / size;
            if (u >= -1e-4f && v >= -1e-4f && u + v <= 1.0002f) best = distance;
        }
        return best;
    }
}
