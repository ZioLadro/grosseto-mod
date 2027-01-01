using System.Numerics;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Shops;

public static class ShopTests
{
    private static readonly Lazy<MapMesh> Town = PoliceTests.Town;
    private static readonly MarketRules Rules = new(0.25, 3, 60);

    private static int At(int day, int hour, int minute = 0) => day * 1440 + hour * 60 + minute;
    private static MarketDesk Desk(MarketState? state = null, Func<string, bool>? exists = null) => new(state ?? new MarketState(), Rules, new Random(5), exists ?? (_ => true));
    private static List<string> Goods(MarketDesk desk) => desk.State.Goods.Select(g => g.Id).ToList();

    public static void ShopsKeepTheirHours()
    {
        foreach (var (shop, hour, minute, open) in new[]
        {
            (TownShops.Grocery, 6, 59, false), (TownShops.Grocery, 7, 0, true), (TownShops.Grocery, 19, 59, true), (TownShops.Grocery, 20, 0, false),
            (TownShops.Furniture, 8, 59, false), (TownShops.Furniture, 9, 0, true), (TownShops.Furniture, 18, 59, true), (TownShops.Furniture, 19, 0, false),
            (TownShops.Market, 21, 59, false), (TownShops.Market, 22, 0, true), (TownShops.Market, 23, 59, true), (TownShops.Market, 0, 0, true), (TownShops.Market, 3, 59, true), (TownShops.Market, 4, 0, false), (TownShops.Market, 12, 0, false),
            (TownShops.Garden, 7, 59, false), (TownShops.Garden, 8, 0, true), (TownShops.Garden, 20, 0, false), (TownShops.Barber, 8, 59, false), (TownShops.Barber, 9, 0, true), (TownShops.Barber, 19, 0, false), (TownShops.Clothes, 19, 29, true), (TownShops.Clothes, 19, 30, false), (TownShops.Surgeon, 8, 59, false), (TownShops.Surgeon, 9, 0, true), (TownShops.Surgeon, 17, 0, false), (TownShops.Tattoo, 13, 59, false), (TownShops.Tattoo, 14, 0, true), (TownShops.Tattoo, 22, 0, false),
        })
            Check.Equal(open, TownShops.HoursOf(shop).IsOpen(At(3, hour, minute)));
    }

    public static void TheBlackMarketCostsAQuarterMore()
    {
        Check.Equal(125f, Rules.Price(100f));
        Check.Equal(3750f, Rules.Price(3000f));
        Check.Equal(5f, Rules.Price(4f));
        Check.Equal(29f, Rules.Price(23f));
        Check.Equal(1f, Rules.Price(0f));
        // A half goes up, also when it is even.
        Check.Equal(13f, Rules.Price(10f));
    }

    public static void GoodsChangeEveryThreeNights()
    {
        var desk = Desk();
        Check.Equal<MarketNewsKind?>(MarketNewsKind.Restocked, desk.Update(At(1, 23), 3, false));
        var first = Goods(desk);
        var always = MarketDesk.Offers.Count(o => o.Always && o.Rank <= 3);
        Check.Equal(always + MarketDesk.Rarities, first.Count);
        // The same night after midnight, and the two after it.
        foreach (var minute in new[] { At(2, 3, 59), At(2, 13), At(3, 23), At(4, 3), At(4, 11, 59) }) Check.Equal<MarketNewsKind?>(null, desk.Update(minute, 3, false));
        Check.True(first.SequenceEqual(Goods(desk)), "the goods changed too soon");
        desk.State.Goods[0].Stock = 0;
        Check.Equal<MarketNewsKind?>(MarketNewsKind.Restocked, desk.Update(At(4, 12), 3, false));
        Check.True(desk.State.Goods.All(g => g.Stock > 0), "sold out things did not come back");
        Check.True(Goods(desk).Skip(always).All(id => !first.Contains(id)), "the same rarities twice in a row");
    }

    public static void GoodsFollowTheRankOfThePlayer()
    {
        for (var rank = 0; rank <= 10; rank++)
            for (var seed = 0; seed < 40; seed++)
            {
                var desk = new MarketDesk(new MarketState(), Rules, new Random(seed), _ => true);
                desk.Update(At(1, 22), rank, false);
                foreach (var id in Goods(desk)) Check.True(MarketDesk.Offers.First(o => o.Id == id).Rank <= rank, $"{id} at rank {rank}");
                Check.Equal(MarketDesk.Offers.Count(o => o.Always && o.Rank <= rank) + MarketDesk.Rarities, desk.State.Goods.Count);
            }
        Check.True(MarketDesk.Offers.Any(o => o.Rank >= 5), "nothing to look forward to");
        Check.Equal(MarketDesk.Offers.Count, MarketDesk.Offers.Select(o => o.Id).Distinct().Count());
    }

