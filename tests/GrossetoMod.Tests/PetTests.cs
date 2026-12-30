using System.Text;
using System.Text.Json;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Pets;

public static class PetTests
{
    private sealed class Log : IPetOutput
    {
        public readonly List<string> Lines = new();
        public void Notice(Pet pet, PetNotice notice) => Lines.Add($"{pet.Kind} {notice}");
        public void Ate(Pet pet, string bowlId) => Lines.Add($"{pet.Kind} ate {bowlId}");
        public string Text => string.Join(", ", Lines);
    }

    private static (PetDesk desk, PetsState state, Log log) Start(params PetKind[] adopted)
    {
        var state = new PetsState();
        var log = new Log();
        var desk = new PetDesk(state, log);
        foreach (var kind in adopted) desk.Adopt(kind, "rv", "Micio");
        log.Lines.Clear();
        return (desk, state, log);
    }

    private static readonly Func<string, IReadOnlyList<string>> NoBowls = _ => Array.Empty<string>();
    private static readonly Func<string, IReadOnlyList<string>> RvBowl = place => place == "rv" ? new[] { "b" } : Array.Empty<string>();

    public static void HungerTakesTheRightTime()
    {
        var (desk, _, log) = Start(PetKind.Sphinx, PetKind.Siamese);
        desk.Advance(24 * 60 - 1, NoBowls);
        Check.True(desk.Get(PetKind.Sphinx).Food > 0, "empty too early");
        desk.Advance(1, NoBowls);
        Check.True(desk.Get(PetKind.Sphinx).Food == 0, "not empty after 24 hours");
        Check.True(Math.Abs(desk.Get(PetKind.Siamese).Food - 100.0 / 3) < 0.01, "siamese after 24 hours");
        desk.Advance(12 * 60, NoBowls);
        Check.True(desk.Get(PetKind.Siamese).Food == 0, "siamese not empty after 36 hours");
        Check.Equal("Sphinx Hungry, Sphinx Weak, Siamese Hungry, Siamese Weak", log.Text);
    }

    public static void AStarvingCatRunsAwayAndNeverDies()
    {
        var (desk, _, log) = Start(PetKind.Sphinx);
        desk.Advance(48 * 60 - 2, NoBowls);
        Check.True(desk.Get(PetKind.Sphinx).Phase == PetPhase.Home, "ran away too early");
        desk.Advance(1, NoBowls);
        Check.True(desk.Get(PetKind.Sphinx).Phase == PetPhase.RunAway, "still home");
        desk.Advance(100 * 1440, NoBowls);
        Check.True(desk.Get(PetKind.Sphinx).Phase == PetPhase.RunAway, "lost");
        Check.Equal("Sphinx Hungry, Sphinx Weak, Sphinx RanAway", log.Text);
        Check.True(desk.Lure(PetKind.Sphinx, ""), "cannot be won back");
    }

    public static void ACatLostInAnOldSaveCanBeFoundAgain()
    {
        var state = JsonSerializer.Deserialize<PetsState>("{\"Version\":1,\"Pets\":[{\"Kind\":0,\"Phase\":3,\"Name\":\"Micio\",\"PlaceCode\":\"rv\",\"Spot\":\"town:San Pietro\",\"Food\":0,\"AwayMinutes\":4320}]}")!;
        var desk = new PetDesk(state, new Log());
        Check.True(desk.Get(PetKind.Sphinx) is { Phase: PetPhase.RunAway, Name: "Micio", Spot: "" }, "still gone");
        Check.True(desk.Get(PetKind.Siamese).Phase == PetPhase.Stray, "the other one");
    }

    public static void ACatAtHomeRaisesEverySale()
    {
        var (desk, _, _) = Start(PetKind.Sphinx);
        Check.True(desk.SomebodyHome(p => p == "rv") && !desk.SomebodyHome(_ => false), "at home");
        desk.Follow(PetKind.Sphinx, "me");
        Check.True(!desk.SomebodyHome(_ => true), "out for a walk");
        desk.Follow(PetKind.Sphinx, "");
        desk.Advance(3 * 1440, NoBowls);
        Check.True(!desk.SomebodyHome(_ => true), "ran away");
        Check.Equal(115f, Luck.Raise(100f, 15));
        Check.Equal(41f, Luck.Raise(36f, 15));
        Check.Equal(36.5f, Luck.Raise(36.5f, 0));
        Check.True(PetNews.TryDecode(new PetNews { Luck = 15 }.Encode(), out var news) && news.Luck == 15 && !PetNews.TryDecode(new PetNews { Luck = -1 }.Encode(), out _), "news");
    }

