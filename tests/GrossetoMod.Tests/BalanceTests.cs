using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Sting;

/// <summary>Whole weeks played by a machine: a player who accepts everything the clients ask and always has the goods.</summary>
public static class BalanceTests
{
    private const int Weeks = 52;

    private sealed class Quiet : IVisitOutput, IStingOutput
    {
        public readonly Dictionary<string, double> Relation = new();
        public VisitDesk? Visits;
        public void Say(string clientId, string textKey, object[] args, IReadOnlyList<Choice> choices) { }
        public void ClearChoices(string clientId) { }
        public void AddRelation(string clientId, double change) => Relation[clientId] = Math.Clamp(Relation[clientId] + change / 5, 0, 1);
        public void NewNumber(int line) { }
        public string Say(int line, IReadOnlyList<Line> lines, IReadOnlyList<Choice> choices) => "";
        public void ClearChoices(int line) { }
        public void Reported(string clientId, bool police) { }
        public bool Book(Visit order, Place place) => Visits!.Book(order, place);
    }

    private sealed record Week(double PerWeek, double Money, double Raids, double Traps, Dictionary<string, (int visits, int money)> Clients);

    private static Week Play(int seed, bool sells, params ProductOption[] products)
    {
        var profiles = ClientProfile.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "clients.json")));
        var output = new Quiet();
        foreach (var p in profiles) output.Relation[p.Id] = 0.4;
        var random = new Random(seed);
        ClientsState state = new();
        StingState trouble = new();
        var desk = output.Visits = new VisitDesk(profiles, state, output, 3, 8, 2, random.Next);
        var sting = new StingDesk(trouble, output, new StingRules(), random.Next) { Friends = () => 2 };
        int traps = 0, raids = 0;
        desk.Divert = (visit, minute) =>
        {
            if (!sting.Divert(visit, minute)) return false;
            if (trouble.Contact!.Police) traps++;
            return true;
        };
        var sold = profiles.ToDictionary(p => p.Id, _ => (visits: 0, money: 0));
        for (var minute = 7 * 60; minute < Weeks * 7 * GameClock.Day; minute += 5)
        {
            var now = new Surroundings(minute, products, new[] { new Place("rv", "RV") });
            desk.Tick(now, id => output.Relation[id]);
            sting.Tick(minute);
            // This player believes everybody.
            if (trouble.Contact != null) sting.Choose(VisitDesk.Accept, now);
            if (sting.RaidDue(minute))
            {
                sting.RaidDone(0, Array.Empty<LostGoods>(), minute);
                sting.ReportRead();
                raids++;
            }
            foreach (var visit in state.Visits.ToList())
                if (visit.Stage == VisitStage.Offered) desk.Choose(visit.ClientId, VisitDesk.Accept, now);
                else if (visit.Stage == VisitStage.Scheduled && minute >= visit.ActualArrivalMinute) desk.Arrived(visit.ClientId, minute);
                else if (visit.Stage == VisitStage.Waiting && sells)
                {
                    var (visits, money) = sold[visit.ClientId];
                    sold[visit.ClientId] = (visits + 1, money + visit.Price);
                    desk.Sold(visit.ClientId, visit.MinQuality);
                }
        }
        return new Week(sold.Values.Sum(v => v.visits) / (double)Weeks, sold.Values.Sum(v => v.money) / (double)Weeks, raids / (double)Weeks, traps / (double)Weeks, sold);
    }

    public static void AYearOfVisitsIsReasonable()
    {
        var weed = new ProductOption("ogkush", "OG Kush", "Marijuana", 38);
        var everything = new[] { weed, new("meth", "Meth", "Methamphetamine", 70), new("shroom", "Shrooms", "Shrooms", 60), new("coke", "Cocaine", "Cocaine", 150) };
        foreach (var (name, products) in new[] { ("marijuana", new[] { weed }), ("everything", everything) })
        {
            var week = Play(7, true, products);
            Console.WriteLine($"  {name}: {week.PerWeek:0.0} visits and ${week.Money:0} a week, {week.Traps:0.00} traps, {week.Raids:0.00} raids; "
                + string.Join(", ", week.Clients.Select(c => $"{c.Key} {c.Value.visits / (double)Weeks:0.0} x ${c.Value.money / Math.Max(1, c.Value.visits)}")));
            Check.True(week.PerWeek is > 10 and < 28, $"{week.PerWeek} visits a week");
            Check.True(week.Clients.Values.All(c => c.visits > Weeks * 0.5), "somebody hardly ever comes");
            Check.True(week.Raids is > 0.2 and < 1.75, $"{week.Raids} raids a week");
        }
    }

    public static void BeingRudeKeepsClientsAway()
    {
        var weed = new ProductOption("ogkush", "OG Kush", "Marijuana", 38);
        Check.Equal(0.0, Play(3, false, weed).Money);
    }
}