    public static void WhatTheGameDoesNotHaveIsNotOnTheTable()
    {
        var desk = Desk(exists: id => id is not ("grossetomod:autopress" or "metalsign"));
        for (var day = 1; day < 60; day += 3)
        {
            desk.Update(At(day, 22), 10, false);
            Check.True(!Goods(desk).Contains("grossetomod:autopress") && !Goods(desk).Contains("metalsign"), "something that does not exist");
        }
    }

    public static void APatrolShutsTheMarketForAnHour()
    {
        var desk = Desk();
        desk.Update(At(1, 20), 0, false);
        // By day the police find nothing.
        Check.Equal<MarketNewsKind?>(null, desk.Update(At(1, 21), 0, true));
        Check.True(MarketDesk.IsOpen(desk.State, At(1, 22)), "shut for a patrol that saw nothing");
        Check.Equal<MarketNewsKind?>(MarketNewsKind.Shut, desk.Update(At(1, 23, 30), 0, true));
        Check.True(!MarketDesk.IsOpen(desk.State, At(1, 23, 30)) && !MarketDesk.IsOpen(desk.State, At(2, 0, 29)), "still open");
        // Staying there does not make it longer.
        Check.Equal<MarketNewsKind?>(null, desk.Update(At(2, 0, 10), 0, true));
        Check.True(MarketDesk.IsOpen(desk.State, At(2, 0, 30)), "more than an hour");
        Check.Equal<MarketNewsKind?>(MarketNewsKind.Shut, desk.Update(At(2, 0, 30), 0, true));
        // The clock goes back only in tests.
        desk.Update(At(1, 22), 0, false);
        Check.True(MarketDesk.IsOpen(desk.State, At(1, 22)), "shut for days");
    }

    public static void TheTestKeyOpensTheMarket()
    {
        var desk = Desk();
        desk.Update(At(1, 23), 0, true);
        desk.Update(At(1, 23, 1), 0, true);
        desk.Force(At(2, 12), 360);
        Check.True(MarketDesk.IsOpen(desk.State, At(2, 12)) && MarketDesk.IsOpen(desk.State, At(2, 17, 59)) && !MarketDesk.IsOpen(desk.State, At(2, 18)), "wrong hours");
    }

    public static void MarketMessagesSurviveTheTripAndNonsenseDoesNot()
    {
        var desk = Desk();
        desk.Update(At(1, 23), 4, false);
        desk.State.Known = true;
        Check.True(MarketNews.TryDecode(new MarketNews { State = desk.State }.Encode(), out var news), "refused");
        Check.True(news.State.Known && news.State.Since == desk.State.Since && news.State.Goods.Select(g => (g.Id, g.Stock)).SequenceEqual(desk.State.Goods.Select(g => (g.Id, g.Stock))), "something was lost");
        Check.True(MarketAsk.TryDecode(new MarketAsk { Found = true }.Encode(), out var ask) && ask.Found, "the question was lost");
        foreach (var bad in new[] { "", "null", "{", "[]", "{\"State\":null}", "{\"State\":{\"Goods\":null}}", "{\"State\":{\"Goods\":[null]}}", "{\"State\":{\"Goods\":[{\"Id\":\"\"}]}}", "{\"State\":{\"Goods\":[{\"Id\":\"a\",\"Stock\":-1}]}}", "{\"State\":{\"Goods\":[{\"Id\":\"a\"},{\"Id\":\"a\"}]}}", "{\"State\":{\"ShutUntil\":-1}}" })
            Check.True(!MarketNews.TryDecode(System.Text.Encoding.UTF8.GetBytes(bad), out _), $"accepted {bad}");
    }