    public static void ARunawayIsWonBackWithFood()
    {
        var (desk, _, log) = Start(PetKind.Sphinx);
        Check.True(!desk.Lure(PetKind.Sphinx, "me"), "lured from home");
        desk.Advance(3 * 1440, NoBowls);
        Check.True(!desk.Feed(PetKind.Sphinx) && desk.Lure(PetKind.Sphinx, "me"), "not lured");
        var pet = desk.Get(PetKind.Sphinx);
        Check.True(pet is { Phase: PetPhase.Home, Food: 50, FollowId: "me", EmptyMinutes: 0 }, "state after the return");
        Check.True(log.Text.EndsWith("Found"), log.Text);
    }

    public static void CatsEatFromTheirBowlEvenDuringALongSleep()
    {
        var (desk, state, log) = Start(PetKind.Sphinx);
        Check.True(desk.Fill("b") && desk.Fill("b") && !desk.Fill("b"), "bowl size");
        desk.Advance(49 * 60, RvBowl);
        Check.Equal(0, state.Bowls["b"]);
        // 100 plus four portions of 50, less 49 hours.
        Check.True(Math.Abs(desk.Get(PetKind.Sphinx).Food - (300 - 4900.0 / 24)) < 0.1, $"food {desk.Get(PetKind.Sphinx).Food}");
        Check.True(log.Lines.All(l => l == "Sphinx ate b") && log.Lines.Count == 4, log.Text);

        var (far, farState, _) = Start(PetKind.Sphinx);
        far.Fill("b");
        far.Follow(PetKind.Sphinx, "me");
        far.Advance(16 * 60, RvBowl);
        Check.True(farState.Bowls["b"] == 2 && far.Get(PetKind.Sphinx).FollowId == "me", "a follower eats only when really hungry");
        far.Advance(60, RvBowl);
        Check.True(farState.Bowls["b"] == 1 && far.Get(PetKind.Sphinx).FollowId == "", "a hungry follower goes home to eat");
    }

    public static void TimeWithTheModuleOffDoesNotCount()
    {
        var (desk, state, _) = Start(PetKind.Sphinx);
        desk.Tick(1000, NoBowls);
        desk.Tick(1720, NoBowls);
        Check.True(Math.Abs(desk.Get(PetKind.Sphinx).Food - 50) < 0.01, "half a day");
        var again = new PetDesk(state, new Log());
        again.Tick(9000, NoBowls);
        again.Tick(8000, NoBowls);
        Check.True(Math.Abs(again.Get(PetKind.Sphinx).Food - 50) < 0.01, "counted the gap");
    }

    public static void HungerFollowsTheRules()
    {
        var log = new Log();
        var desk = new PetDesk(new PetsState(), log, new PetRules(10, 20, 5));
        desk.Adopt(PetKind.Sphinx, "rv", "A");
        desk.Advance(10 * 60, NoBowls);
        Check.True(desk.Get(PetKind.Sphinx).Food == 0, "not empty after ten hours");
        desk.Advance(5 * 60, NoBowls);
        Check.Equal(PetPhase.RunAway, desk.Get(PetKind.Sphinx).Phase);
    }

    public static void CatsWaitInTheTownWhenItIsThere()
    {
        var strays = Enum.GetValues<PetKind>().Select(k => TownSpots.Choose(k, PetPhase.Stray, _ => throw new Exception("strays have a fixed place"))).ToList();
        Check.Equal(2, strays.Distinct().Count());
        foreach (var i in Enumerable.Range(0, TownSpots.Names.Count))
            Check.Equal(TownSpots.Names[i], TownSpots.NameOf(TownSpots.Choose(PetKind.Sphinx, PetPhase.RunAway, _ => i)));
        Check.True(TownSpots.NameOf("1234-guid") == "" && TownSpots.IsStale(PetPhase.Stray, "", true), "other spots");
        // Old saves, and the map switched off and on.
        Check.True(TownSpots.IsStale(PetPhase.Stray, "guid", true) && !TownSpots.IsStale(PetPhase.RunAway, "guid", true), "saves older than the town");
        Check.True(TownSpots.IsStale(PetPhase.RunAway, strays[0], false) && !TownSpots.IsStale(PetPhase.RunAway, strays[0], true) && !TownSpots.IsStale(PetPhase.Stray, "guid", false), "the map switched off");
    }

