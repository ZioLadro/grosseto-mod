using System.Numerics;
using System.Text.Json;
using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Shops;

namespace GrossetoMod.Tests;

public static class SupplierTests
{
    private static IEnumerable<DropSpot> Boxes => DeadDrops.Everything;

    public static void EveryBoxHangsOnAnEmptyWallAndCanBeReached()
    {
        var town = PoliceTests.Town.Value;
        // Windows, frames and shop signs cannot be bumped into, but can be seen.
        var seen = town.Triangles.SelectMany(t => new[] { t.A, t.B, t.C }).ToList();
        foreach (var box in DeadDrops.Hung)
        {
            var along = new Vector3(box.Out.Z, 0f, -box.Out.X);
            foreach (var x in new[] { -0.45f, -0.2f, 0f, 0.2f, 0.45f })
                foreach (var y in new[] { -0.4f, -0.2f, 0f, 0.2f, 0.4f })
                {
                    var from = box.Wall + box.Out * 1.2f + along * x + Vector3.UnitY * y;
                    float far = Hit(town.Solid, from, -box.Out), near = Hit(seen, from, -box.Out);
                    Check.True(MathF.Abs(far - 1.2f) < 0.03f && MathF.Abs(near - 1.2f) < 0.03f, $"{box.Key}: no empty wall at {x} {y}, {far - 1.2f:0.00} and {near - 1.2f:0.00} off");
                }
            var ground = Hit(town.Solid, box.Wall + box.Out * 0.8f, -Vector3.UnitY);
            Check.True(ground is > 0.8f and < 1.3f, $"{box.Key}: {ground:0.00} m above the ground");
            Check.True(town.Doors.All(d => Vector3.Distance(d.At, box.Wall) > 1.8f), $"{box.Key}: on a door");
            Check.True(town.Props.All(p => Vector3.Distance(p.At, box.Wall) > 3f), $"{box.Key}: behind something");
            // Not inside a house: only the box for the money is under a roof, the arch of a gate.
            if (box != DeadDrops.Stash) Check.True(Hit(seen, box.Wall + box.Out * 0.8f, Vector3.UnitY) > 30f, $"{box.Key}: under a roof");
            Check.True(town.Pictures.All(p => Vector3.Distance((p.A + p.C) / 2f, box.Wall) > 1.2f), $"{box.Key}: on a poster");
        }
    }

    public static void TheBoxesAreFarApart()
    {
        var all = Boxes.ToList();
        for (var i = 0; i < all.Count; i++)
            for (var k = i + 1; k < all.Count; k++) Check.True(Vector3.Distance(all[i].Wall, all[k].Wall) > 20f, $"{all[i].Key} is next to {all[k].Key}");
    }

    public static void EveryIdIsUsedOnce()
    {
        var ids = Boxes.SelectMany(b => new[] { b.Guid, b.ContentsGuid }).ToList();
        Check.Equal(ids.Count, ids.Distinct().Count());
        foreach (var id in ids) Check.True(Guid.TryParse(id, out _), id);
        Check.Equal(Boxes.Count(), Boxes.Select(b => b.Id).Distinct().Count());
        Check.True(Boxes.All(b => DeadDrops.IsOurs(b.Id)), "a box of ours is not recognised");
        Check.True(!DeadDrops.IsOurs("behind_bank") && !DeadDrops.IsOurs(null), "a box of the game is taken for ours");
    }

    /// <summary>The list as the game's own code leaves it.</summary>
    public static void HylandPointChoosesAsBefore()
    {
        for (var empty = 1; empty <= 26; empty++)
        {
            var game = Enumerable.Range(0, empty).ToList();
            game.RemoveAt(0);
            game.RemoveRange(game.Count / 2, game.Count / 2);
            Check.True(game.SequenceEqual(DeadDrops.Candidates(empty)), $"{empty} empty boxes");
        }
        Check.Equal(0, DeadDrops.Candidates(0).Count);
    }

    public static void AnOrderFindsABoxAsLongAsOneIsEmpty()
    {
        for (var empty = 1; empty <= DeadDrops.All.Count; empty++)
        {
            var choice = DeadDrops.OurCandidates(empty);
            Check.True(choice.Count > 0 && choice.All(i => i >= 0 && i < empty), $"{empty} empty boxes");
        }
        Check.Equal(0, DeadDrops.OurCandidates(0).Count);
    }

    public static void GoodsFitInABox()
    {
        foreach (var goods in new[] { FarmGoods.Ids, HerbGoods.Ids })
        {
            Check.Equal(goods.Count, goods.Distinct().Count());
            Check.True(goods.Count <= DeadDrops.Slots, "one of each does not fit");
        }
    }

    public static void GoodsAreLeftOnlyInTheCommonBoxes()
    {
        foreach (var box in DeadDrops.All) Check.True(DeadDrops.ForGoods(box.Id), box.Key);
        foreach (var box in new[] { DeadDrops.Stash, DeadDrops.HerbStash, DeadDrops.Tribute }) Check.True(!DeadDrops.ForGoods(box.Id), box.Key);
        Check.True(!DeadDrops.ForGoods("behind_bank") && !DeadDrops.ForGoods(null), "a box of the game");
    }

    public static void HisFriendsAreClients()
    {
        var clients = ClientProfile.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "clients.json"))).Select(c => c.Id).ToHashSet();
        foreach (var friend in FarmGoods.Friends.Concat(HerbGoods.Friends)) Check.True(clients.Contains(friend), friend);
    }

    public static void EveryBoxHasItsTexts()
    {
        foreach (var language in new[] { "it", "en" })
        {
            var texts = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Localization", language + ".json")))!;
            foreach (var box in Boxes)
                foreach (var part in new[] { "name", "where" }) Check.True(texts.ContainsKey($"drop.{box.Key}.{part}"), $"{language}: drop.{box.Key}.{part}");
        }
    }

    public static void HisLinesKeepOnlyWhatTheGameFillsIn()
    {
        foreach (var language in new[] { "it", "en" })
        {
            var texts = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Localization", language + ".json")))!;
            foreach (var who in new[] { "supplier", "herbalist" })
            foreach (var (key, slot) in FarmGoods.Lines)
            {
                Check.True(texts.TryGetValue($"{who}.say.{key}", out var line), $"{language}: {who} {key}");
                Check.Equal(slot, string.Concat(System.Text.RegularExpressions.Regex.Matches(line!, @"\{.*?\}").Select(m => m.Value)));
            }
        }
    }

    internal static float Hit(IReadOnlyList<Vector3> faces, Vector3 from, Vector3 way)
    {
        var nearest = float.MaxValue;
        for (var i = 0; i + 2 < faces.Count; i += 3)
        {
            Vector3 ab = faces[i + 1] - faces[i], ac = faces[i + 2] - faces[i], p = Vector3.Cross(way, ac);
            var facing = Vector3.Dot(ab, p);
            if (MathF.Abs(facing) < 1e-7f) continue;
            var t = from - faces[i];
            var u = Vector3.Dot(t, p) / facing;
            var q = Vector3.Cross(t, ab);
            var v = Vector3.Dot(way, q) / facing;
            var far = Vector3.Dot(ac, q) / facing;
            if (u >= 0f && v >= 0f && u + v <= 1f && far > 0f) nearest = Math.Min(nearest, far);
        }
        return nearest;
    }
}
