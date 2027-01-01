using System.Numerics;
using System.Text.Json;
using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Gang;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Net;

namespace GrossetoMod.Tests;

public static class GangTests
{
    private sealed class Phone : IGangOutput
    {
        public readonly List<string> Said = new();
        public readonly List<(int, int)> Lost = new();
        public void Say(string textKey, object[] args, bool canRefuse) => Said.Add(textKey);
        public void ClearReplies() { }
        public void Weaker(int before, int now) => Lost.Add((before, now));
        public bool BoxIsFree = true;
        public int Prize;
        public bool LeavePrize(int dollars)
        {
            if (BoxIsFree) Prize += dollars;
            return BoxIsFree;
        }
    }

    private static int At(int day, int hour) => day * GameClock.Day + hour * 60;

    private static (GangDesk Desk, Phone Phone) Open(GangState? state = null)
    {
        var phone = new Phone();
        return (new GangDesk(state ?? new GangState(), new GangRules(), phone, new Random(1), () => new[] { new Product("ogkush", "OG Kush") }), phone);
    }

    private static (GangDesk Desk, Phone Phone) Truce()
    {
        var (desk, phone) = Open();
        desk.Sold(60);
        desk.Update(At(5, 12), 0);
        Check.True(desk.Answer(At(5, 22), true), "nobody was waiting");
        return (desk, phone);
    }

    public static void TheGangWritesByDayAndOnlyAfterEnoughSales()
    {
        var (desk, phone) = Open();
        desk.Sold(59);
        desk.Update(At(5, 12), 0);
        Check.Equal(Standing.Unknown, desk.State.Standing);
        desk.Sold(1);
        desk.Update(At(5, 23), 0);
        Check.Equal(0, phone.Said.Count);
        desk.Update(At(6, 9), 0);
        Check.Equal("invite", string.Join(",", phone.Said));
        Check.True(!desk.IsWaiting(At(6, 20)) && desk.IsWaiting(At(6, 21)) && desk.IsWaiting(At(7, 2)) && !desk.IsWaiting(At(7, 3)), "wrong hours");
    }

    public static void NotGoingMeansWarAfterThreeNights()
    {
        var (desk, phone) = Open(new GangState { Sold = 60 });
        desk.Update(At(5, 12), 0);
        Check.True(desk.IsWaiting(At(8, 2)), "the third night is not whole");
        desk.Update(At(8, 2), 0);
        Check.Equal(Standing.Invited, desk.State.Standing);
        desk.Update(At(8, 3), 0);
        Check.Equal(Standing.War, desk.State.Standing);
        Check.Equal("invite,ignored", string.Join(",", phone.Said));
    }

    public static void WhoPaysIsLeftAlone()
    {
        var (desk, phone) = Truce();
        for (var week = 0; week < 3; week++)
        {
            var day = 6 + week * 7;
            desk.Update(At(day, 10), 0);
            var asked = desk.State.Tribute!;
            Check.Equal(10, asked.Units);
            Check.Equal(0, desk.Collect(9));
            Check.Equal(10, desk.Collect(25));
            Check.Equal(0, desk.Collect(25));
            desk.Update(At(day + 6, 23), 0);
            Check.True(desk.State.Tribute == null, "asked twice in a week");
        }
        Check.True(!desk.AmbushReady(At(100, 12)), "an ambush during the truce");
        Check.Equal("invite,tribute,paid,tribute,paid,tribute,paid", string.Join(",", phone.Said));
    }

    public static void WhoDoesNotPayIsWarnedOnce()
    {
        var (desk, phone) = Truce();
        desk.Update(At(6, 10), 0);
        for (var hour = 10; hour < 24 * 5; hour++) desk.Update(At(6, hour), 0);
        Check.Equal(Standing.War, desk.State.Standing);
        Check.Equal("invite,tribute,late,unpaid", string.Join(",", phone.Said));
        Check.Equal(0, desk.Collect(100));
    }

    public static void TheLatePayerIsForgiven()
    {
        var (desk, _) = Truce();
        desk.Update(At(6, 10), 0);
        desk.Update(At(9, 22), 0);
        Check.True(desk.State.Tribute!.Late, "not late");
        Check.Equal(10, desk.Collect(10));
        Check.Equal(Standing.Truce, desk.State.Standing);
    }

