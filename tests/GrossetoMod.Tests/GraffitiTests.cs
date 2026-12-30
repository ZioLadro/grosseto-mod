using System.Numerics;
using GrossetoMod.Core.Graffiti;
using GrossetoMod.Core.Shops;

namespace GrossetoMod.Tests;

public static class GraffitiTests
{
    private static int At(int day, int hour) => day * 1440 + hour * 60;

    public static void EveryWallIsEmptyAndCanBeReached()
    {
        var town = PoliceTests.Town.Value;
        var seen = town.Triangles.SelectMany(t => new[] { t.A, t.B, t.C }).ToList();
        // A drawing never reaches further than this.
        foreach (var wall in PaintWalls.All)
        {
            List<Vector3> solid = Near(town.Solid, wall), visible = Near(seen, wall);
            var along = new Vector3(wall.Out.Z, 0f, -wall.Out.X);
            float half = wall.Width * PaintWall.PointSize / 2f, tall = wall.Height * PaintWall.PointSize / 2f;
            for (var x = -4; x <= 4; x++)
                for (var y = -4; y <= 4; y++)
                {
                    var from = wall.Middle + wall.Out * 2.4f + along * (half * x / 4f) + Vector3.UnitY * (tall * y / 4f);
                    float far = SupplierTests.Hit(solid, from, -wall.Out), near = SupplierTests.Hit(visible, from, -wall.Out);
                    Check.True(MathF.Abs(far - 2.4f) < 0.04f && MathF.Abs(near - 2.4f) < 0.04f, $"{wall.Key}: no empty wall at {x} {y}, {far - 2.4f:0.00} and {near - 2.4f:0.00} off");
                }
            var ground = SupplierTests.Hit(solid, wall.Middle + wall.Out * 1.2f, -Vector3.UnitY);
            Check.True(ground - tall is > 0.4f and < 0.9f, $"{wall.Key}: {ground - tall:0.00} m above the ground");
            Check.True(SupplierTests.Hit(visible, wall.Middle + wall.Out * 1.2f, Vector3.UnitY) > 30f, $"{wall.Key}: under a roof");
            Check.True(town.Pictures.All(p => Vector3.Distance((p.A + p.C) / 2f, wall.Middle) > half + 0.8f), $"{wall.Key}: on a poster");
            Check.True(DeadDrops.All.Append(DeadDrops.Stash).Append(DeadDrops.Tribute).All(b => Vector3.Distance(b.Wall, wall.Middle) > half + 1f), $"{wall.Key}: on a box");
            Check.True(Inside(town.Outer, new Vector2(wall.Stand.X, wall.Stand.Z)), $"{wall.Key}: outside the walls");
            Check.Equal(1, town.Places.Count(p => p.Name == wall.Place));
        }
    }

    public static void TheWallsAreFifteenAndFarApart()
    {
        Check.Equal(15, PaintWalls.All.Count);
        Check.Equal(15, PaintWalls.All.Select(w => w.Guid).Distinct().Count());
        Check.Equal(15, PaintWalls.All.Select(w => w.Key).Distinct().Count());
        foreach (var wall in PaintWalls.All)
        {
            Check.True(Guid.TryParse(wall.Guid, out _) && PaintWalls.Find(wall.Guid.ToUpperInvariant()) == wall, wall.Key);
            Check.True(PaintWalls.All.All(o => o == wall || Vector3.Distance(o.Middle, wall.Middle) > 18f), $"{wall.Key} is next to another");
        }
        var boxes = DeadDrops.All.Append(DeadDrops.Stash).Append(DeadDrops.Tribute).SelectMany(b => new[] { b.Guid, b.ContentsGuid });
        Check.True(!boxes.Any(b => PaintWalls.Find(b) != null) && PaintWalls.Find(null) == null, "ids");
    }

    public static void TwoWallsInOneNightBringThePolice()
    {
        var watch = new PaintWatch();
        var walls = PaintWalls.All;
        watch.Painted(walls[0], At(3, 21));
        Check.True(watch.Round(At(3, 22)) == null, "after one");
        watch.Painted(walls[0], At(3, 22));
        Check.True(watch.Round(At(3, 22)) == null, "the same twice");
        watch.Painted(walls[4], At(4, 1));
        Check.Equal("wall andrea,wall sale", string.Join(",", watch.Round(At(4, 2))!.Places));
        Check.True(watch.Round(At(4, 4)) == null && watch.Round(At(4, 12)) == null && watch.Round(At(4, 21)) == null, "still there the next day");
        watch.Painted(walls[5], At(4, 21));
        Check.True(watch.Round(At(4, 22)) == null, "the night before counts");
        watch.Painted(walls[6], At(5, 12));
        Check.True(watch.Round(At(4, 22)) == null, "by day it does not count");
    }

    private static List<Vector3> Near(IReadOnlyList<Vector3> faces, PaintWall wall)
    {
        var near = new List<Vector3>();
        for (var i = 0; i + 2 < faces.Count; i += 3)
        {
            Vector3 low = Vector3.Min(faces[i], Vector3.Min(faces[i + 1], faces[i + 2])), high = Vector3.Max(faces[i], Vector3.Max(faces[i + 1], faces[i + 2]));
            if (low.X < wall.Middle.X + 5f && high.X > wall.Middle.X - 5f && low.Z < wall.Middle.Z + 5f && high.Z > wall.Middle.Z - 5f) near.AddRange(new[] { faces[i], faces[i + 1], faces[i + 2] });
        }
        return near;
    }

    private static bool Inside(IReadOnlyList<Vector2> line, Vector2 at)
    {
        var inside = false;
        for (int i = 0, j = line.Count - 1; i < line.Count; j = i++)
            if (line[i].Y > at.Y != line[j].Y > at.Y && at.X < (line[j].X - line[i].X) * (at.Y - line[i].Y) / (line[j].Y - line[i].Y) + line[i].X) inside = !inside;
        return inside;
    }
}
