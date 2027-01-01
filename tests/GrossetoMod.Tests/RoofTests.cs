using System.Numerics;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Shops;

/// <summary>Ladders and roofs, the machines for rubbish and the skateboard shop.</summary>
public static class RoofTests
{
    private static MapMesh Town => PoliceTests.Town.Value;

    /// <summary>Height of the roof over a spot. Null where there is none.</summary>
    private static float? RoofOver(Vector3 at)
    {
        float? top = null;
        for (var i = 0; i < Town.Roofs.Count; i += 3)
        {
            Vector2 p = new(at.X, at.Z), a = new(Town.Roofs[i].X, Town.Roofs[i].Z), b = new(Town.Roofs[i + 1].X, Town.Roofs[i + 1].Z), c = new(Town.Roofs[i + 2].X, Town.Roofs[i + 2].Z);
            var area = Outline.Cross(b - a, c - a);
            if (MathF.Abs(area) < 1e-4f) continue;
            float u = Outline.Cross(b - p, c - p) / area, v = Outline.Cross(c - p, a - p) / area, w = 1f - u - v;
            if (u < 0f || v < 0f || w < 0f) continue;
            var y = Town.Roofs[i].Y * u + Town.Roofs[i + 1].Y * v + Town.Roofs[i + 2].Y * w;
            if (top == null || y > top) top = y;
        }
        return top;
    }

    public static void EveryLadderEndsAtARoof()
    {
        Check.True(Town.Ladders.Count is >= 6 and <= Ladders.Most, $"{Town.Ladders.Count} ladders");
        foreach (var ladder in Town.Ladders)
        {
            var f = Frame.Standing(ladder.Foot, ladder.Degrees);
            Check.True(ladder.Height is > 5f and < 7.5f, $"the ladder at {ladder.Foot} is {ladder.Height} high");
            Check.True(RoofOver(f.At(0f, 0f, 0f)) is not { } over || over < 3f, $"the ladder at {ladder.Foot} goes through a roof");
            Check.True(Town.Lights.All(l => Vector2.Distance(new(l.X, l.Z), new(ladder.Foot.X, ladder.Foot.Z)) >= 1f), $"a lamp behind the ladder at {ladder.Foot}");
            // The edge of the tiles is at the last rung, and from there they rise gently.
            var before = ladder.Height;
            for (var step = 0.25f; step < 2f; step += 0.25f)
            {
                var here = RoofOver(f.At(0f, 0f, -step)) ?? throw new Exception($"no roof at {step} m from the ladder at {ladder.Foot}");
                Check.True(Math.Abs(here - before) < 0.3f, $"a step of {here - before:0.00} at the top of the ladder at {ladder.Foot}");
                before = here;
            }
        }
        Check.True(Town.Ladders.All(l => Town.Ladders.All(o => o == l || Vector3.Distance(o.Foot, l.Foot) >= Ladders.Apart - 0.1f)), "two ladders close to each other");
    }

    public static void NobodyOfTheGameLooksForAWayOverTheRoofs() =>
        Check.True(Town.Solid.All(p => Town.Roofs.Count > 1000) && !Town.Roofs.Take(300).Chunk(3).All(r => Town.Solid.Chunk(3).Any(s => s[0] == r[0] && s[1] == r[1] && s[2] == r[2])), "the roofs are in the ground");

    public static void WhoeverFallsIntoAClosedYardIsBroughtOut()
    {
        static Func<bool> Never() => () => throw new Exception("asked without need");
        var fall = new RoofFall();
        Check.True(!fall.Update(false, true, Never(), 0), "helped somebody in the street");
        Check.True(!fall.Update(true, false, Never(), 1) && !fall.Update(false, false, Never(), 2), "helped on the way down");
        Check.True(!fall.Update(false, true, () => false, 3) && !fall.Update(false, true, () => false, 7.9), "too early");
        Check.True(fall.Update(false, true, () => false, 8), "left in the yard");
        Check.True(!fall.Update(false, true, Never(), 20), "helped twice");
        fall.Update(true, false, Never(), 30);
        Check.True(!fall.Update(false, true, () => true, 31) && !fall.Update(false, true, Never(), 60), "helped somebody who landed in the street");
        fall.Update(true, false, Never(), 70);
        Check.True(!fall.Update(false, true, () => false, 71) && !fall.Update(true, false, Never(), 74) && !fall.Update(false, true, () => false, 77), "the climb back was not noticed");
    }

    public static void RecyclersHaveRoomAndStandApart()
    {
        Check.True(Town.Recyclers.Count is >= 4 and <= Recyclers.Most, $"{Town.Recyclers.Count} recyclers");
        var skipped = Town.WalkersOnly.Concat(Town.LooseSolid).SelectMany(l => Enumerable.Range(l.From, l.Count)).ToHashSet();
        var solid = new Obstacles(Town.Solid.Where((_, i) => !skipped.Contains(i)).ToList());
        foreach (var (at, degrees) in Town.Recyclers)
        {
            var f = Frame.Standing(at, degrees);
            for (var x = -0.4f; x <= 0.41f; x += 0.4f)
                for (var z = 0f; z < 2f; z += 0.25f)
                    Check.True(f.At(x, 0f, z) is var p && solid.Free(new(p.X, p.Z)), $"something stands at the recycler at {at}");
            Check.True(Town.Fronts.All(s => Vector3.Distance(s.Customer, at) > 2f) && Town.Ladders.All(l => Vector3.Distance(l.Foot, at) > 1.5f), $"the recycler at {at} is in the way");
            Check.True(Town.Recyclers.All(o => o.At == at || Vector3.Distance(o.At, at) >= Recyclers.Apart - 0.1f), "two recyclers close to each other");
        }
        Check.True(Town.WalkersOnly.Count == Town.Recyclers.Count + Town.Ladders.Count && Town.WalkersOnly.All(w => w.Count == 36), "the walkers go through something");
    }

    public static void TheSkateShopIsOnPavingAndOpenToTheStreet()
    {
        var front = Town.Fronts.Single(f => f.Shop == TownShops.Skate);
        Check.True(Math.Abs(front.Clerk.Y - front.Customer.Y - front.Floor) < 0.001f && front.Floor > 0.1f, "the clerk stands in the floor");
        Check.Equal(new ShopHours(6 * 60, 18 * 60), TownShops.HoursOf(TownShops.Skate));
        foreach (var model in new[] { Models.Container, Models.ContainerRoom, Models.BoardCatalog }) Check.Equal(1, Town.Models.Count(m => m.Model == model));
        Check.True(Town.Props.All(p => Vector3.Distance(p.At, front.Clerk) > 4f) && Town.Ladders.All(l => Vector3.Distance(l.Foot, front.Clerk) > 5f), "something stands in the shop");
    }
}
