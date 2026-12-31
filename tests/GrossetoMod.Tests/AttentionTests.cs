using System.Numerics;
using System.Text.Json;
using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Police;
using GrossetoMod.Core.Sting;

namespace GrossetoMod.Tests;

public static class AttentionTests
{
    private const string Home = "home", Shed = "shed";
    private static readonly string[] Owned = { Home, Shed };

    private static int At(int day, int hour, int minute = 0) => day * GameClock.Day + hour * 60 + minute;

    private static AttentionDesk Desk(AttentionState? state = null, int percent = 100, Func<int, int>? random = null) => new(state ?? new AttentionState(), percent, random ?? (_ => 0));

    public static void EveningsAndOfficersCountMore()
    {
        double After(int hour, bool seen)
        {
            var desk = Desk();
            desk.Sold(Home, At(3, hour), seen);
            return desk.LevelOf(Home);
        }
        Check.True(After(12, false) < After(20, false) && After(12, false) < After(12, true) && After(20, false) < After(20, true), "order");
        Check.Equal(After(20, false), After(2, false));
        Check.Equal(0.0, Desk().LevelOf(Shed));
    }

    public static void ABurstOfShotsCountsOnceWhateverComesAfter()
    {
        var desk = Desk();
        Check.True(desk.Notice(Home, Cause.Shots, At(3, 12)), "first");
        for (var i = 1; i < 30; i++) desk.Sold(Home, At(3, 12, i), false);
        Check.True(!desk.Notice(Home, Cause.Shots, At(3, 12, 30)), "again");
        Check.True(desk.Notice(Home, Cause.Shots, At(3, 13, 1)), "an hour later");
        Check.Equal((double)AttentionDesk.Most, desk.LevelOf(Home));
        Check.True(desk.SignsOf(Home).Count <= AttentionDesk.SignsKept + 1, "too many reasons kept");
    }

    public static void ItGoesDownByTheDayAndNeverBelowZero()
    {
        var state = new AttentionState();
        var desk = Desk(state, random: _ => 99);
        desk.Tick(At(3, 12), Owned);
        for (var i = 0; i < 5; i++) desk.Sold(Home, At(3, 12), false);
        var before = desk.LevelOf(Home);
        desk.Tick(At(4, 12), Owned);
        Check.True(Math.Abs(before - AttentionDesk.DropPerDay - desk.LevelOf(Home)) < 1e-9, "a day");
        desk.Tick(At(4, 1), Owned);
        Check.True(Math.Abs(before - AttentionDesk.DropPerDay - desk.LevelOf(Home)) < 1e-9, "the clock went back");
        desk.Tick(At(40, 12), Owned);
        Check.Equal(0.0, desk.LevelOf(Home));
    }

    public static void TheThresholds()
    {
        Check.Equal(Band.Quiet, AttentionDesk.BandOf(39.9));
        Check.Equal(Band.Watched, AttentionDesk.BandOf(40));
        Check.Equal(Band.Watched, AttentionDesk.BandOf(69.9));
        Check.Equal(Band.Raid, AttentionDesk.BandOf(70));
        Check.Equal(0, AttentionDesk.ChanceOfRaid(69.9));
        Check.Equal(20, AttentionDesk.ChanceOfRaid(70));
        Check.Equal(60, AttentionDesk.ChanceOfRaid(100));
    }

    public static void OnlyOwnedPlacesAreWatchedAndOnlyByDay()
    {
        var state = new AttentionState { Places = { [Home] = new() { Level = 50 }, [Shed] = new() { Level = 60 }, ["sold"] = new() { Level = 90 } } };
        var desk = Desk(state);
        for (var day = 1; day < 12; day++)
        {
            var on = Enumerable.Range(0, GameClock.Day).Where(m => desk.Watched(At(day, 0, m), Owned).Count > 0).ToList();
            Check.True(on.Min() >= AttentionDesk.WatchFrom && on.Max() < AttentionDesk.WatchUntil, "at night");
            Check.True(on.Count is > 360 and < 540, $"{on.Count} minutes on day {day}");
            Check.Equal(Shed + " " + Home, string.Join(" ", desk.Watched(At(day, 0, on[0]), Owned)));
        }
    }

    /// <summary>The curfew, which wants the same officers, starts after the day in front of a door has ended.</summary>
    public static void TheWatchEndsBeforeTheCurfew()
    {
        for (var minute = At(3, 0); minute < At(9, 0); minute += 10)
            if (minute % GameClock.Day is >= AttentionDesk.WatchFrom and < AttentionDesk.WatchUntil)
                for (var g = 0; g < CurfewPlan.Guards; g++) Check.Equal<CurfewPlan.Post?>(null, CurfewPlan.Of(g, minute));
    }