    public static void TheTruceCanBeRefusedAndBroken()
    {
        var (desk, phone) = Open(new GangState { Sold = 60 });
        desk.Update(At(5, 12), 0);
        Check.True(!desk.Answer(At(5, 13), false), "answered to nobody");
        Check.True(desk.Answer(At(5, 22), false), "nobody was waiting");
        Check.Equal(Standing.War, desk.State.Standing);
        Check.True(!desk.AmbushReady(At(6, 9)) && !desk.AmbushReady(At(6, 16)) && desk.AmbushReady(At(6, 17)), "the first ambush is not the evening after");
        (desk, phone) = Truce();
        desk.Break(At(6, 12));
        Check.Equal(Standing.War, desk.State.Standing);
        Check.Equal("broken", phone.Said.Last());
    }

    public static void TenAmbushesFinishTheGang()
    {
        var (desk, phone) = Open(new GangState { Standing = Standing.War });
        for (var i = 0; i < 12; i++) desk.AmbushWon();
        Check.Equal(0, desk.State.Influence);
        Check.Equal(10, phone.Lost.Count);
        Check.True(!desk.AmbushReady(At(500, 12)), "a beaten gang still attacks");
        (desk, phone) = Open(new GangState { Standing = Standing.Truce });
        desk.ClientWon();
        Check.Equal(GangState.Most, desk.State.Influence);
    }

    public static void AStrongerGangComesMoreOften()
    {
        var rules = new GangRules();
        Check.Equal(12 * 60, rules.AmbushDelay(1000, 0));
        Check.Equal(24 * 60, rules.AmbushDelay(1000, 1));
        Check.Equal(48 * 60, rules.AmbushDelay(0, 1));
        Check.Equal(40, rules.TributeUnits(10));
        for (var rank = 1; rank <= 10; rank++) Check.True(rules.TributeUnits(rank) >= rules.TributeUnits(rank - 1) && rules.TributeUnits(rank) % 5 == 0, $"rank {rank}");
    }

    public static void NoDeadlineGoesByWhileTheModuleIsOff()
    {
        var (desk, _) = Truce();
        desk.Update(At(6, 10), 0);
        desk.State.PatrolsBack.AddRange(new[] { 0, At(7, 10) });
        desk.State.NextTheft = desk.State.NextPatrol = desk.State.DealerBack = desk.State.NextSale = At(7, 10);
        var left = desk.State.Tribute!.Due - At(6, 10);
        var saved = JsonSerializer.Deserialize<GangState>(JsonSerializer.Serialize(desk.State))!;
        var (again, _) = Open(saved);
        again.Resume(At(20, 10));
        Check.Equal(left, saved.Tribute!.Due - At(20, 10));
        foreach (var later in new[] { saved.PatrolsBack[1], saved.NextTheft, saved.NextPatrol, saved.DealerBack, saved.NextSale }) Check.Equal(At(21, 10), later);
        again.Update(At(20, 10), 0);
        Check.Equal(Standing.Truce, saved.Standing);
    }

    public static void TheAmbushesAreInTheOpenAndAwayFromEverythingElse()
    {
        var town = PoliceTests.Town.Value;
        Check.True(town.Places.Any(p => p.Name == GangPlan.MeetingPlace), "no meeting place");
        var (free, above) = (new Obstacles(town.Solid), OnTheWalls(town));
        Check.True(GangPlan.Ambushes.Count(a => a.OnWalls) > GangPlan.Ambushes.Count * 0.75, "not mostly on the walls");
        var kept = town.Places.Where(p => p.Name.EndsWith(", door") || p.Name.StartsWith("shop") || p.Name == PoliceHouse.PlaceName || p.Name == "Piazza Dante").ToList();
        for (var i = 0; i < GangPlan.Ambushes.Count; i++)
        {
            var (name, at, onWalls) = GangPlan.Ambushes[i];
            Check.True(onWalls == Walls.Value.IsOnTop(at), $"{name}: wrong height");
            Check.True((onWalls ? above : free).Free(at), $"{name}: inside a wall");
            foreach (var place in kept) Check.True(Vector2.Distance(new(place.At.X, place.At.Z), at) > GangPlan.Reach + 5f, $"{name}: at {place.Name}");
            for (var k = i + 1; k < GangPlan.Ambushes.Count; k++) Check.True(Vector2.Distance(at, GangPlan.Ambushes[k].At) > GangPlan.Reach, $"{name}: next to {GangPlan.Ambushes[k].Name}");
        }
    }

