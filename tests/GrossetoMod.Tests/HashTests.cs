using GrossetoMod.Core.Hash;

public static class HashTests
{
    private static int[] Weed(int quality) => Enumerable.Repeat(quality, HashFormula.WeedPerCycle).ToArray();
    private static int[] Scraps(int quality) => Enumerable.Repeat(quality, HashFormula.ScrapsPerCycle).ToArray();

    public static void EqualIngredientsKeepTheirQuality()
    {
        for (var q = 0; q <= 4; q++) Check.Equal(q, HashFormula.Quality(Weed(q), Scraps(q)));
    }

    public static void WeedCountsMoreThanScraps()
    {
        // 0.6 x 4 = 2.4 and 0.4 x 4 = 1.6: both round to 2. With 3: 1.8 and 1.2.
        Check.Equal(2, HashFormula.Quality(Weed(4), Scraps(0)));
        Check.Equal(2, HashFormula.Quality(Weed(0), Scraps(4)));
        Check.Equal(2, HashFormula.Quality(Weed(3), Scraps(0)));
        Check.Equal(1, HashFormula.Quality(Weed(0), Scraps(3)));
        // 0.6 x 3 + 0.4 x 2 = 2.6
        Check.Equal(3, HashFormula.Quality(Weed(3), Scraps(2)));
        Check.Equal(2, HashFormula.Quality(Weed(2), Scraps(3)));
    }

    public static void MixedPiecesAreAveraged()
    {
        // 0.6 x 2.2 + 0.4 x 2.9 = 2.48, one better scrap makes 2.52
        Check.Equal(2, HashFormula.Quality(new[] { 2, 2, 2, 2, 3 }, new[] { 3, 3, 3, 3, 3, 3, 3, 3, 3, 2 }));
        Check.Equal(3, HashFormula.Quality(new[] { 2, 2, 2, 2, 3 }, new[] { 3, 3, 3, 3, 3, 3, 3, 3, 3, 3 }));
    }

    public static void BothIngredientsAreRequired()
    {
        foreach (var (weed, scraps) in new[] { (Weed(2), Array.Empty<int>()), (Array.Empty<int>(), Scraps(2)), (Weed(2), new int[9]), (Weed(5), Scraps(2)), (Weed(2), Scraps(-1)) })
        {
            var refused = false;
            try { HashFormula.Quality(weed, scraps); }
            catch (ArgumentException) { refused = true; }
            Check.True(refused, $"accepted {weed.Length} weed and {scraps.Length} scraps");
        }
    }

    public static void BetterQualityGivesMorePieces()
    {
        for (var q = 0; q <= 4; q++) Check.Equal(q + 2, HashFormula.Pieces(q, PressResult.Normal));
    }

    public static void ThePressChangesOnePiece()
    {
        Check.Equal(2, HashFormula.Pieces(0, PressResult.Perfect));
        Check.Equal(4, HashFormula.Pieces(1, PressResult.Perfect));
        Check.Equal(7, HashFormula.Pieces(4, PressResult.Perfect));
        Check.Equal(1, HashFormula.Pieces(0, PressResult.Poor));
        Check.Equal(5, HashFormula.Pieces(4, PressResult.Poor));
    }

    /// <summary>The balance the player asked for, with the values of the game's own varieties and of rich mixes.</summary>
    public static void BadIngredientsLoseMoneyAndGoodOnesEarn()
    {
        foreach (var weed in new[] { 35, 38, 39, 40, 43, 44, 63, 120, 180 })
        {
            double Earned(int quality, PressResult press) =>
                HashFormula.Pieces(quality, press) * HashFormula.Price(weed, 2) - HashFormula.WeedPerCycle * weed;
            foreach (var press in Enum.GetValues<PressResult>()) Check.True(Earned(0, press) < 0, $"trash earns with weed at {weed}, {press}");
            for (var q = 2; q <= 4; q++)
            {
                Check.True(Earned(q, PressResult.Normal) > 0 && Earned(q, PressResult.Poor) > 0, $"quality {q} loses with weed at {weed}");
                Check.True(Earned(q, PressResult.Normal) > Earned(q - 1, PressResult.Normal), $"quality {q} earns no more than {q - 1}");
            }
        }
    }

    public static void ThePriceStaysWithinTheGameLimits()
    {
        Check.Equal(76, HashFormula.Price(38, 2));
        Check.Equal(999, HashFormula.Price(700, 2));
        Check.Equal(1, HashFormula.Price(0, 2));
        Check.Equal(1, HashFormula.Price(double.NaN, 2));
    }

    public static void EveryVarietyHasItsOwnPermanentId()
    {
        var kush = HashId.For("ogkush", new[] { "calming" });
        Check.Equal(kush, HashId.For("OGKush", new[] { "Calming" }));
        Check.True(kush.StartsWith("grossetomod:hash/ogkush-") && kush.Length == "grossetomod:hash/ogkush-".Length + 8, kush);
        Check.Equal(HashId.For("mix", new[] { "a", "b" }), HashId.For("mix", new[] { "b", "a" }));
        var ids = new[] { kush, HashId.For("ogkush", new[] { "calming", "spicy" }), HashId.For("perché!", new[] { "a" }), HashId.For("perch", new[] { "a" }), HashId.For("大麻", new[] { "a" }) };
        Check.Equal(ids.Length, ids.Distinct().Count());
        Check.True(ids.All(id => id.All(c => c is >= 'a' and <= 'z' or >= '0' and <= '9' or ':' or '/' or '-')), string.Join(" ", ids));
    }
}
