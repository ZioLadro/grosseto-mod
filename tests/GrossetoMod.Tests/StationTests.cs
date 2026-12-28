using GrossetoMod.Core.Hash;
using GrossetoMod.Core.Net;

public static class StationTests
{
    /// <summary>Plays with a given reaction: the lever is pulled below one pressure and let go above another.</summary>
    private static PressGame Play(float dial, float pullBelow, float releaseAbove, float phase = 0f)
    {
        var game = new PressGame(12f, phase);
        var pulling = false;
        for (var i = 0; i < 3000 && !game.Finished; i++)
        {
            pulling = pulling ? game.Pressure < releaseAbove : game.Pressure < pullBelow;
            game.Step(0.02f, dial, pulling ? 1f : 0f);
        }
        Check.True(game.Finished, "never ended");
        return game;
    }

    public static void ACarefulPlayerIsPerfect()
    {
        for (var phase = 0f; phase < 6.3f; phase += 0.3f) Check.Equal(PressResult.Perfect, Play(0.68f, 0.6f, 0.76f, phase).Result);
    }

    public static void DoingNothingIsPoorAndEnds()
    {
        Check.Equal(PressResult.Poor, Play(0f, 0f, 0f).Result);
    }

    public static void PushingEverythingIsPoor()
    {
        Check.Equal(PressResult.Poor, Play(1f, 2f, 2f).Result);
        // One gauge right is not enough.
        Check.Equal(PressResult.Poor, Play(0.68f, 2f, 2f).Result);
        Check.Equal(PressResult.Poor, Play(1f, 0.6f, 0.76f).Result);
    }

    public static void AClumsyPlayerIsNormal()
    {
        // Lets the pressure fall well below the zone before pumping again.
        Check.Equal(PressResult.Normal, Play(0.68f, 0.38f, 0.8f).Result);
    }

    public static void ASlowComputerPlaysTheSameGame()
    {
        PressGame smooth = new(12f, 1f), slow = new(12f, 1f);
        for (var i = 0; i < 100; i++) smooth.Step(0.05f, 0.7f, 0.2f);
        for (var i = 0; i < 10; i++) slow.Step(0.5f, 0.7f, 0.2f);
        Check.True(Math.Abs(smooth.Heat - slow.Heat) < 0.01f && Math.Abs(smooth.Pressure - slow.Pressure) < 0.01f, "different");
    }

    public static void TheSieveCountsSwingsOnly()
    {
        var game = new SieveGame(3);
        Check.True(!game.Move(1f), "the first side is not a swing");
        for (var i = 0; i < 5; i++) Check.True(!game.Move(0.9f), "still on the same side");
        Check.True(!game.Move(-0.2f), "half way");
        Check.True(game.Move(-0.8f), "a swing");
        Check.True(game.Move(0.6f), "a swing");
        Check.True(!game.Finished, "too early");
        Check.True(game.Move(-1f), "a swing");
        Check.True(game.Finished && game.Progress == 1f && !game.Move(1f), "three swings end it");
    }

    public static void BotanistsLeaveTheLastSlotToTheHarvest()
    {
        static string Share(int scraps, params (int, bool)[] slots) => string.Join(",", ScrapShelf.Share(scraps, slots));
        Check.Equal("0,8", Share(8, (0, false), (30, false)));
        Check.Equal("8,0,0", Share(8, (40, true), (40, true), (0, false)));
        Check.Equal("0,0", Share(8, (40, true), (0, false)));
        Check.Equal("3,5,0", Share(8, (3, false), (40, true), (40, true)));
        Check.Equal("5,0", Share(8, (5, false), (40, true)));
        Check.Equal("", Share(8));
    }

    public static void MessagesAboutHashSurviveTheTripAndGarbageIsRefused()
    {
        Check.True(HashNews.TryDecode(new HashNews { Weed = "ogkush", Price = 76 }.Encode(), out var news), "refused");
        Check.Equal("ogkush 76", $"{news.Weed} {news.Price}");
        Check.True(!HashNews.TryDecode(new HashNews().Encode(), out _), "no weed");
        Check.True(!HashNews.TryDecode(new HashNews { Weed = new string('a', 500) }.Encode(), out _), "too long");
        Check.True(!HashNews.TryDecode(new HashNews { Weed = "a", Price = -5 }.Encode(), out _), "negative");
        Check.True(!HashNews.TryDecode(new byte[] { 1, 2, 3 }, out _), "garbage");
    }

    private static AutoPressDesk Desk(out Dictionary<string, AutoPress> presses) => new(presses = new(), 60, 8);