    public static void TheWarHasThievesPatrolsAndADealer()
    {
        var (desk, phone) = Truce();
        Check.True(!desk.TheftReady(At(50, 22)) && !desk.PatrolOut(At(50, 22), 0) && desk.DealerAt(At(50, 22)) == null, "no peace in the truce");
        desk.Break(At(6, 12));
        Check.True(!desk.TheftReady(At(6, 23)) && !desk.TheftReady(At(7, 12)) && desk.TheftReady(At(7, 17)), "thefts do not begin between 12 and 24 hours later");
        desk.Stolen(At(7, 12));
        Check.True(!desk.TheftReady(At(7, 23)) && desk.TheftReady(At(8, 17)), "the next theft");
        Check.True(!desk.PatrolOut(At(6, 16), 0) && desk.PatrolOut(At(6, 17), 0) && desk.PatrolOut(At(7, 3), 0) && !desk.PatrolOut(At(7, 4), 0), "wrong hours of the patrol");
        desk.PatrolOver(At(6, 22), 2, false);
        Check.True(!desk.PatrolOut(At(7, 0), 2) && desk.PatrolOut(At(7, 1), 2), "the same men are not back later");
        desk.PatrolOver(At(7, 1), 2, true);
        Check.True(!desk.PatrolOut(At(7, 3), 2) && desk.PatrolOut(At(7, 17), 2), "beaten men are not back the next night");
        Check.True(new[] { 0, 1, 3 }.All(other => desk.PatrolOut(At(7, 1), other)), "the other patrols went home too");
        Check.Equal(975, desk.State.Influence);
        Check.True(desk.DealerAt(At(6, 16)) == null && desk.DealerAt(At(6, 17)) != null && desk.DealerAt(At(7, 3)) != null && desk.DealerAt(At(7, 4)) == null, "wrong hours of the dealer");
        desk.DealerBeaten(At(7, 18));
        Check.Equal(875, desk.State.Influence);
        Check.True(desk.DealerAt(At(7, 19)) == null && desk.DealerAt(At(8, 19)) == null && desk.DealerAt(At(9, 18)) != null, "not away for two days");
        Check.Equal("(1000, 975),(975, 875)", string.Join(",", phone.Lost));
        desk.State.Influence = 0;
        Check.True(!desk.TheftReady(At(500, 22)) && !desk.PatrolOut(At(500, 22), 0) && desk.DealerAt(At(500, 22)) == null, "a beaten gang goes on");
    }

    public static void OneOfThemWritesOnTheWallsAtNight()
    {
        var (desk, _) = Truce();
        Check.True(!desk.WritingReady(At(50, 22)), "in the truce");
        desk.Break(At(6, 12));
        Check.True(!desk.WritingReady(At(7, 0)) && desk.WritingReady(At(8, 22)) && desk.WritingReady(At(9, 0)), "not within two days");
        Check.True(!desk.WritingReady(At(9, 1)) && !desk.WritingReady(At(9, 20)), "wrong hours");
        desk.Wrote(At(8, 22));
        Check.True(!desk.WritingReady(At(9, 21)) && desk.WritingReady(At(10, 22)), "the next one");
        desk.WriterStopped();
        desk.WritingGone(true);
        desk.WritingGone(false);
        Check.Equal(875, desk.State.Influence);
        desk.State.Standing = Standing.Beaten;
        desk.WritingGone(true);
        Check.True(desk.State.Influence == 875 && !desk.WritingReady(At(50, 22)), "after the end");
    }

    public static void AnOldWarGetsItsThievesLater()
    {
        var (desk, _) = Open(new GangState { Standing = Standing.War });
        Check.True(!desk.TheftReady(At(5, 12)), "at once");
        desk.Update(At(5, 12), 0);
        Check.True(!desk.TheftReady(At(5, 23)) && desk.TheftReady(At(6, 17)), "never");
        desk.Update(At(5, 13), 0);
        Check.True(!desk.WritingReady(At(5, 23)) && desk.WritingReady(At(7, 22)), "no writings");
    }

    public static void TheNightTurnsGoodsIntoMoney()
    {
        var size = new Pockets(20, 1000);
        Check.Equal((20, 50), size.At(At(5, 17), 1));
        Check.Equal((2, 1000), size.At(At(6, 4), 1));
        Check.Equal((15, 38), size.At(At(5, 17), 0));
        for (var hour = 17; hour < 28; hour++)
        {
            var (now, later) = (size.At(At(5, 0) + hour * 60, 0.5), size.At(At(5, 0) + (hour + 1) * 60, 0.5));
            Check.True(later.Units < now.Units && later.Cash > now.Cash, $"at {hour}: {now} then {later}");
        }
        // Little by little it comes to the same, more or less.
        var (units, cash) = size.At(At(5, 17), 1);
        var last = At(5, 17);
        for (var minute = last + 30; minute <= At(6, 4); minute += 30)
        {
            var (sold, earned) = size.Sell(units, last, minute);
            if (sold == 0) continue;
            last = minute;
            Check.True(sold >= 0 && sold <= units, "sells what he does not have");
            (units, cash) = (units - sold, cash + earned);
        }
        Check.True(units is >= 1 and <= 4 && cash is > 850 and < 1110, $"{units} units and {cash} dollars");
        Check.Equal((0, 0), size.Sell(0, At(5, 17), At(6, 3)));
        Check.Equal((0, 0), size.Sell(9, At(6, 4), At(6, 17)));
    }

