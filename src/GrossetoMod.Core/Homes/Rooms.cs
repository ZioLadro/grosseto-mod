using GrossetoMod.Core.Map;

namespace GrossetoMod.Core.Homes;

/// <summary>What can be done again in a room. The names are part of the save.</summary>
public enum Covering { Walls, Floor, Lamps }

/// <summary>One choice of the catalogue. Pictures and tints are those of <see cref="Paint.Indoors"/>.</summary>
/// <param name="Id">Part of the save. Never change it.</param>
/// <param name="Price">For the smallest room.</param>
/// <param name="Color">Of walls and floors.</param>
/// <param name="Dado">The lower part of the walls in the places for work.</param>
/// <param name="Power">Of lamps, compared with the usual ones.</param>
public sealed record Finish(string Id, Covering Kind, int Price, uint Color = 0, uint Dado = 0, bool White = false, float Power = 1f);

/// <param name="Key">Part of the save. Never change it.</param>
/// <param name="Size">How many times the smallest room.</param>
/// <param name="HasDado">The lower part of the walls has its own colour.</param>
public sealed record Room(string Key, string Estate, float Size, bool HasDado, string Walls, string Floor, string Lamps)
{
    /// <summary>What was there when the place was built.</summary>
    public string First(Covering kind) => kind switch { Covering.Walls => Walls, Covering.Floor => Floor, _ => Lamps };
}

/// <summary>The rooms that can be done again, the catalogue and its prices.</summary>
public static class Rooms
{
    public const int Cheapest = 200, Dearest = 2000, MostPercent = 1000;

    /// <summary>The marks on the drawing are made with the order: see <see cref="Mark"/>.</summary>
    public static readonly IReadOnlyList<Room> All = new Room[]
    {
        new("living", "grossetomod_flat", 1f, false, "cream", "boards", "warm"),
        new("bedroom", "grossetomod_flat", 1f, false, "paper", "boards", "warm"),
        new("workshop", "grossetomod_workshop", 1.5f, true, "green_dado", "concrete", "white"),
        new("garage", "grossetomod_garage", 2.5f, true, "green_dado", "concrete", "white"),
        new("warehouse", "grossetomod_warehouse", 4f, true, "grey_dado", "concrete", "white"),
    };

    public static readonly IReadOnlyList<Finish> Catalogue = new Finish[]
    {
        new("cream", Covering.Walls, 200, Paint.RoomWall, Paint.DarkCounter),
        // Without a dado it is only grey: the first of the two is the one offered there.
        new("grey_dado", Covering.Walls, 200, Paint.WorkWall, Paint.GreyDado),
        new("green_dado", Covering.Walls, 200, Paint.WorkWall, Paint.GreenDado),
        new("green", Covering.Walls, 250, Paint.GreenDado, Paint.GreyDado),
        new("paper", Covering.Walls, 300, Paint.FloralPaper, Paint.CounterWood),
        new("squares", Covering.Walls, 350, Paint.WallSquares, Paint.WallSquares),
        new("panels", Covering.Walls, 450, Paint.CounterWood, Paint.DarkCounter),
        new("metal", Covering.Walls, 500, Paint.SheetMetal, Paint.GreyDado),
        new("concrete", Covering.Floor, 200, Paint.WorkFloor),
        new("boards", Covering.Floor, 300, Paint.FloorBoards),
        // Darker than in the bar: under the tubes of a large room they would be all white.
        new("tiles", Covering.Floor, 350, Paint.Shade(Paint.FloorSquares, 0.76f)),
        new("planks", Covering.Floor, 400, Paint.CounterWood),
        new("dark_planks", Covering.Floor, 400, Paint.DarkPlanks),
        new("pale_wood", Covering.Floor, 450, Paint.PaleCounter),
        new("steel", Covering.Floor, 500, Paint.SheetMetal),
        new("warm", Covering.Lamps, 200),
        new("white", Covering.Lamps, 200, White: true),
        new("soft", Covering.Lamps, 250, Power: 0.5f),
    };

