using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Hash;
using GrossetoMod.Core.Net;
using GrossetoMod.Core.Pills;

public static class PillTests
{
    private const float Frame = 1f / 60f;

    /// <summary>Holds the lever down until the pressure is there, then lets go.</summary>
    private static Stroke Press(PillGame game, float until)
    {
        for (var i = 0; i < 1000; i++)
        {
            var stroke = game.Step(Frame, game.Pressure < until ? 1f : 0f);
            if (stroke != Stroke.None) return stroke;
        }
        throw new Exception("the stroke never ended");
    }

    private static float Middle(PillGame game) => (game.Zone.Low + game.Zone.High) / 2f;

    private static void Rest(PillGame game)
    {
        for (var i = 0; i < 60; i++) Check.Equal(Stroke.None, game.Step(Frame, 0f));
    }

    public static void FiveGoodStrokesArePerfect()
    {
        for (var seed = 0; seed < 50; seed++)
        {
            var random = new Random(seed);
            var game = new PillGame(random.NextDouble);
            while (!game.Finished)
            {
                Check.True(game.Zone.Low >= 0.44f && game.Zone.High <= 0.94f, $"zone {game.Zone}");
                Check.Equal(Stroke.Good, Press(game, Middle(game)));
                Rest(game);
            }
            Check.Equal(PressResult.Perfect, game.Result);
            Check.Equal(Stroke.None, game.Step(1f, 1f));
        }
    }

    public static void TheResultFollowsTheGoodStrokes()
    {
        for (var good = 0; good <= PillGame.Strokes; good++)
        {
            var game = new PillGame(() => 0.5);
            for (var i = 0; i < PillGame.Strokes; i++)
            {
                Check.Equal(i < good ? Stroke.Good : Stroke.Bad, Press(game, i < good ? Middle(game) : 0.2f));
                Rest(game);
            }
            Check.Equal(good, game.Good);
            Check.Equal(good == 5 ? PressResult.Perfect : good >= 3 ? PressResult.Normal : PressResult.Poor, game.Result);
        }
    }

    public static void HoldingTooLongSpoilsOneStrokeOnly()
    {
        var game = new PillGame(() => 0.5);
        for (var i = 0; i < 1200; i++) game.Step(Frame, 1f);
        Check.Equal(1, game.Done);
        Check.Equal(0, game.Good);
        Rest(game);
        Check.Equal(Stroke.Good, Press(game, Middle(game)));
    }

    public static void ALeverAtRestPressesNothing()
    {
        var game = new PillGame(() => 0.5);
        for (var i = 0; i < 600; i++) game.Step(Frame, 0.5f);
        Check.Equal(0, game.Done);
        Check.Equal(0f, game.Pressure);
    }

    public static void BetterPressingBetterQuality()
    {
        Check.True(PillFormula.Quality(PressResult.Poor) < PillFormula.Quality(PressResult.Normal), "normal");
        Check.True(PillFormula.Quality(PressResult.Normal) < PillFormula.Quality(PressResult.Perfect), "perfect");
        Check.Equal(0, PillFormula.PillsPerCycle % PillGame.Strokes);
    }

    public static void IdsAreStableAndDistinct()
    {
        // Written into save files.
        Check.Equal("grossetomod:mdma/pink-star", PillId.For(PillLook.First));
        Check.Equal("grossetomod:mdma/blue-bolt-cuke", PillId.For(new PillLook("blue", "bolt"), "Cuke"));
        Check.Equal("grossetomod:mdma/blue-bolt-othermodthing", PillId.For(new PillLook("blue", "bolt"), "other_mod:thing"));
        var ids = PillLook.All.SelectMany(l => new[] { PillId.For(l), PillId.For(l, "cuke"), PillId.For(l, "banana") }).ToList();
        Check.Equal(36 * 3, ids.Distinct().Count());
        foreach (var look in PillLook.All)
        {
            Check.Equal(look, PillId.LookOf(PillId.For(look)));
            Check.Equal(look, PillId.LookOf(PillId.For(look, "cuke")));
        }
        foreach (var other in new[] { "ogkush", "", "grossetomod:hash/ogkush", "grossetomod:mdma", "grossetomod:mdma/", "grossetomod:mdma/red-star", "grossetomod:mdma/pink" }) Check.True(PillId.LookOf(other) == null, other);
    }

    public static void EveryStampIsADrawingOfItsOwn()
    {
        const int Size = 64;
        var drawings = PillLook.Stamps.Select(s =>
        {
            var points = new bool[Size * Size];
            for (var i = 0; i < points.Length; i++)
            {
                float x = (i % Size + 0.5f) / Size * 2f - 1f, y = (i / Size + 0.5f) / Size * 2f - 1f;
                points[i] = PillLook.Marks(s, x, y);
                if (points[i]) Check.True(x * x + y * y < 0.8f * 0.8f, $"{s} reaches the edge at {x}, {y}");
            }
            return points;
        }).ToList();
        for (var a = 0; a < drawings.Count; a++)
        {
            var share = drawings[a].Count(p => p) / (float)(Size * Size);
            Check.True(share is > 0.03f and < 0.4f, $"{PillLook.Stamps[a]} covers {share}");
            for (var b = 0; b < a; b++) Check.True(drawings[a].Zip(drawings[b]).Count(p => p.First != p.Second) > 80, $"{PillLook.Stamps[a]} looks like {PillLook.Stamps[b]}");
        }
        Check.Equal(PillLook.Colors.Count, PillLook.Colors.Select(PillLook.Paint).Distinct().Count());
    }

