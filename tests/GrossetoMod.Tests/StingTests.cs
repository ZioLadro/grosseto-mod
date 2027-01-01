using System.Text.Json;
using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Police;
using GrossetoMod.Core.Sting;

public static class StingTests
{
    private const int Noon = 20 * GameClock.Day + 12 * 60;
    private static readonly Place Motel = new("motelroom", "Motel");

    private static StingState Copy(StingState state) => JsonSerializer.Deserialize<StingState>(JsonSerializer.Serialize(state))!;

    public static void ARaidSurvivesASaveAndHappensOnce()
    {
        var state = new StingState();
        var desk = new StingDesk(state, 4);
        Check.True(desk.RaidAllowed(Noon), "the first one");
        desk.PlanRaid(Motel, Noon + 90, new[] { Cause.Visit });
        Check.True(!desk.RaidAllowed(Noon) && !desk.RaidDue(Noon + 89) && desk.RaidDue(Noon + 90), "wrong time");
        // Closing the game before the seizure is saved: the whole raid happens again.
        state = Copy(state);
        desk = new StingDesk(state, 4);
        Check.True(desk.RaidDue(Noon + 90), "raid lost");
        var report = desk.RaidDone(50, new[] { new LostGoods { Name = "A", Units = 2 }, new LostGoods { Name = "A", Units = 3 } }, Noon + 90);
        Check.True(report.Causes.Single() == Cause.Visit && report.Goods.Single().Units == 5 && report.Cash == 50, "report incomplete");
        // And after it is saved it never does.
        state = Copy(state);
        desk = new StingDesk(state, 4);
        Check.True(!desk.RaidDue(Noon + 100) && state.Report != null, "seized twice");
        Check.True(!desk.RaidAllowed(Noon + 90 + 4 * GameClock.Day - 1) && desk.RaidAllowed(Noon + 90 + 4 * GameClock.Day), "days between raids");
        desk.LeastDays = 7;
        Check.True(!desk.RaidAllowed(Noon + 90 + 7 * GameClock.Day - 1) && desk.RaidAllowed(Noon + 90 + 7 * GameClock.Day), "the longest wait counts");
    }

    public static void ALateRaidIsForgotten()
    {
        var state = new StingState();
        var desk = new StingDesk(state, 4);
        desk.PlanRaid(Motel, Noon, new[] { Cause.Shots });
        desk.Tick(Noon + 2 * GameClock.Day);
        Check.True(state.Raid != null, "too early");
        desk.Tick(Noon + 2 * GameClock.Day + 1);
        Check.True(state.Raid == null, "never");
    }

    public static void OldSavesWithTrapsAreRead()
    {
        const string Trap = "{\"Version\":1,\"FirstMinute\":0,\"LastRaidMinute\":77,\"Contact\":{\"Order\":{\"ClientId\":\"fedem\"},\"Police\":true},\"Lines\":[{\"Digits\":\"123\"}],\"NewNumbers\":{\"gg\":5},\"Raid\":{\"PlaceCode\":\"rv\",\"Minute\":9,\"Clues\":[1,2],\"Messages\":[\"a\"]},\"Report\":{\"PlaceName\":\"RV\",\"Cash\":5,\"Clues\":[1]}}";
        var state = JsonSerializer.Deserialize<StingState>(Trap)!;
        Check.True(new StingDesk(state, 4).RaidDue(10) == false && state.Raid == null, "the raid of an old trap still comes");
        Check.Equal("77 5", $"{state.LastRaidMinute} {state.Report!.Cash}");
    }

    public static void RaidNewsRoundTripsAndGarbageIsRefused()
    {
        var sent = new RaidNews { Step = RaidStep.Report, ByCar = true, PlaceCode = "rv", PlaceName = "RV", Report = new RaidReport { Cash = 5, Causes = { Cause.Shots }, Goods = { new LostGoods { Name = "A", Units = 2 } } } };
        Check.True(RaidNews.TryDecode(sent.Encode(), out var read) && read.ByCar && read.Report!.Cash == 5 && read.Report.Goods[0].Units == 2, "unreadable");
        foreach (var bad in new[] { "", "null", "{}", "{\"Step\":3}", "{\"Step\":3,\"Report\":{\"Goods\":[null]}}", "{\"Step\":1,\"PlaceCode\":null}" })
            Check.True(!RaidNews.TryDecode(System.Text.Encoding.UTF8.GetBytes(bad), out _), $"accepted {bad}");
    }

    public static void SeizureTakesTheRightShare()
    {
        Check.Equal("7", string.Join(",", Seizure.Goods(new[] { (1, 10) }, 0.7)));
        Check.Equal("0,0", string.Join(",", Seizure.Goods(new[] { (0, 3), (5, 0) }, 0.7)));
        Check.Equal("1,0,1", string.Join(",", Seizure.Goods(new[] { (1, 1), (1, 1), (1, 1) }, 0.7)));
        var random = new Random(5);
        for (var round = 0; round < 2000; round++)
        {
            var stacks = Enumerable.Range(0, 1 + random.Next(12)).Select(_ => (new[] { 1, 5, 20 }[random.Next(3)], 1 + random.Next(20))).ToList();
            var taken = Seizure.Goods(stacks, 0.7);
            var total = stacks.Sum(s => s.Item1 * s.Item2);
            var lost = stacks.Select((s, i) => s.Item1 * taken[i]).Sum();
            Check.True(taken.Select((t, i) => t >= 0 && t <= stacks[i].Item2).All(ok => ok), "more than there is");
            Check.True(Math.Abs(lost - total * 0.7) <= 20, $"{lost} of {total}");
        }
        Check.Equal(50, Seizure.Cash(101.5, 0.5));
        Check.Equal(0, Seizure.Cash(1, 0.5));
    }
}