    public static void AdoptionNeedsAHomeAndAName()
    {
        var (desk, _, log) = Start();
        Check.True(!desk.Adopt(PetKind.Siamese, "", "A") && !desk.Adopt(PetKind.Siamese, "rv", " <> "), "adopted without home or name");
        desk.Advance(100000, NoBowls);
        Check.True(desk.Get(PetKind.Siamese).Phase == PetPhase.Stray, "strays do not starve");
        Check.True(desk.Adopt(PetKind.Siamese, "rv", " <b>Nerone il magnifico\n") && !desk.Adopt(PetKind.Siamese, "rv", "B"), "adoption");
        Check.Equal("bNerone il magni", desk.Get(PetKind.Siamese).Name);
        Check.True(!desk.Feed(PetKind.Siamese), "a full cat was fed");
        Check.Equal("Siamese Adopted", log.Text);
    }

    public static void MoodsFollowHungerAndBreed()
    {
        int Count(PetKind kind, double food, int hour, PetActivity a) => Enumerable.Range(0, 100).Count(r => PetMind.Choose(kind, food, hour, r) == a);
        Check.True(Count(PetKind.Sphinx, 90, 12, PetActivity.Company) > Count(PetKind.Siamese, 90, 12, PetActivity.Company), "company");
        Check.True(Count(PetKind.Siamese, 90, 23, PetActivity.Sleep) > Count(PetKind.Siamese, 90, 12, PetActivity.Sleep), "night");
        Check.True(Count(PetKind.Siamese, 20, 12, PetActivity.Beg) == 60 && Count(PetKind.Siamese, 0, 12, PetActivity.Weak) == 70, "hunger");
        Check.True(PetMind.MeowEvery(PetKind.Siamese, 20) < PetMind.MeowEvery(PetKind.Sphinx, 20) && PetMind.MeowEvery(PetKind.Siamese, 50) == 0, "meows");
    }

    public static void PetMessagesRoundTripAndGarbageIsRefused()
    {
        var state = new PetsState { Pets = { new Pet { Name = "A", Food = 12.5 } }, Bowls = { ["x"] = 2 } };
        var saved = JsonSerializer.Deserialize<PetsState>(JsonSerializer.Serialize(state))!;
        Check.True(saved.Pets.Single().Food == 12.5 && saved.Bowls["x"] == 2, "save");
        var news = new PetNews { Pets = { new PetView { Pet = state.Pets[0], X = 1.5f, Pose = PetPose.Sleep } } };
        Check.True(PetNews.TryDecode(news.Encode(), out var read) && read.Pets[0].X == 1.5f && read.Pets[0].Pose == PetPose.Sleep, "news");
        Check.True(PetRequest.TryDecode(new PetRequest { Act = PetAct.Fill, Target = "b", Ok = false }.Encode(), out var request) && request is { Ok: false, UsesFood: true }, "request");
        foreach (var bad in new[] { "", "null", "{\"Pets\":null}", "{\"Pets\":[null]}", "{\"Pets\":[{\"Pet\":null}]}", "{\"Pets\":[{\"Pose\":99}]}", "{\"Pets\":[{},{},{}]}" })
            Check.True(!PetNews.TryDecode(Encoding.UTF8.GetBytes(bad), out _), $"accepted {bad}");
        foreach (var bad in new[] { "", "{}", "{\"Act\":99}", "{\"Act\":1,\"Name\":null}" })
            Check.True(!PetRequest.TryDecode(Encoding.UTF8.GetBytes(bad), out _), $"accepted {bad}");
        Check.True(!PetWarning.TryDecode(Encoding.UTF8.GetBytes("{\"Pet\":null}"), out _), "accepted a null pet");
    }
}
