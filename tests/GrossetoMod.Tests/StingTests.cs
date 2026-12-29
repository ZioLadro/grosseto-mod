using System.Text.Json;
using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Sting;

public static class StingTests
{
    private const int Noon = 20 * GameClock.Day + 12 * 60;
    private static readonly Place Rv = new("rv", "RV");
    private static readonly Place Motel = new("motelroom", "Motel");

    private sealed class Output : IStingOutput
    {
        public readonly List<(string[] keys, string[] labels)> Said = new();
        public readonly List<Visit> Booked = new();
        public string Reports = "";
        public bool CanBook = true;
        public int Cleared;
        public readonly List<int> NewNumbers = new();
        public readonly List<int> Lines = new();
        public void NewNumber(int line) => NewNumbers.Add(line);

        public string Say(int line, IReadOnlyList<Line> lines, IReadOnlyList<Choice> choices)
        {
            Lines.Add(line);
            Said.Add((lines.Select(l => l.Key).ToArray(), choices.Select(c => c.Label).ToArray()));
            return string.Join(" ", lines.Select(l => l.Key));
        }

        public void ClearChoices(int line) => Cleared++;
        public void Reported(string clientId, bool police) => Reports += $"{clientId}:{police};";

        public bool Book(Visit order, Place place)
        {
            if (CanBook) Booked.Add(order);
            return CanBook;
        }
    }

    private static Visit Order() => new()
    {
        ClientId = "fedem", ProductId = "ogkush", ProductName = "OG Kush", Quantity = 3, Price = 100,
        ArrivalMinute = Noon + 60, DeadlineMinute = Noon + 60,
    };

    private static Surroundings At(int minute, params Place[] places) =>
        new(minute, Array.Empty<ProductOption>(), places.Length == 0 ? new[] { Rv } : places);

    private static (StingDesk desk, StingState state, Output output) Desk(int seed = 1, StingState? state = null)
    {
        state ??= new StingState { FirstMinute = 0 };
        var output = new Output();
        return (new StingDesk(state, output, new StingRules(), new Random(seed).Next) { Friends = () => 2, TakenNumbers = new[] { "427" } }, state, output);
    }

    public static void TrapsHaveTwoCluesAndHonestMessagesAtMostOne()
    {
        int police = 0, honest = 0, none = 0;
        for (var seed = 0; seed < 5000; seed++)
        {
            var (desk, state, output) = Desk(seed);
            if (!desk.Divert(Order(), Noon)) { none++; continue; }
            var contact = state.Contact!;
            Check.Equal(contact.Clues.Count, contact.Clues.Distinct().Count());
            if (contact.Police)
            {
                police++;
                Check.True(contact.Clues.Count is 2 or 3, "a trap needs two clues");
                Check.Equal(contact.Clues.Contains(Clue.Style), output.Said[0].keys[0].StartsWith("sting."));
            }
            else
            {
                honest++;
                Check.True(contact.Clues.Count <= 1 && contact.Order.Quantity == 3, "too suspicious for an honest client");
            }
            // The buttons are the same: nothing gives the police away.
            Check.Equal("accept,verify,block,ignore", string.Join(",", output.Said[0].labels));
        }
        Check.True(police is > 400 and < 600 && honest is > 180 and < 320, $"{police} traps and {honest} honest out of 5000");
    }

