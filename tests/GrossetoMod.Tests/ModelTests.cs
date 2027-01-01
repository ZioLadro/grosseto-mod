using System.Numerics;
using GrossetoMod.Core.Map;

/// <summary>The things of Hyland Point in shops and rooms.</summary>
public static class ModelTests
{
    private static readonly string Layout = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "map.json"));
    private static readonly MapMesh Town = PoliceTests.Town.Value;
    private static readonly IReadOnlyList<IEstate> Homes = Estates.Read(Layout);

    /// <summary>Points of the space it takes, from above: a little less than all of it, corners included.</summary>
    private static IEnumerable<Vector3> Foot(MapMesh.Placed p, float part)
    {
        var f = Frame.Standing(p.At, p.Degrees);
        for (var x = -4; x <= 4; x++)
        for (var z = -4; z <= 4; z++)
            yield return f.At(p.Model.Space.X * part * x / 8f, 0f, p.Model.Space.Z * part * z / 8f);
    }

    private static bool Within(Vector3 p, MapMesh.Placed o)
    {
        var f = Frame.Standing(o.At, o.Degrees);
        return Math.Abs(Vector3.Dot(p - o.At, f.Right)) < o.Model.Space.X / 2f - 0.08f && Math.Abs(Vector3.Dot(p - o.At, f.Out)) < o.Model.Space.Z / 2f - 0.08f;
    }

    private static string Name(MapMesh.Placed p) => $"{p.Model.Source} at {p.At.X:0.0} {p.At.Z:0.0}, height {p.At.Y:0.00}";

    private static bool Under(Vector3 p, MapMesh.Triangle t)
    {
        static float Side(Vector3 p, Vector3 a, Vector3 b) => (b.X - a.X) * (p.Z - a.Z) - (b.Z - a.Z) * (p.X - a.X);
        float x = Side(p, t.A, t.B), y = Side(p, t.B, t.C), z = Side(p, t.C, t.A);
        return x >= -1e-5f && y >= -1e-5f && z >= -1e-5f || x <= 1e-5f && y <= 1e-5f && z <= 1e-5f;
    }

    public static void EverythingComesFromAKnownPlace()
    {
        Check.True(Town.Models.Count > 150, $"only {Town.Models.Count} things");
        Check.True(Town.Models.Count < 400, $"{Town.Models.Count} things");
        foreach (var source in Town.Models.Select(m => m.Model.Source).Distinct())
            Check.True(source.StartsWith("stored:") || source.StartsWith("built:") || (source.StartsWith("scene:") || source.StartsWith("seen:") || source.StartsWith("melted:")) && source.Contains('<'), source);
    }

    public static void NothingFloatsNorSinks()
    {
        var flat = Town.Triangles.Where(t => t.Detail != Detail.Far && Vector3.Cross(t.B - t.A, t.C - t.A) is var n && n.Y > 0.99f * n.Length()).ToList();
        foreach (var p in Town.Models.Where(m => !m.Hung))
        {
            var near = flat.Where(t => Math.Abs(t.A.Y - p.At.Y) < 0.025f && Under(p.At, t)).Any()
                || Town.Models.Any(o => o != p && Math.Abs(o.At.Y + o.Model.Top - p.At.Y) < 0.025f && Vector2.Distance(new(o.At.X, o.At.Z), new(p.At.X, p.At.Z)) < Math.Max(o.Model.Space.X, o.Model.Space.Z) / 2f + 0.03f);
            // On the shelves of a rack.
            near = near || Town.Models.Any(o => o.Model == Models.ShopRack && Models.RackShelves.Any(y => Math.Abs(o.At.Y + y - p.At.Y) < 0.01f) && Within(p.At, o));
            Check.True(near, $"nothing under {Name(p)}: {string.Join(" ", flat.Where(t => Under(p.At, t)).Select(t => t.A.Y.ToString("0.000")).Distinct().Take(8))}");
        }
    }

    public static void ThingsDoNotShareTheirPlace()
    {
        for (var i = 0; i < Town.Models.Count; i++)
        for (var k = i + 1; k < Town.Models.Count; k++)
        {
            var (a, b) = (Town.Models[i], Town.Models[k]);
            if (a.Model == Models.ShopRack || b.Model == Models.ShopRack || a.Model == Models.Container || b.Model == Models.Container || a.Model == Models.ContainerRoom || b.Model == Models.ContainerRoom) continue;
            // Shirts on a rail and fruit in a tray touch each other.
            if (a.Model == b.Model && (a.Model == Models.Shirt || a.Model.Space.Y < 0.1f)) continue;
            if (Vector3.DistanceSquared(a.At, b.At) > 9f || a.At.Y + a.Model.Top < b.At.Y + 0.01f || b.At.Y + b.Model.Top < a.At.Y + 0.01f) continue;
            var f = Frame.Standing(b.At, b.Degrees);
            // Round things have empty corners.
            Check.True(!Foot(a, 0.75f).Any(p => Math.Abs(Vector3.Dot(p - b.At, f.Right)) < b.Model.Space.X * 0.375f && Math.Abs(Vector3.Dot(p - b.At, f.Out)) < b.Model.Space.Z * 0.375f), $"{Name(a)} is inside {Name(b)}");
        }
    }

    public static void TheRoomsStayFreeForThePlayer()
    {
        foreach (var home in Homes)
        {
            var inside = Town.Models.Where(m => { var from = m.At - home.Front.Origin; float x = Vector3.Dot(from, home.Front.Right), z = -Vector3.Dot(from, home.Front.Out); return x > home.Left && x < home.Right && z > 0f && z < home.Depth; }).ToList();
            Check.True(inside.Count > 3, $"{home.Deed.Code} is empty");
            foreach (var p in inside.Where(m => m.At.Y < 2.1f))
            {
                foreach (var foot in Foot(p, 1f))
                {
                    foreach (var (x, y) in home.Tiles)
                    {
                        var from = foot - home.Tile(x, y);
                        Check.True(Math.Abs(Vector3.Dot(from, home.Front.Right)) > Flat.TileSize / 2f - 0.06f || Math.Abs(Vector3.Dot(from, home.Front.Out)) > Flat.TileSize / 2f - 0.06f, $"{home.Deed.Code}: {Name(p)} is on a square of the player");
                    }
                    foreach (var spot in home.Idle) Check.True(Vector2.Distance(new(spot.X, spot.Z), new(foot.X, foot.Z)) > 0.24f, $"{home.Deed.Code}: {Name(p)} is on somebody who waits");
                    var way = foot - home.Front.At(home.Door.X, 0f);
                    Check.True(Math.Abs(Vector3.Dot(way, home.Front.Right)) > home.Door.Y / 2f + 0.05f || -Vector3.Dot(way, home.Front.Out) > 1.5f, $"{home.Deed.Code}: {Name(p)} is in the way of the door");
                }
            }
        }
    }

    public static void FloorsFollowTheirRoom()
    {
        var (across, up) = Cover.Axes(Vector3.UnitY, Vector3.Normalize(new Vector3(1f, 0f, 2f)));
        Check.True(Math.Abs(Vector3.Dot(across, up)) < 1e-5f && Math.Abs(up.Length() - 1f) < 1e-5f && across.X < 0.5f, "the boards are crooked");
        foreach (var home in Homes)
            Check.True(Town.Triangles.Any(t => Paint.Indoors(Paint.StuffOf(Town.Colors[t.Color])) && Vector3.Distance(t.Along, home.Front.Right) < 1e-4f), home.Deed.Code + " has no floor of its own");
    }
}