    public static void ARaidIsDecidedOnceADayAndOnlyWhereItMay()
    {
        var state = new AttentionState { Places = { [Home] = new() { Level = 69 }, ["sold"] = new() { Level = 100 } }, LastMinute = At(3, 7) };
        var asked = 0;
        var raids = new List<(string Code, int Minute)>();
        var desk = Desk(state, random: _ => { asked++; return 0; });
        desk.Raid = (code, minute, _) => raids.Add((code, minute));
        desk.Tick(At(3, 9), Owned);
        Check.Equal(0, raids.Count);
        state.Places[Home].Level = 100;
        desk.Tick(At(3, 10), Owned);
        Check.Equal(0, raids.Count);
        desk.Tick(At(4, 7), Owned);
        Check.Equal(0, raids.Count);
        desk.Tick(At(4, 8), Owned);
        Check.Equal(1, raids.Count);
        Check.Equal(Home, raids[0].Code);
        Check.True(raids[0].Minute >= At(4, 10) && raids[0].Minute < At(4, 21), "at a strange hour");
        desk.Raided(Home);
        Check.Equal((double)AttentionDesk.AfterRaid, state.Places[Home].Level);
        desk.RaidAllowed = _ => false;
        state.Places[Home].Level = 100;
        asked = 0;
        desk.Tick(At(5, 9), Owned);
        Check.Equal(0, asked);
    }

    public static void ZeroPercentTurnsItOff()
    {
        var desk = Desk(percent: 0);
        desk.Sold(Home, At(3, 20), true);
        Check.Equal(0.0, desk.LevelOf(Home));
    }

