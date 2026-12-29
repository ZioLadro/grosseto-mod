using System.Text.Json;
using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Net;

public static class ClientTests
{
    private const int Noon = 5 * GameClock.Day + 12 * 60;

    private static readonly ProductOption Weed = new("ogkush", "OG Kush", "Marijuana", 38);
    private static readonly ProductOption Meth = new("meth", "Meth", "Methamphetamine", 70);
    private static readonly Place Rv = new("rv", "RV");
    private static readonly Place Motel = new("motelroom", "Motel");

    private sealed class Output : IVisitOutput
    {
        public readonly List<(string key, object[] args, string[] labels)> Said = new();
        public readonly List<string> Clients = new();
        public double Relation;
        public int Cleared;

        public void Say(string clientId, string textKey, object[] args, IReadOnlyList<Choice> choices)
        {
            Said.Add((textKey, args, choices.Select(c => c.Label).ToArray()));
            Clients.Add(clientId);
        }

        public void ClearChoices(string clientId) => Cleared++;
        public void AddRelation(string clientId, double change) => Relation += change;
        public string Last => Said[^1].key;
    }

    private static List<ClientProfile> Profiles() =>
        ClientProfile.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "clients.json")));

    private static (VisitDesk desk, ClientsState state, Output output) Desk(ClientsState? state = null, Func<int, int>? random = null, string? only = null)
    {
        state ??= new ClientsState();
        var output = new Output();
        return (new VisitDesk(Profiles().Where(p => only == null || p.Id == only), state, output, 3, 8, 2, random ?? (_ => 0)), state, output);
    }

    private static Surroundings At(int minute, params Place[] places) =>
        new(minute, new[] { Meth, Weed }, places.Length == 0 ? new[] { Rv } : places);

    public static void FullVisitImprovesTheRelation()
    {
        var (desk, state, output) = Desk();
        Check.True(desk.Force("fedem", At(Noon)), "request refused");
        var visit = desk.VisitOf("fedem")!;
        var sold = new List<(string, int)>();
        desk.UnitsSold = (client, units) => sold.Add((client, units));
        Check.Equal("ogkush", visit.ProductId);
        Check.Equal("accept,price,later,reject", string.Join(",", output.Said[0].labels));
        desk.Choose("fedem", VisitDesk.Accept, At(Noon + 5));
        Check.Equal(VisitStage.Scheduled, visit.Stage);
        Check.Equal(visit.ArrivalMinute, visit.ActualArrivalMinute);
        desk.Arrived("fedem", visit.ActualArrivalMinute);
        Check.Equal(visit.ActualArrivalMinute + 90, visit.DeadlineMinute);
        desk.Sold("fedem", 2);
        Check.Equal(0, state.Visits.Count);
        Check.True(output.Relation > 0 && output.Last == "sold", "sale not rewarded");
        desk.Sold("fedem", 2);
        Check.True(sold.Count == 1 && sold[0] == ("fedem", visit.Quantity), "units not counted once");
        Check.Equal(4, output.Said.Count);
    }

    public static void AVisitToALostPlaceIsCancelled()
    {
        foreach (var arrived in new[] { false, true })
        {
            var (desk, state, output) = Desk(only: "fedem");
            desk.Force("fedem", At(Noon));
            desk.Choose("fedem", VisitDesk.Accept, At(Noon + 5));
            var visit = desk.VisitOf("fedem")!;
            if (arrived) desk.Arrived("fedem", visit.ActualArrivalMinute);
            desk.Tick(At(visit.ActualArrivalMinute), _ => 0.5);
            Check.Equal(1, state.Visits.Count);
            desk.Tick(At(visit.ActualArrivalMinute, Motel), _ => 0.5);
            Check.True(state.Visits.Count == 0 && output.Last == "cancelled" && output.Relation == 0, "still coming");
        }
    }

    public static void PriceAndTimeCanBeDiscussedOnce()
    {
        var (desk, _, output) = Desk();
        desk.Force("fedem", At(Noon));
        var visit = desk.VisitOf("fedem")!;
        var price = visit.Price;
        desk.Choose("fedem", VisitDesk.HigherPrice, At(Noon));
        Check.True(visit.Price > price && visit.Price <= visit.MarketValue * 1.2, "price out of range");
        price = visit.Price;
        desk.Choose("fedem", VisitDesk.HigherPrice, At(Noon));
        Check.Equal(price, visit.Price);
        var arrival = visit.ArrivalMinute;
        desk.Choose("fedem", VisitDesk.LaterTime, At(Noon));
        Check.Equal(arrival + 180, visit.ArrivalMinute);
        Check.Equal("accept,reject", string.Join(",", output.Said[^1].labels));
    }

    public static void SeveralPlacesMustBeChosen()
    {
        var (desk, _, output) = Desk();
        desk.Force("fedem", At(Noon, Rv, Motel));
        desk.Choose("fedem", VisitDesk.Accept, At(Noon, Rv, Motel));
        Check.Equal("place:rv,place:motelroom", string.Join(",", output.Said[^1].labels));
        desk.Choose("fedem", "place:sold", At(Noon, Rv, Motel));
        Check.Equal(VisitStage.ChoosingPlace, desk.VisitOf("fedem")!.Stage);
        desk.Choose("fedem", "place:motelroom", At(Noon, Rv, Motel));
        Check.Equal("motelroom", desk.VisitOf("fedem")!.PlaceCode);
    }

    public static void WaitingInVainOffends()
    {
        var (desk, state, output) = Desk();
        desk.Force("fedem", At(Noon));
        desk.Choose("fedem", VisitDesk.Accept, At(Noon));
        var arrival = desk.VisitOf("fedem")!.ActualArrivalMinute;
        desk.Arrived("fedem", arrival);
        desk.Tick(At(arrival + 89), _ => 0.5);
        Check.Equal(1, state.Visits.Count);
        desk.Tick(At(arrival + 90), _ => 0.5);
        Check.Equal("stoodUp", output.Last);
        Check.True(output.Relation < 0 && state.Visits.Count == 0, "not offended");
    }

    public static void ASlowWalkDoesNotOffend()
    {
        var (desk, _, output) = Desk(only: "gyallus");
        desk.Force("gyallus", At(Noon));
        desk.Choose("gyallus", VisitDesk.Accept, At(Noon + 55));
        var visit = desk.VisitOf("gyallus")!;
        Check.Equal(Noon + 100, visit.ArrivalMinute);
        for (var late = 0; late <= 75; late++) desk.Tick(At(visit.ActualArrivalMinute + late), _ => 0.5);
        desk.Arrived("gyallus", visit.ActualArrivalMinute + 75);
        Check.Equal("door", output.Last);
        desk.Tick(At(visit.ActualArrivalMinute + 75 + 59), _ => 0.5);
        Check.Equal("door", output.Last);
    }

    public static void SleepingThroughAVisitOffends()
    {
        var (desk, _, output) = Desk();
        desk.Force("fedem", At(Noon));
        desk.Choose("fedem", VisitDesk.Accept, At(Noon));
        desk.Tick(At(Noon + GameClock.Day), _ => 0.5);
        Check.Equal("stoodUp", output.Last);
    }

    public static void UnansweredRequestsLapseWithoutPenalty()
    {
        var (desk, state, output) = Desk();
        desk.Force("fedem", At(Noon));
        desk.Tick(At(Noon + 60), _ => 0.5);
        Check.Equal("noAnswer", output.Last);
        Check.Equal(1, output.Cleared);
        Check.Equal(0.0, output.Relation);
        Check.Equal(0, state.Visits.Count);
    }

    public static void RequestsRespectHoursAndLimits()
    {
        var random = new Random(3);
        var (desk, state, output) = Desk(random: random.Next, only: "fedem");
        var requests = 0;
        for (var minute = 0; minute < 28 * GameClock.Day; minute++)
        {
            var before = output.Said.Count;
            desk.Tick(At(minute), _ => 0.5);
            for (var i = before; i < output.Said.Count; i++)
            {
                if (!output.Said[i].key.StartsWith("offer")) continue;
                requests++;
                var time = minute % GameClock.Day;
                Check.True(time is >= 540 and <= 1140, $"message at {GameClock.Format(minute)}");
                var arrival = state.Visits[0].ArrivalMinute % GameClock.Day;
                Check.True(arrival is >= 540 and <= 1200, $"visit at {GameClock.Format(arrival)}");
            }
            Check.True(state.Visits.Count <= 3 && state.RequestsThatDay <= 8, "limits exceeded");
        }
        // Three a week over four weeks, give or take.
        Check.True(requests is >= 8 and <= 16, $"{requests} requests in four weeks");
    }

    public static void NothingToSellOrNowhereToGoMeansNoRequest()
    {
        var (desk, _, _) = Desk();
        Check.True(!desk.Force("fedem", new Surroundings(Noon, Array.Empty<ProductOption>(), new[] { Rv })), "no products");
        Check.True(!desk.Force("fedem", new Surroundings(Noon, new[] { Weed }, Array.Empty<Place>())), "no places");
    }

    public static void StateSurvivesSaving()
    {
        var (desk, state, _) = Desk();
        desk.Force("fedem", At(Noon));
        desk.Choose("fedem", VisitDesk.Accept, At(Noon));
        var loaded = JsonSerializer.Deserialize<ClientsState>(JsonSerializer.Serialize(state))!;
        var (again, _, output) = Desk(loaded);
        again.Arrived("fedem", loaded.Visits[0].ActualArrivalMinute);
        again.Sold("fedem", 4);
        Check.Equal("sold", output.Last);
    }

    public static void HandoverUsesExactPackages()
    {
        var stacks = new[] { new PackageStack(5, 1, 3), new PackageStack(1, 4, 2), new PackageStack(1, 9, 0) };
        Check.Equal("0,3,0", string.Join(",", HandoverPlan.Find(stacks, 3, 2)!));
        Check.Equal("1,2,0", string.Join(",", HandoverPlan.Find(stacks, 7, 2)!));
        Check.True(HandoverPlan.Find(stacks, 10, 2) == null, "bad quality accepted");
        Check.True(HandoverPlan.Find(new[] { new PackageStack(5, 3, 4) }, 3, 2) == null, "package split");
        // Greedy alone would take the 5 and fail.
        Check.Equal("0,3", string.Join(",", HandoverPlan.Find(new[] { new PackageStack(5, 1, 2), new PackageStack(2, 3, 2) }, 6, 2)!));
    }

    private static (VisitDesk desk, SaleDesk sales, Output output, int token) AtTheDoor()
    {
        var (desk, _, output) = Desk();
        desk.Force("fedem", At(Noon));
        desk.Choose("fedem", VisitDesk.Accept, At(Noon));
        desk.Arrived("fedem", Noon + 60);
        return (desk, new SaleDesk(desk), output, desk.VisitOf("fedem")!.DeadlineMinute);
    }

    private static DealMessage Deal(DealStep step, int token, int quality = 2) => new() { Step = step, ClientId = "fedem", Token = token, Quality = quality };

    public static void OnlyOnePlayerSellsToAClient()
    {
        var (desk, sales, output, token) = AtTheDoor();
        Check.Equal(DealStep.Granted, sales.Handle(7, Deal(DealStep.Ask, token), 0)!.Value);
        Check.Equal(DealStep.Refused, sales.Handle(SaleDesk.Host, Deal(DealStep.Ask, token), 1)!.Value);
        // Neither the other player's reports nor a refusal can touch the deal.
        sales.Handle(8, Deal(DealStep.Done, token), 1);
        sales.Handle(8, Deal(DealStep.SendAway, token), 1);
        sales.Handle(8, Deal(DealStep.GivenUp, token), 1);
        Check.True(sales.IsHeld("fedem", 1) && desk.VisitOf("fedem") != null, "the deal was stolen");
        sales.Handle(7, Deal(DealStep.Done, token), 2);
        Check.Equal("sold", output.Last);
        sales.Handle(7, Deal(DealStep.Done, token), 2);
        Check.Equal(1, output.Said.Count(s => s.key == "sold"));
        Check.Equal(DealStep.Refused, sales.Handle(8, Deal(DealStep.Ask, token), 3)!.Value);
    }

    public static void AVanishedPlayerDoesNotBlockTheClient()
    {
        var (desk, sales, output, token) = AtTheDoor();
        var clock = 0.0;
        desk.Busy = id => sales.IsHeld(id, clock);
        sales.Handle(7, Deal(DealStep.Ask, token), clock);
        desk.Tick(At(token + 5), _ => 0.5);
        Check.Equal("door", output.Last);
        clock = SaleDesk.HoldSeconds;
        Check.Equal(DealStep.Granted, sales.Handle(8, Deal(DealStep.Ask, token), clock)!.Value);
        sales.Handle(8, Deal(DealStep.GivenUp, token), clock);
        desk.Tick(At(token + 6), _ => 0.5);
        Check.Equal("stoodUp", output.Last);
    }

    public static void OldVisitsCannotBeSold()
    {
        var (desk, sales, output, token) = AtTheDoor();
        Check.Equal(DealStep.Refused, sales.Handle(7, Deal(DealStep.Ask, token - 1), 0)!.Value);
        sales.Handle(7, Deal(DealStep.SendAway, token - 1), 0);
        Check.True(desk.VisitOf("fedem") != null, "sent away by an old message");
        sales.Handle(7, Deal(DealStep.SendAway, token), 0);
        Check.Equal("sentAway", output.Last);
    }

    public static void DoorMessagesRoundTripAndGarbageIsRefused()
    {
        var (desk, _, _, token) = AtTheDoor();
        var state = new DoorState { Doors = { DoorVisit.From(desk.VisitOf("fedem")!) }, Saved = { "gg" }, Lines = { "123", "" } };
        Check.True(DoorState.TryDecode(state.Encode(), out var read), "state unreadable");
        Check.Equal(token, read.At("fedem")!.Token);
        Check.Equal("OG Kush", read.At("fedem")!.ProductName);
        Check.Equal("gg 123,", $"{read.Saved.Single()} {string.Join(",", read.Lines)}");
        Check.True(DealMessage.TryDecode(Deal(DealStep.Done, 5, 3).Encode(), out var deal) && deal is { Step: DealStep.Done, Token: 5, Quality: 3 }, "deal unreadable");
        foreach (var bad in new[] { "", "null", "{", "[]", "{\"Doors\":null}", "{\"Lines\":null}", "{\"Saved\":[null]}", "{\"Doors\":[null]}", "{\"Doors\":[{\"ClientId\":\"x\",\"Quantity\":-1}]}" })
            Check.True(!DoorState.TryDecode(System.Text.Encoding.UTF8.GetBytes(bad), out _), $"accepted state {bad}");
        foreach (var bad in new[] { "", "null", "{}", "{\"Step\":99}", "{\"Step\":1,\"ClientId\":null}" })
            Check.True(!DealMessage.TryDecode(System.Text.Encoding.UTF8.GetBytes(bad), out _), $"accepted deal {bad}");
    }

    public static void EveryClientGetsATurn()
    {
        var random = new Random(5);
        var (desk, state, output) = Desk(random: random.Next);
        for (var minute = 0; minute < 28 * GameClock.Day; minute++)
        {
            desk.Tick(At(minute), _ => 0.5);
            Check.True(state.Visits.Count <= 3 && state.RequestsThatDay <= 8, "limits exceeded");
            Check.Equal(state.Visits.Count, state.Visits.Select(v => v.ClientId).Distinct().Count());
        }
        foreach (var profile in Profiles())
        {
            var offers = output.Said.Where((said, n) => said.key.StartsWith("offer") && output.Clients[n] == profile.Id).Count();
            Check.True(offers >= 2, $"{profile.Id} wrote only {offers} times in four weeks");
        }
    }

    public static void TwoVisitsDoNotMix()
    {
        var (desk, state, output) = Desk();
        desk.Force("fedem", At(Noon));
        desk.Force("gg", At(Noon));
        Check.Equal("ogkush", desk.VisitOf("fedem")!.ProductId);
        Check.Equal("meth", desk.VisitOf("gg")!.ProductId);
        desk.Choose("gg", VisitDesk.Accept, At(Noon));
        Check.Equal(VisitStage.Offered, desk.VisitOf("fedem")!.Stage);
        desk.Arrived("gg", Noon + 60);
        desk.Sold("gg", 2);
        Check.Equal("gg", output.Clients[^1]);
        Check.Equal("fedem", string.Join(",", state.Visits.Select(v => v.ClientId)));
    }

    public static void ZladroHagglesUpToTheMarketPrice()
    {
        var (desk, _, output) = Desk();
        desk.Force("zladro", At(Noon));
        var visit = desk.VisitOf("zladro")!;
        var first = visit.Price;
        for (var i = 0; i < 5; i++) desk.Choose("zladro", VisitDesk.HigherPrice, At(Noon));
        Check.Equal(4, output.Said.Count);
        Check.True(visit.Price >= first * 1.2 && visit.Price <= visit.MarketValue, $"{first} became {visit.Price} of {visit.MarketValue}");
        Check.True(!output.Said[^1].labels.Contains(VisitDesk.HigherPrice), "still haggling");
    }

    public static void ClientsMissingFromTheSaveDoNotWrite()
    {
        var random = new Random(3);
        var (desk, _, output) = Desk(random: random.Next);
        for (var minute = 0; minute < 14 * GameClock.Day; minute += 5) desk.Tick(At(minute), id => id == "fedem" ? 0.5 : null);
        Check.True(output.Clients.Count > 0 && output.Clients.All(c => c == "fedem"), "a missing client wrote");
    }

    public static void EveryClientHasEveryText()
    {
        var messages = new Dictionary<string, int> { ["where"] = 0, ["confirmed"] = 2, ["door"] = 1, ["sold"] = 0, ["sentAway"] = 0, ["stoodUp"] = 0, ["cancelled"] = 0, ["rejected"] = 0, ["noAnswer"] = 0 };
        foreach (var offer in new[] { "offer1", "offer2", "offer3", "priceYes", "priceNo", "laterYes" })
            messages[offer + ".today"] = messages[offer + ".tomorrow"] = 4;
        foreach (var language in new[] { "it", "en" })
        {
            var texts = Localizer.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Localization", language + ".json")));
            foreach (var profile in Profiles())
            foreach (var (key, values) in messages.Concat(Enumerable.Range(2, profile.PriceRounds - 1)
                .SelectMany(n => new[] { $"priceYes{n}.today", $"priceYes{n}.tomorrow" }).Select(k => KeyValuePair.Create(k, 4))))
            {
                Check.True(texts.TryGetValue($"{profile.Id}.{key}", out var text), $"{language}: missing {profile.Id}.{key}");
                for (var i = 0; i < 4; i++)
                    Check.True(text!.Contains($"{{{i}}}") == i < values, $"{language}: {profile.Id}.{key}, wrong use of {{{i}}}");
            }
        }
    }

    public static void NoTextGivesTheClientAway()
    {
        // From an unknown number the name would spoil the guessing.
        foreach (var language in new[] { "it", "en" })
        {
            var texts = Localizer.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Localization", language + ".json")));
            foreach (var profile in Profiles())
            foreach (var (key, text) in texts.Where(t => t.Key.StartsWith(profile.Id + ".") && t.Key != profile.Id + ".introduce"))
                Check.True(!System.Text.RegularExpressions.Regex.IsMatch(text, $@"\b{profile.Id}\b", System.Text.RegularExpressions.RegexOptions.IgnoreCase), $"{language}: {key} tells the name");
            foreach (var profile in Profiles())
            {
                Check.True(texts[profile.Id + ".introduce"].Contains(profile.Id, StringComparison.OrdinalIgnoreCase), $"{language}: {profile.Id} never says who they are");
                foreach (var news in Enum.GetNames<RelationNews>()) Check.True(texts.ContainsKey($"{profile.Id}.{news.ToLowerInvariant()}"), $"{language}: {profile.Id} has no {news}");
                Check.True(texts[profile.Id + ".newNumber"].Contains("{0}"), $"{language}: {profile.Id} does not say the usual number");
            }
        }
    }

    public static void TwentyClientsAsPlanned() => Check.Equal(
        "b8,bacco,bistecca,blackmouth,ciaccino,cinghio,contessa,dude,fedem,gg,gyallus,horseman,lampo,morellino,nebbia,spigola,tordo,tramontana,zanzara,zladro",
        string.Join(",", Profiles().Select(p => p.Id).OrderBy(id => id, StringComparer.Ordinal)));

    public static void EveryClientCanBeReachedThroughIntroductions()
    {
        var profiles = Profiles();
        var known = profiles.Where(p => p.IntroducedBy == "").Select(p => p.Id).ToHashSet();
        Check.Equal("ciaccino,fedem,gg", string.Join(",", known.Order()));
        while (profiles.Any(p => known.Contains(p.IntroducedBy) && known.Add(p.Id))) { }
        Check.Equal(profiles.Count, known.Count);
    }

    public static void HashIsAskedForMostOfTheTime()
    {
        var taste = new HashTaste(0.7, 0.15);
        Check.Equal(700, Enumerable.Range(0, 1000).Count(i => taste.Choose(true, true, i / 1000.0) == true));
        Check.True(taste.Choose(true, false, 0) == null && taste.Choose(false, true, 0) == null, "a choice between one thing only");
        Check.True(HashTaste.None.Choose(true, true, 0) == null, "a choice without a taste");
    }

    public static void HashIsPaidMoreOnce()
    {
        var taste = new HashTaste(1, 0.15);
        Check.Equal("185 215 40 100", FormattableString.Invariant($"{taste.Payment(185, false)} {taste.Payment(185, true)} {taste.Payment(35, true)} {HashTaste.None.Payment(100, true)}"));
        // Home visits: the price, and what a client can be talked into, start from the same value.
        foreach (var (hash, value) in new[] { (false, 100.0), (true, 115.0) })
        {
            var (desk, state, _) = Desk(only: "fedem");
            desk.Taste = taste;
            desk.Force("fedem", new Surroundings(Noon, new[] { new ProductOption("a", "A", "Marijuana", 100, hash) }, new[] { Rv }));
            var visit = state.Visits.Single();
            var factor = Profiles().First(p => p.Id == "fedem").PriceFactor;
            Check.Equal(value, Math.Round(visit.MarketValue / visit.Quantity, 3));
            Check.Equal((int)Math.Round(value * factor * visit.Quantity), visit.Price);
        }
    }

    private static readonly Lazy<MapMesh> Town = new(() => OldTown.Build(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "map.json"))));

    public static void EveryClientHasADoorOfTheirOwn()
    {
        var homes = TownHomes.Assign(Town.Value, Profiles());
        Check.Equal(20, homes.Count);
        foreach (var (id, door) in homes)
        {
            Check.True(Math.Abs(door.At.Y) < 0.01f && Math.Abs(door.Out.Length() - 1f) < 0.01f, $"{id}: door at {door.At}, out {door.Out}");
            Check.True(System.Numerics.Vector3.Distance(door.Street, door.At) < 15f, $"{id}: the door is not on a street");
            Check.True(homes.All(h => h.Key == id || System.Numerics.Vector3.Distance(h.Value.At, door.At) > 3f), $"{id} shares a doorstep");
            var near = Town.Value.Places.First(p => p.Name == Profiles().First(c => c.Id == id).Home);
            Check.True(System.Numerics.Vector3.Distance(near.At, door.At) < 60f, $"{id} lives {System.Numerics.Vector3.Distance(near.At, door.At):0} m away from {near.Name}");
        }
    }

    public static void EveryRoundGoesToKnownPlacesInOrder()
    {
        var places = Town.Value.Places.Select(p => p.Name).ToHashSet();
        foreach (var profile in Profiles())
        {
            // Minutes after leaving home, so that nights are not a special case.
            int After(int hhmm) => (GameClock.Absolute(1, hhmm) - GameClock.Absolute(0, profile.LeavesHome)) % GameClock.Day;
            for (var i = 0; i < profile.Stops.Length; i++)
            {
                Check.True(places.Contains(profile.Stops[i].At), $"{profile.Id}: unknown place {profile.Stops[i].At}");
                Check.True(i == 0 || After(profile.Stops[i].From) > After(profile.Stops[i - 1].From), $"{profile.Id}: stop {i} is out of order");
            }
            Check.True(After(profile.BackHome) > After(profile.Stops[^1].From), $"{profile.Id} is never at the last stop");
            Check.Equal(GameClock.Day, After(profile.BackHome) + profile.MinutesAtHome);
            Check.True(profile.OrderTime % 100 < 60 && profile.OrderTime < 2400, $"{profile.Id}: order time");
        }
        foreach (var meeting in Meeting.All) Check.True(places.Contains(meeting.Place), $"unknown meeting place {meeting.Place}");
        Check.Equal(Meeting.All.Count, Meeting.All.Select(m => m.Id).Distinct().Count());
        foreach (var language in new[] { "it", "en" })
        {
            var texts = Localizer.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Localization", language + ".json")));
            foreach (var meeting in Meeting.All) Check.True(texts.ContainsKey($"meeting.{meeting.Key}.name") && texts.ContainsKey($"meeting.{meeting.Key}.where"), $"{language}: no text for {meeting.Place}");
        }
    }

    public static void ClientsAtTheSamePlaceDoNotOverlap()
    {
        var spots = Enumerable.Range(0, 20).Select(n => TownHomes.Spot(Town.Value, "Piazza Dante", n)).ToList();
        for (var i = 0; i < spots.Count; i++)
        for (var j = 0; j < i; j++)
            Check.True(System.Numerics.Vector3.Distance(spots[i], spots[j]) > 0.5f, $"{i} and {j} stand in one another");
    }

    public static void OnlyFriendsComeHome()
    {
        var state = new ClientsState();
        var rule = new HomeVisits(3f, 2.5f);
        // Every change is told once, and only when it happens.
        foreach (var (relation, news, comes) in new[]
        {
            (2.9f, "", false), (3f, "Visits", true), (3f, "", true), (2.5f, "", true), (2.4f, "Suspended", false), (2.4f, "", false),
            (2.9f, "", false), (3.1f, "Back", true), (3.1f, "", true), (4.9f, "", true),
        })
        {
            Check.Equal(news, string.Join(",", rule.Follow(state, "fedem", relation)));
            Check.Equal(comes, HomeVisits.Comes(state, "fedem"));
        }
        Check.Equal(0, rule.Follow(state, "gg", 1f).Count);
        Check.True(!HomeVisits.Comes(state, "gg"), "a stranger comes");
    }

    public static void TheNumberBecomesANameForEver()
    {
        var state = new ClientsState();
        var rule = new HomeVisits(3f, 2.5f);
        rule.Follow(state, "fedem", 4.99f);
        Check.Equal(0, state.Saved.Count);
        Check.Equal("Introduce", string.Join(",", rule.Follow(state, "fedem", 5f)));
        state = JsonSerializer.Deserialize<ClientsState>(JsonSerializer.Serialize(state))!;
        foreach (var relation in new[] { 5f, 2f, 0f, 5f })
            Check.True(!rule.Follow(state, "fedem", relation).Contains(RelationNews.Introduce) && state.Saved.Single() == "fedem", $"forgotten at {relation}");
        // From nothing to everything at once: both messages, the name last.
        Check.Equal("Visits,Introduce", string.Join(",", rule.Follow(state, "gg", 5f)));
    }

    public static void OldSavesKeepTheirVisits()
    {
        var old = JsonSerializer.Deserialize<ClientsState>("{\"Version\":1,\"LastMinute\":5000,\"NextRequest\":{\"gg\":6000}}")!;
        Check.True(HomeVisits.Migrate(old, new[] { "fedem", "gg" }), "not converted");
        Check.Equal("fedem,gg", string.Join(",", old.HomeVisits));
        Check.Equal(6000, old.NextRequest["gg"]);
        var rule = new HomeVisits(3f, 2.5f);
        Check.True(rule.Follow(old, "gg", 2.5f).Count == 0 && HomeVisits.Comes(old, "gg"), "stopped too early");
        rule.Follow(old, "gg", 2.4f);
        rule.Follow(old, "dude", 2.8f);
        Check.True(!HomeVisits.Comes(old, "gg") && !HomeVisits.Comes(old, "dude"), "wrong visitors");
        Check.True(!HomeVisits.Migrate(old, new[] { "dude" }), "converted twice");
        Check.Equal("2.5 2.7 1.9", FormattableString.Invariant($"{rule.Carried(2f):0.0} {rule.Carried(2.7f):0.0} {rule.Carried(1.9f):0.0}"));
        Check.True(!HomeVisits.Migrate(new ClientsState(), new[] { "dude" }), "a new save is not an old one");
    }

    public static void AppointmentsShareTheLimits()
    {
        var random = new Random(3);
        var (desk, state, output) = Desk(random: random.Next);
        desk.OpenAppointments = () => 3;
        for (var minute = 0; minute < 7 * GameClock.Day; minute += 5) desk.Tick(At(minute), _ => 0.5);
        Check.Equal(0, output.Said.Count);
        desk.OpenAppointments = () => 0;
        for (var i = 0; i < 8; i++) desk.AppointmentOffered();
        Check.True(desk.Full, "more than eight requests a day");
        desk.Tick(At(8 * GameClock.Day), _ => 0.5);
        Check.True(!desk.Full, "a new day changes nothing");
    }
}
