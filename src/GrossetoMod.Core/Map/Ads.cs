namespace GrossetoMod.Core.Map;

/// <summary>
/// Invented adverts, shop signs (the real names, without logos) and writings of Grosseto, all on one sheet (Data/ads.png, drawn by tools/Ads).
/// Names that start with <see cref="GameMark"/> are pictures of Hyland Point instead, found by the name of their material.
/// </summary>
public static class Ads
{
    /// <summary>Of the sheet, in pixels.</summary>
    public const int Side = 2048, Tall = 5800;
    public const string GameMark = "game:";
    /// <summary>Width divided by height.</summary>
    public const float PosterShape = 384f / 544f, WritingShape = 384f / 264f, SignShape = 456f / 108f;

    public static readonly IReadOnlyList<string> Posters = new[] { "sagra", "zanzanil", "frizione", "amaro", "materassi", "motorino", "tasselli", "terme", "acqua", "trattore", "latino", "pescheria", "teatro" };
    public static readonly IReadOnlyList<string> Writings = new[] { "maremma", "kety", "paga", "dorme" };

    /// <summary>The shops of the mod, see <see cref="Stalls"/>: no other wall may have these signs.</summary>
    public static readonly IReadOnlyList<string> OwnShops = new[] { Core.Shops.TownShops.Grocery, Core.Shops.TownShops.Furniture, Core.Shops.TownShops.Market }.Select(Stalls.SignOf).ToArray();

    /// <summary>The shops that came later, with invented names. The last of the sheet.</summary>
    public static readonly IReadOnlyList<string> OwnServices = new[] { Core.Shops.TownShops.Pawn, Core.Shops.TownShops.Paint, Core.Shops.TownShops.Surgeon, Core.Shops.TownShops.Garden }.Select(Stalls.SignOf).ToArray();

    /// <summary>The businesses for sale, with invented names.</summary>
    public static readonly IReadOnlyList<string> OwnTrades = new[] { Trade.Laundry, Trade.Bar, Trade.CarWash }.Select(SignOf).ToArray();

    public static string SignOf(Trade trade) => "trade " + trade;

    /// <summary>Adverts of Hyland Point that also reached Grosseto.</summary>
    public static readonly IReadOnlyList<string> FromTheGame = new[] { "Cuke banner mat off", "Taco tickler mat off", "HAM legal services banner mat off", "Rays realty banner off", "Lenny banner mat off" }.Select(n => GameMark + n).ToArray();
    public static readonly IReadOnlyList<string> GameWritings = new[] { "Graffiti_King_Mat", "Graffiti_AK_Mat", "Graffiti_STH_Mat", "Graffiti_Throne_Mat", "Graffiti_PeaceIcon_Mat", "Graffiti_LegalizeRanch_Mat" }.Select(n => GameMark + n).ToArray();
    /// <summary>Damp and dirt on the walls.</summary>
    public static readonly IReadOnlyList<string> Stains = new[] { "grime stain 0", "grime stain 7", "grime stain 8", "grime stain 9" }.Select(n => GameMark + n).ToArray();

    private static readonly Dictionary<string, (int X, int Y, int W, int H)> Places = Lay();

    public static IEnumerable<string> Names => Places.Keys;

    /// <summary>Where a picture lies on the sheet, 0 to 1 from the bottom left.</summary>
    public static (float X0, float Y0, float X1, float Y1) Find(string name)
    {
        var (x, y, w, h) = Places[name];
        // Half a pixel in, so that the neighbours do not bleed.
        const float half = 0.5f;
        return ((x + half) / Side, 1f - (y + h - half) / Tall, (x + w - half) / Side, 1f - (y + half) / Tall);
    }

    private static Dictionary<string, (int, int, int, int)> Lay()
    {
        var places = new Dictionary<string, (int, int, int, int)>();
        for (var i = 0; i < Posters.Count; i++) places[Posters[i]] = (8 + i % 5 * 408, 8 + i / 5 * 560, 384, 544);
        for (var i = 0; i < Writings.Count; i++) places[Writings[i]] = (8 + (13 + i / 2) % 5 * 408, 8 + (13 + i / 2) / 5 * 560 + i % 2 * 280, 384, 264);
        var signs = OwnShops.Append(PoliceHouse.Sign).Concat(Signs.All.Select(s => RealShops.SignOf(s.Name))).Concat(OwnTrades).Concat(OwnServices).ToList();
        for (var i = 0; i < signs.Count; i++) places[signs[i]] = (8 + i % 5 * 408, 1692 + i / 5 * 100, 384, 91);
        return places;
    }
}
