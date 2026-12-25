using System.Text.Json;
using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Localization;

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
        public double Relation;
        public int Cleared;

        public void Say(string clientId, string textKey, object[] args, IReadOnlyList<Choice> choices) =>
            Said.Add((textKey, args, choices.Select(c => c.Label).ToArray()));

        public void ClearChoices(string clientId) => Cleared++;
        public void AddRelation(string clientId, double change) => Relation += change;
        public string Last => Said[^1].key;
    }

    private static List<ClientProfile> Profiles() =>
        ClientProfile.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "clients.json")));

    private static (VisitDesk desk, ClientsState state, Output output) Desk(ClientsState? state = null, Func<int, int>? random = null)
    {
        state ??= new ClientsState();
        var output = new Output();
        return (new VisitDesk(Profiles(), state, output, 2, 4, random ?? (_ => 0)), state, output);
    }

    private static Surroundings At(int minute, params Place[] places) =>
        new(minute, new[] { Meth, Weed }, places.Length == 0 ? new[] { Rv } : places);

    public static void FullVisitImprovesTheRelation()
    {
        var (desk, state, output) = Desk();
        Check.True(desk.Force("fedem", At(Noon)), "request refused");
        var visit = desk.VisitOf("fedem")!;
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
        Check.Equal(4, output.Said.Count);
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
        var (desk, state, output) = Desk(random: random.Next);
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
            Check.True(state.Visits.Count <= 2 && state.RequestsThatDay <= 4, "limits exceeded");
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

    public static void EveryClientHasEveryText()
    {
        var texts = Localizer.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Localization", "it.json")));
        var keys = new List<string> { "where", "confirmed", "door", "sold", "sentAway", "stoodUp", "cancelled", "rejected", "noAnswer" };
        foreach (var offer in new[] { "offer1", "offer2", "offer3", "priceYes", "priceNo", "laterYes" })
            keys.AddRange(new[] { offer + ".today", offer + ".tomorrow" });
        foreach (var profile in Profiles())
        foreach (var key in keys)
            Check.True(texts.ContainsKey($"{profile.Id}.{key}"), $"missing {profile.Id}.{key}");
    }
}