    public static void EveryLineHasAText()
    {
        var texts = Localizer.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Localization", "it.json")));
        foreach (var client in ClientProfile.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "clients.json"))))
            for (var seed = 0; seed < 300; seed++)
            {
                var (desk, _, output) = Desk(seed);
                var order = Order();
                order.ClientId = client.Id;
                if (seed % 2 == 0) order.ArrivalMinute += GameClock.Day;
                if (seed % 3 == 0) desk.ForceTrap(order, Noon); else desk.Divert(order, Noon);
                desk.Choose(StingDesk.Verify, At(Noon));
                desk.Choose(VisitDesk.Accept, At(Noon, Rv, Motel));
                desk.Choose("place:rv", At(Noon, Rv, Motel));
                foreach (var key in output.Said.SelectMany(s => s.keys)) Check.True(texts.ContainsKey(key), $"no text for {key}");
            }
        foreach (var clue in Enum.GetNames<Clue>()) Check.True(texts.ContainsKey("clue." + clue), $"no name for {clue}");
    }

    public static void NoTrapInTheFirstDaysNorRightAfterARaid()
    {
        var state = new StingState();
        var (desk, _, _) = Desk(1, state);
        desk.Tick(Noon);
        Check.Equal(Noon, state.FirstMinute!.Value);
        Check.True(!desk.TrapAllowed(Noon + 5 * GameClock.Day - 1) && desk.TrapAllowed(Noon + 5 * GameClock.Day), "quiet days");
        var later = Noon + 10 * GameClock.Day;
        desk.ForceRaid(Rv, later);
        Check.True(!desk.TrapAllowed(later), "two raids at once");
        desk.RaidDone(0, Array.Empty<LostGoods>(), later);
        Check.True(!desk.TrapAllowed(later + 4 * GameClock.Day - 1) && desk.TrapAllowed(later + 4 * GameClock.Day), "days between raids");
        desk.Friends = () => 1;
        Check.True(!desk.TrapAllowed(later + 4 * GameClock.Day), "a trap with one friend only");
    }

    public static void NobodyCanPretendToBeASavedContact()
    {
        for (var seed = 0; seed < 300; seed++)
        {
            var (desk, state, _) = Desk(seed);
            desk.IsSaved = id => id == "fedem";
            Check.True(!desk.Divert(Order(), Noon) && !desk.ForceTrap(Order(), Noon) && state.Contact == null, "somebody wrote as a saved contact");
        }
    }

    public static void AnHonestClientChangesNumberOnceAWeek()
    {
        var (desk, state, _) = Desk();
        desk.Friends = () => 0;
        var last = -99999;
        var times = 0;
        for (var minute = Noon; minute < Noon + 400 * GameClock.Day; minute += 60)
        {
            if (!desk.Divert(Order(), minute)) continue;
            Check.True(!state.Contact!.Police && minute - last >= 7 * GameClock.Day, "too soon");
            last = minute;
            times++;
            desk.Choose(StingDesk.Ignore, At(minute));
            state = JsonSerializer.Deserialize<StingState>(JsonSerializer.Serialize(state))!;
            desk = Desk(times, state).desk;
            desk.Friends = () => 0;
        }
        Check.True(times > 30, $"only {times} times");
    }

    public static void EveryNewNumberIsNew()
    {
        var (desk, state, output) = Desk();
        var before = "";
        for (var i = 0; i < 3000; i++)
        {
            Check.True(desk.ForceTrap(Order(), Noon + i), "refused");
            var line = state.Lines[state.Contact!.Line];
            Check.True(line.Digits.Length == 3 && line.Digits != "427" && line.Digits != before, $"number {line.Digits}");
            Check.Equal(StingDesk.LineCount, state.Lines.Select((l, n) => l.Digits.Length > 0 ? l.Digits : "-" + n).Distinct().Count());
            // The oldest conversation goes first, and is emptied before the message.
            Check.Equal(i % StingDesk.LineCount, output.NewNumbers[^1]);
            Check.Equal(output.NewNumbers[^1], output.Lines[^1]);
            before = line.Digits;
            desk.Choose(StingDesk.Ignore, At(Noon + i));
        }
    }

    public static void AnOldSaveWithAnOpenConversationGoesOn()
    {
        var old = JsonSerializer.Deserialize<StingState>("{\"Version\":1,\"FirstMinute\":0,\"Contact\":{\"Order\":{\"ClientId\":\"fedem\",\"ArrivalMinute\":99999,\"DeadlineMinute\":99999},\"Police\":true,\"Stranger\":true}}")!;
        var (desk, state, output) = Desk(1, old);
        desk.Choose(VisitDesk.Accept, At(Noon));
        Check.True(state.Raid != null && output.Lines.Single() == 0 && state.Lines.Count == StingDesk.LineCount, "old conversation lost");
    }

    public static void AcceptingATrapPlansARaidThatSurvivesASave()
    {
        var (desk, state, output) = Desk();
        Check.True(desk.ForceTrap(Order(), Noon), "refused");
        desk.Choose(VisitDesk.Accept, At(Noon, Rv, Motel));
        Check.Equal("place:rv,place:motelroom", string.Join(",", output.Said[^1].labels));
        state = JsonSerializer.Deserialize<StingState>(JsonSerializer.Serialize(state))!;
        (desk, _, output) = Desk(2, state);
        desk.Choose("place:motelroom", At(Noon + 30, Rv, Motel));
        Check.Equal("sting.confirmed", output.Said[^1].keys[0]);
        Check.Equal(0, output.Booked.Count);
        var due = state.Raid!.Minute;
        Check.Equal("motelroom", state.Raid.PlaceCode);
        Check.True(due == Noon + 75 && !desk.RaidDue(due - 1) && desk.RaidDue(due), "wrong time");
        // Closing the game before the seizure is saved: the whole raid happens again.
        state = JsonSerializer.Deserialize<StingState>(JsonSerializer.Serialize(state))!;
        (desk, _, _) = Desk(3, state);
        Check.True(desk.RaidDue(due), "raid lost");
        var report = desk.RaidDone(50, new[] { new LostGoods { Name = "A", Units = 2 }, new LostGoods { Name = "A", Units = 3 } }, due);
        Check.True(report.Clues.Count >= 2 && report.Messages.Count == 1 && report.Goods.Single().Units == 5, "report incomplete");
        // And after it is saved it never does.
        state = JsonSerializer.Deserialize<StingState>(JsonSerializer.Serialize(state))!;
        Check.True(!Desk(4, state).desk.RaidDue(due + 10) && state.Report != null, "seized twice");
    }

    private static int HonestSeed()
    {
        for (var seed = 0; ; seed++)
        {
            var (desk, state, _) = Desk(seed);
            if (desk.Divert(Order(), Noon) && !state.Contact!.Police) return seed;
        }
    }

    public static void AnHonestNumberBringsTheClient()
    {
        var (desk, state, output) = Desk(HonestSeed());
        desk.Divert(Order(), Noon);
        desk.Choose(VisitDesk.Accept, At(Noon));
        Check.True(output.Booked.Count == 1 && state.Raid == null && state.Contact == null, "no visit");
        Check.Equal("sting.confirmed", output.Said[^1].keys[0]);
        (desk, _, output) = Desk(HonestSeed());
        output.CanBook = false;
        desk.Divert(Order(), Noon);
        desk.Choose(VisitDesk.Accept, At(Noon));
        Check.Equal("sting.cancelled", output.Said[^1].keys[0]);
    }

    public static void BlockingIgnoringAndSilence()
    {
        var (desk, state, output) = Desk();
        desk.ForceTrap(Order(), Noon);
        desk.Choose(StingDesk.Block, At(Noon));
        desk.Choose(StingDesk.Block, At(Noon));
        Check.Equal("fedem:True;", output.Reports);
        desk.ForceTrap(Order(), Noon);
        desk.Choose(StingDesk.Ignore, At(Noon));
        desk.ForceTrap(Order(), Noon);
        desk.Tick(Noon + 59);
        Check.True(state.Contact != null, "gave up too early");
        desk.Tick(Noon + 60);
        Check.True(state.Contact == null && state.Raid == null && output.Cleared == 3, "ignoring must have no consequence");
        Check.Equal("fedem:True;", output.Reports);
    }

    public static void OneQuestionOnly()
    {
        var (desk, state, output) = Desk();
        desk.ForceTrap(Order(), Noon);
        desk.Choose(StingDesk.Verify, At(Noon));
        desk.Choose(StingDesk.Verify, At(Noon));
        Check.Equal(2, output.Said.Count);
        Check.Equal("accept,block,ignore", string.Join(",", output.Said[1].labels));
        Check.Equal(2, state.Contact!.Messages.Count);
    }

    public static void DivertedRequestsAreNotWrittenByTheClient()
    {
        var state = new ClientsState();
        var profiles = ClientProfile.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "clients.json"))).Where(p => p.Id == "fedem");
        var desk = new VisitDesk(profiles, state, new Silent(), 3, 8, 2, _ => 0);
        Visit? taken = null;
        desk.Divert = (visit, _) => { taken = visit; return true; };
        var now = new Surroundings(Noon, new[] { new ProductOption("ogkush", "OG Kush", "Marijuana", 38) }, new[] { Rv });
        desk.Tick(now, _ => 0.5);
        desk.Tick(now with { Minute = Noon + 200 }, _ => 0.5);
        Check.True(taken != null && state.Visits.Count == 0 && state.NextRequest["fedem"] > Noon + 200, "not diverted");
        Check.True(desk.Book(taken!, Rv) && !desk.Book(taken!, Rv), "booking");
        Check.Equal(VisitStage.Scheduled, state.Visits.Single().Stage);
    }

    private sealed class Silent : IVisitOutput
    {
        public void Say(string clientId, string textKey, object[] args, IReadOnlyList<Choice> choices) => throw new Exception("wrote " + textKey);
        public void ClearChoices(string clientId) { }
        public void AddRelation(string clientId, double change) { }
    }

    public static void RaidNewsRoundTripsAndGarbageIsRefused()
    {
        var sent = new RaidNews { Step = RaidStep.Report, ByCar = true, PlaceCode = "rv", PlaceName = "RV", Report = new RaidReport { Cash = 5, Clues = { Clue.Hurry }, Goods = { new LostGoods { Name = "A", Units = 2 } } } };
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