    public static void TheDealerStaysOnTheSameCornerForTheEvening()
    {
        for (var day = 5; day < 5 + GangPlan.Corners.Count * 2; day++)
        {
            Check.Equal(GangPlan.CornerOf(At(day, 17)), GangPlan.CornerOf(At(day + 1, 0)));
            Check.True(GangPlan.CornerOf(At(day, 17)) != GangPlan.CornerOf(At(day + 1, 17)), "the same corner two days running");
        }
    }

    public static void GoodFriendsAreNotTempted()
    {
        Check.Equal(1.0, GangRules.Tempted(null, 1));
        Check.Equal(1.0, GangRules.Tempted(0, 1000));
        Check.Equal(0.0, GangRules.Tempted(0.6, 1000));
        Check.True(GangRules.Tempted(0.4, 1000) is > 0.3 and < 0.35, "lukewarm");
        // The game's own quarter, when the gang is almost finished.
        Check.Equal(0.0, GangRules.Tempted(0.25, 0));
        var (desk, _) = Open(new GangState { Standing = Standing.War });
        Check.Equal<string?>("b", desk.Tempt(new (string, double?)[] { ("a", 0.9), ("b", null), ("c", null) }));
        Check.Equal<string?>(null, desk.Tempt(new (string, double?)[] { ("a", 0.9) }));
        desk.SaleOver(At(5, 18), true);
        Check.True(!desk.SaleReady(At(5, 19)) && desk.SaleReady(At(5, 23)), "sales");
        Check.True(!GangRules.WorthStealing(1, 500, 999) && !GangRules.WorthStealing(2, 199, 999) && !GangRules.WorthStealing(2, 200, 359) && GangRules.WorthStealing(2, 200, 360), "worth stealing");
    }

