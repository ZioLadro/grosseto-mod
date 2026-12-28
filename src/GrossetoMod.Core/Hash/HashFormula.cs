namespace GrossetoMod.Core.Hash;

/// <summary>How the manual press went.</summary>
public enum PressResult { Normal, Perfect, Poor }

/// <summary>Quality, yield and price of the hash. Qualities are the game's: 0 Trash, 1 Poor, 2 Standard, 3 Premium, 4 Heavenly.</summary>
public static class HashFormula
{
    public const int ScrapsPerCycle = 10, WeedPerCycle = 5;
    public const int MinPrice = 1, MaxPrice = 999;
    private const int BestQuality = 4;
    private const decimal WeedWeight = 0.6m;

    /// <param name="weed">The quality of each of the five pieces of weed.</param>
    /// <param name="scraps">The quality of each of the ten scraps.</param>
    public static int Quality(IReadOnlyCollection<int> weed, IReadOnlyCollection<int> scraps)
    {
        if (weed.Count != WeedPerCycle || scraps.Count != ScrapsPerCycle)
            throw new ArgumentException($"A cycle takes {WeedPerCycle} weed and {ScrapsPerCycle} scraps, not {weed.Count} and {scraps.Count}.");
        if (weed.Concat(scraps).Any(q => q is < 0 or > BestQuality)) throw new ArgumentException("Unknown quality.");
        // Decimals: with floating point a score could fall on the wrong side of a half.
        var score = WeedWeight * weed.Sum() / WeedPerCycle + (1m - WeedWeight) * scraps.Sum() / ScrapsPerCycle;
        return (int)Math.Round(score, MidpointRounding.AwayFromZero);
    }

    /// <summary>Pieces from one cycle. A perfect press adds nothing to the lowest quality, or bad ingredients would never lose money.</summary>
    public static int Pieces(int quality, PressResult press)
    {
        if (quality is < 0 or > BestQuality) throw new ArgumentOutOfRangeException(nameof(quality));
        var pieces = quality + 2;
        return press switch
        {
            PressResult.Perfect when quality > 0 => pieces + 1,
            PressResult.Poor => Math.Max(1, pieces - 1),
            _ => pieces,
        };
    }

    /// <summary>The price of a hash mixed with an ingredient: the same as pressing a weed with those effects.</summary>
    /// <param name="source">The price of the hash before mixing.</param>
    /// <param name="valueBefore">What the game says weed with the old effects is worth.</param>
    /// <param name="valueAfter">The same with the new effects.</param>
    public static int MixedPrice(double source, double valueBefore, double valueAfter) =>
        Price(valueAfter, valueBefore > 0 ? source / valueBefore : 0);

    /// <summary>Within the game's price limits.</summary>
    public static int Price(double weedValue, double multiplier)
    {
        var price = weedValue * multiplier;
        return double.IsFinite(price) ? (int)Math.Round(Math.Clamp(price, MinPrice, MaxPrice), MidpointRounding.AwayFromZero) : MinPrice;
    }
}
