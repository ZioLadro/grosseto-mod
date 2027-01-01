using GrossetoMod.Core.Clients;

namespace GrossetoMod.Core.Shops;

/// <summary>Opening hours in minutes since midnight. A shop that closes before it opens is a night shop.</summary>
public sealed record ShopHours(int Open, int Close)
{
    /// <param name="minute">Absolute, see <see cref="GameClock"/>.</param>
    public bool IsOpen(int minute)
    {
        var time = minute % GameClock.Day;
        return Open < Close ? time >= Open && time < Close : time >= Open || time < Close;
    }
}

public static class TownShops
{
    /// <summary>Part of the names in save files and network messages: never change them.</summary>
    public const string Grocery = "grocery", Furniture = "furniture", Market = "market", Barber = "barber", Clothes = "clothes", Tattoo = "tattoo", Pawn = "pawn", Paint = "paint", Surgeon = "surgeon", Skate = "skate", Garden = "garden";

    public static readonly IReadOnlyList<string> Goods = new[] { Grocery, Furniture, Market, Garden };

    /// <summary>They have the screens of Hyland Point, and a module of their own.</summary>
    public static readonly IReadOnlyList<string> Services = new[] { Barber, Clothes, Tattoo, Pawn, Paint, Skate };

    /// <summary>In the order in which they were added: the numbers of their houses depend on it.</summary>
    public static readonly IReadOnlyList<string> All = new[] { Grocery, Furniture, Market, Barber, Clothes, Tattoo, Pawn, Paint, Surgeon, Skate, Garden };

    /// <summary>The black market is on no map.</summary>
    public static bool OnTheMap(string shop) => shop != Market;

    public static ShopHours HoursOf(string shop) => shop switch
    {
        Grocery => new(7 * 60, 20 * 60),
        Furniture => new(9 * 60, 19 * 60),
        Garden => new(8 * 60, 20 * 60),
        Market => new(22 * 60, 4 * 60),
        Barber => new(9 * 60, 19 * 60),
        Clothes => new(9 * 60, 19 * 60 + 30),
        Tattoo => new(14 * 60, 22 * 60),
        Pawn => new(10 * 60, 18 * 60),
        Paint => new(8 * 60, 18 * 60),
        // As on the sign of the one in Hyland Point, which comes along with its shutter.
        Skate => new(6 * 60, 18 * 60),
        Surgeon => new(9 * 60, 17 * 60),
        _ => throw new ArgumentOutOfRangeException(nameof(shop), shop, "no such shop"),
    };
}