    public static void OnlyThoseWhoTakePillsHaveAFavourite()
    {
        var takers = ClientTests.Profiles().Where(p => p.Drugs.Contains("MDMA")).ToList();
        Check.True(takers.Count >= 5, $"{takers.Count} takers");
        foreach (var p in ClientTests.Profiles()) Check.Equal(p.Drugs.Contains("MDMA"), p.Pill is { Exists: true });
        Check.Equal(takers.Count, takers.Select(p => p.Pill).Distinct().Count());
    }

    public static void TheShareOfPillsIsKept()
    {
        var taste = new PillTaste(0.5, 0.1);
        var random = new Random(3);
        int pills = 0, low = 0, rest = 0;
        const int Orders = 20000;
        for (var i = 0; i < Orders; i++)
        {
            var roll = random.NextDouble();
            if (taste.Choose(true, true, ref roll) == true) pills++;
            else
            {
                // What is left of the roll must be as good as a new one.
                rest++;
                if (roll < 0.7) low++;
            }
            Check.True(roll is >= 0 and < 1, $"roll {roll}");
        }
        Check.True(Math.Abs(pills / (double)Orders - 0.5) < 0.02, $"{pills}");
        Check.True(Math.Abs(low / (double)rest - 0.7) < 0.02, $"{low} of {rest}");
        var one = 0.3;
        Check.True(taste.Choose(true, false, ref one) == null && taste.Choose(false, true, ref one) == null, "nothing to choose");
        Check.True(PillTaste.None.Choose(true, true, ref one) == null, "module off");
        var all = 0.999;
        Check.True(new PillTaste(1, 0).Choose(true, true, ref all) == true, "always pills");
    }

    public static void TheFavouritePaysMore()
    {
        var taste = new PillTaste(0.5, 0.1);
        var likes = new PillLook("blue", "bolt");
        Check.Equal(2, PillTaste.Match(likes, likes));
        Check.Equal(1, PillTaste.Match(likes, new PillLook("blue", "star")));
        Check.Equal(1, PillTaste.Match(likes, new PillLook("pink", "bolt")));
        Check.Equal(0, PillTaste.Match(likes, new PillLook("pink", "star")));
        Check.Equal(0, PillTaste.Match(null, likes));
        Check.Equal(0, PillTaste.Match(likes, null));
        Check.Equal(200f, taste.Payment(200f, 0));
        Check.Equal(220f, taste.Payment(200f, 1));
        Check.Equal(240f, taste.Payment(200f, 2));
        Check.Equal(200f, PillTaste.None.Payment(200f, 2));
    }

    public static void TheBaseGivesTheQuality()
    {
        Check.Equal("p,plow,phigh", string.Join(",", BaseGrade.Ids("p")));
        foreach (var grade in BaseGrade.All)
        {
            Check.Equal<int?>(grade, BaseGrade.Of("p", BaseGrade.Id("p", grade)));
            Check.Equal(grade, PillFormula.Quality(PressResult.Normal, grade));
            Check.Equal(grade - 1, PillFormula.Quality(PressResult.Poor, grade));
            Check.Equal(grade + 1, PillFormula.Quality(PressResult.Perfect, grade));
        }
        Check.Equal<int?>(null, BaseGrade.Of("p", "pseudo"));
        Check.Equal<int?>(null, BaseGrade.Of("p", ""));
        Check.True(BaseGrade.Price(80f, BaseGrade.Low) < 80f && BaseGrade.Price(80f, BaseGrade.High) > 80f, "prices");
    }

    public static void ThePillKnowsItsIngredient()
    {
        foreach (var look in new[] { new PillLook("blue", "bolt"), PillLook.First })
        foreach (var extra in new[] { "", "cuke", "motoroil" })
            Check.Equal(extra, PillId.IngredientOf(PillId.For(look, extra)));
        Check.Equal("", PillId.IngredientOf("meth"));
    }

    public static void HeroinHasItsOwnIds()
    {
        Check.True(HeroinId.IsPlain(HeroinId.Plain) && !HeroinId.IsPlain(HeroinId.Base) && !HeroinId.IsPlain(HeroinId.Liquid) && !HeroinId.IsMix(HeroinId.Plain), "ids");
        Check.True(HeroinId.IsMix("grossetomod:mix/abc") && !PillId.IsPill(HeroinId.Plain), "mixes");
    }

    public static void NewsSurviveTheTrip()
    {
        var sent = new PillNews { Color = "green", Stamp = "paw", Ingredient = "cuke", Price = 71 };
        Check.True(PillNews.TryDecode(sent.Encode(), out var got), "decoded");
        Check.Equal("green paw cuke 71", $"{got.Color} {got.Stamp} {got.Ingredient} {got.Price}");
        foreach (var bad in new[] { new PillNews { Color = "red", Stamp = "paw" }, new PillNews { Color = "green", Stamp = "paw", Price = -1 }, new PillNews { Color = "green", Stamp = "paw", Ingredient = new string('a', 300) } })
            Check.True(!PillNews.TryDecode(bad.Encode(), out _), "refused");
        Check.True(!PillNews.TryDecode(new byte[] { 1, 2, 3 }, out _), "rubbish");
    }
}
