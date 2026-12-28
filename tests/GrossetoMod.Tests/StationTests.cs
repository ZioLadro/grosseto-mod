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
}