    private static readonly Lazy<Rampart> Walls = new(() => Rampart.Plan(MapLayout.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "map.json")), OldTown.Scale)));

    /// <summary>What stands on top of the walls, as if that were the ground.</summary>
    private static Obstacles OnTheWalls(MapMesh town) => new(town.Solid.Select(p => p - Vector3.UnitY * Rampart.Height).ToList());

    public static void TheMenAndTheDealerStayOnTheWalls()
    {
        var town = PoliceTests.Town.Value;
        var above = OnTheWalls(town);
        Vector2 At(string name)
        {
            var place = town.Places.FirstOrDefault(p => p.Name == name);
            Check.True(place.Name != null && place.At.Y > Rampart.Height - 0.5f, $"{name} is not on the walls");
            return new Vector2(place.At.X, place.At.Z);
        }
        // All the way round: no long way through the town from one to the next, but for the gate without a vault.
        for (var i = 0; i < GangPlan.Rounds.Count; i++)
        {
            var (from, to) = (At(GangPlan.Rounds[i]), At(GangPlan.Rounds[(i + 1) % GangPlan.Rounds.Count]));
            Check.True(Vector2.Distance(from, to) < 145f, $"{Vector2.Distance(from, to):0} m from {GangPlan.Rounds[i]} to the next");
        }
        foreach (var name in GangPlan.Corners)
        {
            var at = At(name);
            var degrees = town.Places.First(p => p.Name == name).Degrees;
            var way = new Vector2(MathF.Sin(degrees * MathF.PI / 180f), MathF.Cos(degrees * MathF.PI / 180f));
            for (var step = 0f; step < 2f; step += 0.2f) Check.True(above.Free(at + way * step), $"{name}: something in the way");
        }
    }

    public static void EveryMessageHasItsText()
    {
        foreach (var language in new[] { "it", "en" })
        {
            var texts = JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Localization", language + ".json")))!;
            foreach (var key in new[] { "invite", "ignored", "unpaid", "broken", "tribute", "late", "paid", "hello", "yes", "no", "yes.reply", "no.reply", "stop", "stop.reply", "ambush", "meet", "influence", "sign", "patrol", "theft", "writing", "sold", "dealer", "dealer.hello", "dealer.sale", "duel", "duel.lost", "duel.hello", "duel.start", "duel.reply", "duel.half", "farewell", "over", "prize", "mission", "mission.about", "mission.go", "mission.fight" })
                Check.True(texts.ContainsKey("gang." + key), $"{language}: gang.{key}");
            foreach (var key in new[] { "none", "some", "all" }) Check.True(texts.ContainsKey("dude.robbed." + key), $"{language}: dude.robbed.{key}");
        }
    }

    public static void WithNothingLeftTheBossWantsToEndIt()
    {
        var (desk, phone) = Open(new GangState { Standing = Standing.War, Influence = 60, NextTheft = 1 });
        desk.AmbushWon();
        desk.Update(At(5, 2), 0);
        Check.Equal(Standing.War, desk.State.Standing);
        desk.Update(At(5, 9), 0);
        Check.Equal("Showdown duel", $"{desk.State.Standing} {string.Join(",", phone.Said)}");
        Check.True(!desk.DuelReady(At(5, 20)) && desk.DuelReady(At(5, 21)) && desk.DuelReady(At(6, 2)) && !desk.DuelReady(At(6, 3)), "wrong hours");
        // Meanwhile the town is quiet, and there is nothing to agree on.
        Check.True(!desk.AmbushReady(At(9, 22)) && !desk.PatrolOut(At(9, 22), 0) && !desk.TheftReady(At(9, 22)) && desk.DealerAt(At(9, 22)) == null, "the war goes on");
        Check.True(!desk.Answer(At(5, 22), true) && desk.State.Standing == Standing.Showdown, "a truce at the last moment");
    }

    public static void AFightThatIsLostCanBeTriedAgain()
    {
        var (desk, phone) = Open(new GangState { Standing = Standing.Showdown });
        for (var night = 5; night < 9; night++)
        {
            Check.True(desk.DuelReady(At(night, 23)), "he is not there");
            desk.DuelOver(At(night, 23), false);
            Check.True(!desk.DuelReady(At(night + 1, 1)) && desk.DuelReady(At(night + 1, 21)), "not the next night");
        }
        Check.Equal(4, phone.Said.Count(s => s == "duel.lost"));
        desk.DuelOver(At(9, 23), true);
        Check.Equal(Standing.Beaten, desk.State.Standing);
    }

    public static void TheGangIsGoneForEverAndPaysOnce()
    {
        var (desk, phone) = Open(new GangState { Standing = Standing.Showdown, Influence = 0, Sold = 500 });
        desk.DuelOver(At(5, 23), true);
        desk.Update(At(5, 23), 0);
        phone.BoxIsFree = false;
        desk.Update(At(6, 9), 0);
        Check.Equal(0, phone.Said.Count);
        phone.BoxIsFree = true;
        // Also after a save and a load.
        var saved = JsonSerializer.Deserialize<GangState>(JsonSerializer.Serialize(desk.State))!;
        var again = new GangDesk(saved, new GangRules(), phone, new Random(1), () => new[] { new Product("ogkush", "OG Kush") });
        for (var day = 6; day < 40; day++)
            for (var hour = 0; hour < 24; hour++)
            {
                var now = At(day, hour);
                again.Update(now, 5);
                again.ClientWon();
                Check.True(!again.IsWaiting(now) && !again.AmbushReady(now) && !again.TheftReady(now) && !again.PatrolOut(now, 0) && again.DealerAt(now) == null, "somebody is still there");
            }
        Check.Equal("farewell 5000 Beaten", $"{string.Join(",", phone.Said)} {phone.Prize} {again.State.Standing}");
    }

    public static void TheNewsTravel()
    {
        Check.True(GangNews.TryDecode(new GangNews { Standing = Standing.War, Influence = 900, Before = 1000 }.Encode(), out var news) && news.Before == 1000, "lost");
        Check.True(!GangNews.TryDecode(new GangNews { Influence = 2000 }.Encode(), out _), "too strong");
        Check.True(!GangNews.TryDecode(new GangNews { Standing = (Standing)9 }.Encode(), out _), "unknown standing");
        Check.True(GangNews.TryDecode(new GangNews { Dealer = 0 }.Encode(), out _) && !GangNews.TryDecode(new GangNews { Dealer = 99 }.Encode(), out _), "corner");
        Check.True(!GangNews.TryDecode(new GangNews { Before = -1 }.Encode(), out _), "before");
        Check.True(GangAsk.TryDecode(new GangAsk { Pays = false }.Encode(), out var ask) && ask.Pays == false, "answer");
        Check.True(!GangAsk.TryDecode(new byte[] { 1, 2 }, out _), "noise");
    }
}
