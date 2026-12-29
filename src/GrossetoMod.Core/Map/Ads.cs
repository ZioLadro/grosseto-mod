namespace GrossetoMod.Core.Map;

/// <summary>
/// Invented adverts, shop signs (the real names, without logos) and writings of Grosseto, all on one sheet (Data/ads.png, drawn by tools/Ads).
/// Names that start with <see cref="GameMark"/> are pictures of Hyland Point instead, found by the name of their material.
/// </summary>
public static class Ads
{
    /// <summary>Of the sheet, in pixels.</summary>
    public const int Side = 2048, Tall = 2760;
    public const string GameMark = "game:";
    /// <summary>Width divided by height.</summary>
    public const float PosterShape = 384f / 544f, WritingShape = 384f / 264f, SignShape = 456f / 108f;

    public static readonly IReadOnlyList<string> Posters = new[] { "sagra", "zanzanil", "frizione", "amaro", "materassi", "motorino", "tasselli", "terme", "acqua", "trattore", "latino", "pescheria", "teatro" };
    public static readonly IReadOnlyList<string> Writings = new[] { "maremma", "kety", "paga", "dorme" };

    /// <summary>What a shop without a known name is, with the colour of its sign for whoever sees it from afar.</summary>
    public static readonly IReadOnlyList<(string Name, uint Color)> Shops = new (string, uint)[]
    {
        ("shop bar", 0x7A2F28), ("shop bakery", 0xB98232), ("shop tobacco", 0x1F3F66), ("shop hardware", 0x3D4A50), ("shop butcher", 0x8A2230), ("shop driving", 0x1F4F8A),
        ("shop icecream", 0x2F7F78), ("shop hair", 0x5A3E6B), ("shop optician", 0x2E5E3F), ("shop pizza", 0xA8452A), ("shop gold", 0xC09A2B), ("shop tolet", 0x54606A),
    };

    /// <summary>Shops of the real town, see <see cref="RealShops"/>: the names are those of map.json.</summary>
    public static readonly IReadOnlyList<string> Named = new[]
    {
        "13 Gobbi Pub", "Al numero nove", "Archetto Pizza Taxi", "Bar Gallery Cafe", "Bistrot 19", "Caffé Carducci",
        "Caffè Ricasoli", "Canapone", "Capolinaro", "Comix Café", "Farmacia Billi", "Farmacia Severi",
        "Gamepeople", "Hotel Bastiani", "I Borgia", "Il Mattarello", "Il Melograno", "Irish Soul Pub",
        "JAB", "L'Etrusco", "L'uva e il malto", "La bocca della verità", "La Luna", "Poke Flash",
        "QB - Bar Libreria", "rudeness", "San Martino Café", "Sol caffé", "Teatro degli Industri",
    };

    /// <summary>The shops of the mod, see <see cref="Stalls"/>: no other wall may have these signs.</summary>
    public static readonly IReadOnlyList<string> OwnShops = Core.Shops.TownShops.All.Select(s => "shop " + s).ToArray();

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
        var signs = Shops.Select(s => s.Name).Concat(OwnShops).Append(PoliceHouse.Sign).Concat(Named.Select(RealShops.SignOf)).ToList();
        for (var i = 0; i < signs.Count; i++) places[signs[i]] = (8 + i % 5 * 408, 1692 + i / 5 * 118, 384, 91);
        return places;
    }
}