    public static void TheAutomaticPressWorksThroughItsQueue()
    {
        var desk = Desk(out var presses);
        Check.True(!desk.Load("p", "me", "ogkush", 2, 1, 1000), "loaded without opening it");
        Check.True(desk.Open("p", "me") && desk.Load("p", "me", "ogkush", 2, 2, 1000), "not loaded");
        Check.True(!desk.Tick(1059) && presses["p"].Ready == 0, "too early");
        Check.True(desk.Tick(1060), "no change");
        Check.Equal("1 4", $"{presses["p"].Queued} {presses["p"].Ready}");
        // More cycles do not restart the running one.
        Check.True(desk.Load("p", "me", "ogkush", 2, 1, 1100), "not added");
        desk.Tick(1120);
        Check.Equal("1 8", $"{presses["p"].Queued} {presses["p"].Ready}");
        // A night of sleep.
        desk.Tick(3000);
        Check.Equal("0 12", $"{presses["p"].Queued} {presses["p"].Ready}");
        // After a pause the new cycle starts from now.
        Check.True(desk.Load("p", "me", "ogkush", 2, 1, 3000) && !desk.Tick(3059) && desk.Tick(3060), "wrong start");
    }

    public static void TheAutomaticPressGivesNoBonusAndKeepsThePiecesCount()
    {
        for (var quality = 0; quality <= 4; quality++)
        {
            var desk = Desk(out var presses);
            desk.Open("p", "me");
            desk.Load("p", "me", "w", quality, 3, 0);
            desk.Tick(180);
            Check.Equal(3 * (quality + 2), presses["p"].Ready);
            Check.True(!desk.Take("p", "me", presses["p"].Ready + 1) && !desk.Take("p", "me", 0) && desk.Take("p", "me", 5), "wrong taking");
            Check.Equal(3 * (quality + 2) - 5, presses["p"].Ready);
        }
    }

    public static void TheAutomaticPressTakesOneKindAtATime()
    {
        var desk = Desk(out var presses);
        desk.Open("p", "me");
        Check.True(desk.Load("p", "me", "a", 2, 7, 0), "not loaded");
        Check.Equal(PressRoom.OtherKind, AutoPressDesk.RoomFor(presses["p"], "b", 2, 8));
        Check.Equal(PressRoom.OtherKind, AutoPressDesk.RoomFor(presses["p"], "a", 3, 8));
        Check.True(!desk.Load("p", "me", "b", 2, 1, 0) && !desk.Load("p", "me", "a", 2, 2, 0) && desk.Load("p", "me", "a", 2, 1, 0), "wrong room");
        Check.Equal(PressRoom.QueueFull, AutoPressDesk.RoomFor(presses["p"], "a", 2, 8));
        desk.Tick(480);
        Check.Equal(PressRoom.OtherKind, AutoPressDesk.RoomFor(presses["p"], "b", 2, 8));
        Check.True(desk.Take("p", "me", 32) && desk.Load("p", "me", "b", 4, 1, 480), "empty, so it takes another kind");
    }

    public static void OnePlayerAtATimeUsesTheAutomaticPress()
    {
        var desk = Desk(out _);
        Check.True(desk.Open("p", "a") && desk.Open("p", "a") && !desk.Open("p", "b"), "two users");
        desk.Close("p", "b");
        Check.True(!desk.Open("p", "b"), "closed by somebody else");
        desk.Close("p", "a");
        Check.True(desk.Open("p", "b") && !desk.FreeAbsent(_ => true) && desk.FreeAbsent(p => p != "b") && desk.Open("p", "a"), "left behind");
    }

    public static void AClockSetBackDoesNotBlockThePress()
    {
        var desk = Desk(out var presses);
        desk.Open("p", "me");
        desk.Load("p", "me", "a", 2, 1, 5000);
        Check.True(desk.Tick(100) && presses["p"].Since == 100 && desk.Tick(160) && presses["p"].Ready == 4, "blocked");
    }

    public static void MixedHashIsWorthTwiceTheSameWeed()
    {
        Check.Equal(92, HashFormula.MixedPrice(76, 38, 46));
        Check.Equal(999, HashFormula.MixedPrice(900, 450, 700));
        Check.Equal(1, HashFormula.MixedPrice(76, 0, 46));
    }

    public static void MessagesAboutPressesSurviveTheTripAndGarbageIsRefused()
    {
        var ask = new PressRequest { Act = PressAct.Load, Press = "id", Weed = "ogkush", Quality = 3, Count = 2 };
        Check.True(PressRequest.TryDecode(ask.Encode(), out var read) && read is { Act: PressAct.Load, Press: "id", Weed: "ogkush", Quality: 3, Count: 2, Ok: null }, "changed");
        ask.Count = -1;
        Check.True(!PressRequest.TryDecode(ask.Encode(), out _) && !PressRequest.TryDecode(new PressRequest { Press = "id" }.Encode(), out _), "accepted");
        var news = new PressNews { CycleMinutes = 60, MaxQueue = 8, Users = { ["id"] = "me" }, Presses = { ["id"] = new AutoPress { Weed = "a", Quality = 2, Queued = 1, Since = 5, Made = 8, Taken = 3 } } };
        Check.True(PressNews.TryDecode(news.Encode(), out var back) && back.Presses["id"] is { Ready: 5, Queued: 1, Since: 5 } && back.Users["id"] == "me", "changed");
        news.Presses["id"].Taken = 9;
        Check.True(!PressNews.TryDecode(news.Encode(), out _) && !PressNews.TryDecode(new byte[] { 9 }, out _), "accepted");
    }
}