    public static void ShopsStandWhereTheyShould()
    {
        Check.True(Town.Value.Fronts.Select(f => f.Shop).SequenceEqual(TownShops.All), "a shop is missing");
        var layout = OldTown.Plan(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "map.json")));
        float From(ShopFront f, string street) => layout.Streets.Where(s => s.Name == street).Min(s => Streets.Distance(new(f.Customer.X, f.Customer.Z), s.Line));
        ShopFront Of(string shop) => Town.Value.Fronts.First(f => f.Shop == shop);
        Check.True(From(Of(TownShops.Grocery), "Corso Carducci") < 3f, "the grocery is not on the Corso");
        Check.True(From(Of(TownShops.Furniture), "Corso Carducci") is > 3f and < 45f, "the furniture is not beside the Corso");
        var keep = Outline.Center(layout.Buildings.First(b => b.Name == "Cassero Senese").Outline);
        Check.True(Vector2.Distance(keep, new(Of(TownShops.Market).Customer.X, Of(TownShops.Market).Customer.Z)) < 75f, "the black market is far from the Cassero");
        Check.True(From(Of(TownShops.Barber), "Via Aurelio Saffi") < 5f, "the barber is not in Via Saffi");
        Check.True(From(Of(TownShops.Clothes), "Corso Carducci") < 5f, "the clothes are not on the Corso");
        foreach (var (shop, sign) in new[] { (TownShops.Barber, "Antica Barberia"), (TownShops.Clothes, "Centro Confezioni Poli"), (TownShops.Tattoo, "Asphalt Ink") })
            Check.True(Vector3.Distance(Of(shop).Door.At, Town.Value.ShopDoors[sign].At) < 1.1f, $"{shop} is not under its sign");
        Check.True(From(Of(TownShops.Skate), "Via Mazzini") < 12f, "the skateboards are not at the end of Via Mazzini");
        Check.True(From(Of(TownShops.Pawn), "Strada Vinzaglio") < 5f, "the pawn shop is not in Strada Vinzaglio");
        Check.True(!Outline.Contains(layout.OuterWall, new(Of(TownShops.Paint).Customer.X, Of(TownShops.Paint).Customer.Z)), "the body shop is inside the walls");
        var garden = Of(TownShops.Garden);
        Check.True(Vector3.Distance(garden.Door.At, PiazzaDante.Arrival) is > 35f and < 110f, $"the garden shop is {Vector3.Distance(garden.Door.At, PiazzaDante.Arrival)} m from the square");
        Check.True(Town.Value.Recyclers.All(r => Vector3.Distance(r.At, garden.Door.At) > 5f) && Town.Value.ShopDoors.Values.All(d => Vector3.Distance(d.At, garden.Door.At) > 4f), "the garden shop hides something");
        foreach (var f in Town.Value.Fronts)
            Check.True(Town.Value.Fronts.All(o => o == f || Vector3.Distance(o.Customer, f.Customer) > 8f), $"{f.Shop} is on top of another shop");
        foreach (var shop in TownShops.Services) Check.True(TownShops.OnTheMap(shop), $"{shop} is not on the map");
        Check.True(TownShops.OnTheMap(TownShops.Grocery) && TownShops.OnTheMap(TownShops.Furniture) && !TownShops.OnTheMap(TownShops.Market), "wrong places on the map");
    }

    public static void ClerkAndCustomerCanStandAtTheCounter()
    {
        foreach (var front in Town.Value.Fronts)
        {
            // From the ground to the head, in every direction.
            foreach (var at in new[] { front.Clerk, front.Customer })
                foreach (var height in new[] { 0.4f, 1.2f })
                    for (var i = 0; i < 8; i++)
                    {
                        var way = new Vector3(MathF.Sin(i * MathF.PI / 4f), 0f, MathF.Cos(i * MathF.PI / 4f));
                        Check.True(Hit(at + Vector3.UnitY * height, way) > 0.35f, $"{front.Shop}: something stands at {at}");
                    }
            // The clerk gets out on one side, the customer sees the clerk over the counter.
            Check.True(new[] { -1f, 1f }.Any(side => Hit(front.Clerk + Vector3.UnitY * 0.4f, front.Frame.Right * side) > 1.8f), $"{front.Shop}: the clerk is locked in");
            Check.True(Hit(front.Customer + Vector3.UnitY * 1.5f, -front.Door.Out) > 1.9f, $"{front.Shop}: the clerk is hidden");
        }
    }

    public static void ACarFitsInTheBodyShopAndCanLeave()
    {
        var bay = Town.Value.Paint!;
        var f = Frame.Standing(bay.Rear, bay.Degrees);
        // The largest van of the game, from the wheels to the roof.
        foreach (var height in new[] { 0.4f, 1.2f, 2.4f })
            foreach (var x in new[] { -1.15f, 0f, 1.15f }) Check.True(Hit(f.At(x, height, 0.05f), f.Out) > 11f, $"something in front of the car at {x}, {height}");
        for (var z = 0.2f; z < 6f; z += 0.4f)
            foreach (var side in new[] { -1f, 1f }) Check.True(Hit(f.At(0f, 1f, z), f.Right * side) > 1.3f, $"the car touches something at {z}");
        Check.True(PaintShop.Holds(bay, bay.Middle) && !PaintShop.Holds(bay, bay.Middle + new Vector2(7f, 0f)), "wrong size of the yard");
        var ring = Town.Value.Roads!.Ring;
        Check.True(ring.Min(p => Vector2.Distance(p, bay.Middle)) < 25f, "the road is far away");
    }

    public static void TheCarIsSeenWhileItIsPainted()
    {
        var bay = Town.Value.Paint!;
        var f = Frame.Standing(bay.Rear, bay.Degrees);
        foreach (var part in new[] { bay.Target, f.At(-0.9f, 0.6f, 0.2f), f.At(-0.9f, 1.4f, 2.5f), f.At(-0.9f, 0.6f, 4.8f), f.At(0.9f, 0.6f, 4.8f), f.At(0.9f, 1.4f, 2.5f) })
            Check.True(Hit(bay.Eye, Vector3.Normalize(part - bay.Eye)) > Vector3.Distance(bay.Eye, part) - 0.01f, $"something stands in front of the car at {part}");
    }

    public static void RealShopsHaveOneSignEach()
    {
        var layout = OldTown.Plan(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "map.json")));
        foreach (var (name, _) in layout.Shops) Check.True(Signs.All.Any(s => s.Name == name), $"{name} of map.json has no sign");
        var streets = layout.Streets.Select(s => s.Name).Concat(layout.Squares.Select(s => s.Name)).ToHashSet();
        foreach (var sign in Signs.All)
        {
            Check.Equal(1, Town.Value.Pictures.Count(p => p.Name == RealShops.SignOf(sign.Name)));
            Check.True(Ads.Names.Contains(RealShops.SignOf(sign.Name)), $"{sign.Name} is not drawn");
            Check.True(sign.Street == "" || streets.Contains(sign.Street), $"{sign.Name}: there is no {sign.Street}");
        }
    }

    public static void NoShopHasTheNameOfItsTrade()
    {
        var known = Ads.OwnShops.Concat(Ads.OwnServices).Append(PoliceHouse.Sign).Concat(Signs.All.Select(s => RealShops.SignOf(s.Name))).ToHashSet();
        foreach (var p in Town.Value.Pictures.Where(p => p.Name.StartsWith("shop ") || p.Name.StartsWith("sign "))) Check.True(known.Contains(p.Name), $"{p.Name} is nobody's sign");
    }

    public static void MostShopsAreInTheirStreet()
    {
        var layout = OldTown.Plan(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "map.json")));
        var away = Signs.All.Where(s => s.Street != "").Where(s =>
        {
            var p = Town.Value.Pictures.First(p => p.Name == RealShops.SignOf(s.Name));
            var at = new Vector2((p.A.X + p.B.X) / 2f + p.Out.X, (p.A.Z + p.B.Z) / 2f + p.Out.Z);
            return !layout.Squares.Any(q => q.Name == s.Street && Outline.Contains(q.Outline, at)) && !layout.Streets.Any(l => l.Name == s.Street && Vector2.Distance(Streets.Nearest(at, l.Line), at) < l.Width / 2f + 6f);
        }).Select(s => $"{s.Name} ({s.Street})").ToList();
        Check.True(away.Count <= 30, $"{away.Count} away from their street: {string.Join(", ", away)}");
    }

    public static void OurSignsAreOnOurShopsOnly()
    {
        foreach (var name in Ads.OwnShops.Concat(Ads.OwnServices))
        {
            Check.Equal(1, Town.Value.Pictures.Count(p => p.Name == name));
            Check.True(Ads.Names.Contains(name), $"{name} is not drawn");
        }
    }

    private static float Hit(Vector3 from, Vector3 way)
    {
        var nearest = float.MaxValue;
        var solid = Town.Value.Solid;
        for (var i = 0; i + 2 < solid.Count; i += 3)
        {
            Vector3 ab = solid[i + 1] - solid[i], ac = solid[i + 2] - solid[i], p = Vector3.Cross(way, ac);
            var facing = Vector3.Dot(ab, p);
            if (MathF.Abs(facing) < 1e-7f) continue;
            var t = from - solid[i];
            var u = Vector3.Dot(t, p) / facing;
            var q = Vector3.Cross(t, ab);
            var v = Vector3.Dot(way, q) / facing;
            var far = Vector3.Dot(ac, q) / facing;
            if (u >= 0f && v >= 0f && u + v <= 1f && far > 0f) nearest = Math.Min(nearest, far);
        }
        return nearest;
    }
}