    public static Room? Find(string? key) => All.FirstOrDefault(r => r.Key == key);

    public static IEnumerable<Room> Of(string estate) => All.Where(r => r.Estate == estate);

    /// <summary>What a room can have. Two choices that would look the same there are one.</summary>
    public static IEnumerable<Finish> For(Room room, Covering kind) => Catalogue.Where(f => f.Kind == kind)
        .GroupBy(f => kind == Covering.Lamps || room.HasDado ? (object)f.Id : f.Color).Select(g => g.First());

    /// <param name="percent">Of the usual price.</param>
    public static int PriceOf(Room room, Finish finish, int percent) =>
        (int)Math.Round(Math.Clamp(finish.Price * room.Size, Cheapest, Dearest) / 50f, MidpointRounding.AwayFromZero) * 50 * percent / 100;

    /// <summary>Marks the faces of a room that change colour. Zero is everything else.</summary>
    public static int Mark(string key, bool floor = false, bool dado = false)
    {
        for (var i = 0; i < All.Count; i++)
            if (All[i].Key == key) return 1 + i * 3 + (floor ? 1 : dado ? 2 : 0);
        throw new ArgumentException("no room " + key, nameof(key));
    }

    /// <summary>The colours that a choice gives to the marked faces.</summary>
    public static IEnumerable<(int Mark, uint Color)> Paints(Room room, Finish finish)
    {
        if (finish.Kind == Covering.Floor) yield return (Mark(room.Key, floor: true), finish.Color);
        if (finish.Kind != Covering.Walls) yield break;
        yield return (Mark(room.Key), finish.Color);
        if (room.HasDado) yield return (Mark(room.Key, dado: true), finish.Dado);
    }
}

public enum WorkAnswer { Done, NotOwned, NoSuchThing, AlreadyThere, NoMoney }

/// <summary>What the players have chosen: room and covering to the name of the finish. Whatever is missing or unknown is as it was built.</summary>
public static class RoomLooks
{
    private static string KeyOf(Room room, Covering kind) => room.Key + "/" + kind;

    public static Finish Now(IReadOnlyDictionary<string, string> looks, Room room, Covering kind)
    {
        var offered = Rooms.For(room, kind).ToList();
        return looks.TryGetValue(KeyOf(room, kind), out var id) && offered.FirstOrDefault(f => f.Id == id) is { } chosen ? chosen : offered.First(f => f.Id == room.First(kind));
    }

    public static void Set(IDictionary<string, string> looks, Room room, Finish finish) => looks[KeyOf(room, finish.Kind)] = finish.Id;

    /// <summary>What is known of a room.</summary>
    public static IEnumerable<KeyValuePair<string, string>> Of(IReadOnlyDictionary<string, string> looks, Room room) => looks.Where(l => l.Key.StartsWith(room.Key + "/")).ToList();

    /// <summary>One room exactly as it is somewhere else.</summary>
    public static void Copy(IReadOnlyDictionary<string, string> from, IDictionary<string, string> to, Room room)
    {
        foreach (var kind in Enum.GetValues<Covering>())
            if (from.TryGetValue(KeyOf(room, kind), out var id)) to[KeyOf(room, kind)] = id;
            else to.Remove(KeyOf(room, kind));
    }

    public static WorkAnswer Decide(IReadOnlyDictionary<string, string> looks, bool owned, float balance, int percent, Room? room, string? finish, out Finish? wanted)
    {
        wanted = room == null ? null : Enum.GetValues<Covering>().SelectMany(k => Rooms.For(room, k)).FirstOrDefault(f => f.Id == finish);
        if (room == null || wanted == null) return WorkAnswer.NoSuchThing;
        if (!owned) return WorkAnswer.NotOwned;
        if (Now(looks, room, wanted.Kind) == wanted) return WorkAnswer.AlreadyThere;
        return balance < Rooms.PriceOf(room, wanted, percent) ? WorkAnswer.NoMoney : WorkAnswer.Done;
    }
}