    public static void EveryHomeHasALookout()
    {
        var town = PoliceTests.Town.Value;
        var taken = new Obstacles(town.Solid);
        foreach (var estate in Estates.Read(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "map.json"))))
        {
            var name = Lookouts.NameOf(estate.Deed.Code);
            Check.True(town.Places.Any(p => p.Name == name), $"nowhere to watch {estate.Deed.Code} from");
            var spot = town.Places.First(p => p.Name == name);
            Check.True(!Lookouts.InTheWayOfVans(estate, new Vector2(spot.At.X, spot.At.Z)), $"{name}: in the way of the vans");
            var away = Vector3.Distance(spot.At, estate.Doorstep);
            Check.True(away is > 5f and < 14f, $"{name}: {away:0.0} m away");
            for (var t = 0f; t <= 1f; t += 0.02f)
            {
                var p = Vector3.Lerp(spot.At, estate.Doorstep, t);
                Check.True(taken.Free(new Vector2(p.X, p.Z)), $"{name}: something in between");
            }
        }
    }

    public static void MessagesSurviveTheTripAndGarbageDoesNot()
    {
        var news = new AttentionNews { Places = { new() { Code = Home, Name = "Casa", Level = 72, Signs = { new() { Cause = Cause.Shots, Minute = 5000 } } } } };
        Check.True(AttentionNews.TryDecode(news.Encode(), out var copy), "news");
        Check.Equal(Cause.Shots, copy.Places[0].Signs[0].Cause);
        Check.True(AttentionAsk.TryDecode(new AttentionAsk { Shot = new[] { 1f, 2f, 3f } }.Encode(), out var ask) && ask.Shot![2] == 3f, "shot");
        Check.True(AttentionAsk.TryDecode(new AttentionAsk().Encode(), out ask) && ask.Shot == null, "plain ask");
        foreach (var bad in new[] { "", "{\"Places\":null}", "{\"Places\":[null]}", "{\"Places\":[{\"Level\":101}]}", "{\"Places\":[{\"Signs\":[{\"Cause\":99}]}]}" })
            Check.True(!AttentionNews.TryDecode(System.Text.Encoding.UTF8.GetBytes(bad), out _), "accepted " + bad);
        foreach (var bad in new[] { "x", "{\"Shot\":[1,2]}", "{\"Shot\":[1,2,1e60]}" })
            Check.True(!AttentionAsk.TryDecode(System.Text.Encoding.UTF8.GetBytes(bad), out _), "accepted " + bad);
    }

    public static void ModulesPastTheSixteenthTravelToo()
    {
        var hello = new Hello("0.43.0", ModuleId.Attention | ModuleId.Map | ModuleId.Surgeon, true);
        Check.True(Hello.TryDecode(hello.Encode(), out var copy), "decode");
        Check.Equal(hello, copy);
        // What versions up to 0.42.0 send.
        Check.True(Hello.TryDecode(hello.Encode()[..^2], out copy), "older");
        Check.Equal(ModuleId.Map | ModuleId.Surgeon, copy.Modules);
    }

    private sealed class Quiet : IVisitOutput, IStingOutput
    {
        public VisitDesk? Visits;
        public void Say(string clientId, string textKey, object[] args, IReadOnlyList<Choice> choices) { }
        public void ClearChoices(string clientId) { }
        public void AddRelation(string clientId, double change) { }
        public void NewNumber(int line) { }
        public string Say(int line, IReadOnlyList<Line> lines, IReadOnlyList<Choice> choices) => "";
        public void ClearChoices(int line) { }
        public void Reported(string clientId, bool police) { }
        public bool Book(Visit order, Place place) => Visits!.Book(order, place);
    }

    /// <summary>A year in which every client is served and every trap believed. Returns when the raids were, and the highest level.</summary>
    private static (List<(int Minute, bool Noticed)> Raids, double Top, double WatchedDays) Year(int seed, int places, bool careless)
    {
        const int days = 364;
        var profiles = ClientProfile.Parse(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "clients.json")));
        var random = new Random(seed);
        var output = new Quiet();
        ClientsState state = new();
        StingState trouble = new();
        var visits = output.Visits = new VisitDesk(profiles, state, output, 3, 8, 2, random.Next);
        var sting = new StingDesk(trouble, output, new StingRules(), random.Next) { Friends = () => 2, LeastDays = AttentionDesk.DaysBetweenRaids };
        visits.Divert = sting.Divert;
        var homes = Enumerable.Range(0, places).Select(i => new Place("place" + i, "Place " + i)).ToArray();
        var codes = homes.Select(h => h.Code).ToArray();
        // Through the save at every step: nothing may live outside of it.
        AttentionState saved = new();
        var desk = new AttentionDesk(saved, 100, random.Next)
        {
            RaidAllowed = sting.RaidAllowed,
            Raid = (code, minute, causes) => sting.PlanRaid(homes.First(h => h.Code == code), minute, causes),
        };
        var products = new[] { new ProductOption("ogkush", "OG Kush", "Marijuana", 38), new("coke", "Cocaine", "Cocaine", 150) };
        List<(int, bool)> raids = new();
        double top = 0, watchedDays = 0;
        for (var minute = 7 * 60; minute < days * GameClock.Day; minute += 5)
        {
            // The game offers the places in turn.
            var now = new Surroundings(minute, products, homes);
            visits.Tick(now, _ => 0.6);
            sting.Tick(minute);
            desk.Tick(minute, codes);
            string Where() => VisitDesk.PlacePrefix + codes[random.Next(codes.Length)];
            if (trouble.Contact is { } contact) sting.Choose(contact.ChoosingPlace ? Where() : VisitDesk.Accept, now);
            if (sting.RaidDue(minute))
            {
                raids.Add((minute, trouble.Raid!.Causes.Count > 0));
                desk.Raided(trouble.Raid.PlaceCode);
                sting.RaidDone(0, Array.Empty<LostGoods>(), minute);
                sting.ReportRead();
            }
            foreach (var visit in state.Visits.ToList())
                if (visit.Stage == VisitStage.ChoosingPlace) visits.Choose(visit.ClientId, Where(), now);
                else if (visit.Stage == VisitStage.Offered) visits.Choose(visit.ClientId, VisitDesk.Accept, now);
                else if (visit.Stage == VisitStage.Scheduled && minute >= visit.ActualArrivalMinute) visits.Arrived(visit.ClientId, minute);
                else if (visit.Stage == VisitStage.Waiting)
                {
                    // The careful player waits until the officer in front of the door has gone.
                    var watched = desk.Watched(minute, codes).Contains(visit.PlaceCode);
                    if (watched && !careless && minute < visit.DeadlineMinute - 10) continue;
                    desk.Sold(visit.PlaceCode, minute, watched || random.Next(100) < 10);
                    visits.Sold(visit.ClientId, visit.MinQuality);
                }
            if (careless && random.Next(600) == 0) desk.Notice(codes[0], Cause.Shots, minute);
            top = Math.Max(top, codes.Max(desk.LevelOf));
            if (minute % GameClock.Day == 12 * 60 && codes.Any(c => desk.LevelOf(c) >= AttentionDesk.WatchedFrom)) watchedDays++;
        }
        return (raids, top, watchedDays / days);
    }

    public static void NeverMoreThanOneRaidAWeekTrapsIncluded()
    {
        foreach (var (places, careless) in new[] { (1, false), (1, true), (3, false), (8, true) })
        {
            int noticed = 0, trapped = 0;
            double top = 0, watched = 0;
            for (var seed = 1; seed <= 6; seed++)
            {
                var (raids, highest, days) = Year(seed, places, careless);
                for (var i = 1; i < raids.Count; i++)
                    Check.True(raids[i].Minute - raids[i - 1].Minute >= 7 * GameClock.Day, $"seed {seed}: two raids in {(raids[i].Minute - raids[i - 1].Minute) / (double)GameClock.Day:0.0} days");
                noticed += raids.Count(r => r.Noticed);
                trapped += raids.Count(r => !r.Noticed);
                (top, watched) = (Math.Max(top, highest), watched + days / 6);
            }
            Console.WriteLine($"  {places} places{(careless ? ", careless" : "")}: {noticed / 312.0:0.00} raids a week for attention, {trapped / 312.0:0.00} for traps, highest level {top:0}, watched {watched * 100:0}% of the days");
            Check.True(noticed > 0 || places > 1, "attention never brings a raid");
        }
    }
}
