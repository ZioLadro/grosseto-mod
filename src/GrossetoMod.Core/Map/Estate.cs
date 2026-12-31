using System.Numerics;

namespace GrossetoMod.Core.Map;

/// <param name="Code">Part of the save. Never change it.</param>
/// <param name="Name">The save file is named after it: the same in every language.</param>
/// <param name="GridId">Part of the saved position of every piece of furniture. Never change it.</param>
public sealed record Deed(string Code, string Name, string GridId, int Staff, IReadOnlyList<(string Dock, string Parking)> Docks, Trade Trade = Trade.None);

/// <summary>A business that can launder money. None is a place to live or work in.</summary>
public enum Trade { None, Laundry, Bar, CarWash }

/// <summary>Something for sale: rooms at the ground floor behind a street wall, with a floor made of squares.</summary>
public interface IEstate
{
    Deed Deed { get; }
    /// <summary>The street wall: x to the right along the street, z out of the house.</summary>
    Frame Front { get; }
    float Left { get; }
    float Right { get; }
    float Depth { get; }
    float Height { get; }
    /// <summary>Free squares of the floor, as column and row.</summary>
    IReadOnlyList<(int X, int Y)> Tiles { get; }
    Vector3 Tile(int x, int y);
    Vector3 Doorstep { get; }
    Vector3 Inside { get; }
    Vector3 Middle { get; }
    /// <summary>Where the laundering station of a business stands: the first of its squares, and its turn.</summary>
    (int X, int Y, int Degrees)? Counter { get; }
    /// <summary>For the "for sale" sign.</summary>
    Vector3 Sign { get; }
    IEnumerable<Vector3> Lamps { get; }
    float LampRange { get; }
    /// <summary>White light, as in the places for work of Hyland Point. Homes have a warm one.</summary>
    bool White { get; }
    /// <summary>Middle of the door along the street wall, and its size.</summary>
    Vector3 Door { get; }
    /// <summary>A gate that rolls up instead of a door.</summary>
    bool Rolling { get; }
    /// <summary>Where the samples of paint and floors hang: the middle of their board on the wall, looking into the room. Null where nothing can be changed.</summary>
    Frame? Samples { get; }
    /// <summary>From where a room is seen best, at the height of the eyes, looking along Out. See <see cref="Homes.Rooms"/>.</summary>
    Frame View(string room);
    /// <summary>Water, as in the places of Hyland Point: at the foot of a wall, looking into the room.</summary>
    Frame? Tap { get; }
    /// <summary>The tap is that of a kitchen bench instead of a pipe: <see cref="Tap"/> is the middle of the back of the bench.</summary>
    bool TapInBench { get; }
    /// <summary>On the wall, looking into the room, and the lamps each of them turns on, in the order of <see cref="Lamps"/>. Their order is part of the save.</summary>
    IReadOnlyList<(Frame At, IReadOnlyList<int> Lamps)> Switches { get; }
    /// <summary>The intercom that saves the game, on the wall next to the light switch, looking into the room. Null in the businesses: those of Hyland Point have none either.</summary>
    Frame? Intercom { get; }
    /// <summary>Where the dumpster stands in the street, with its back to the wall. Cleaners take the bags there. Null where nobody works.</summary>
    Frame? Dumpster { get; }
    /// <summary>Where employees wait for work.</summary>
    IReadOnlyList<Vector3> Idle { get; }
    /// <summary>The wall end of every loading dock. The van stands from there outwards.</summary>
    IReadOnlyList<Vector3> Docks { get; }
}

/// <summary>Everything for sale in the town: homes and places for work from the smallest to the largest, then the businesses.</summary>
public static class Estates
{
    /// <summary>Half the size of the board with the samples.</summary>
    public const float SamplesWide = 0.27f, SamplesHigh = 0.2f;
    /// <summary>The dumpster of the game: along the wall, and from the wall outwards.</summary>
    public const float DumpsterWide = 2.25f, DumpsterDeep = 1.3f;

    /// <summary>The upper side of a ceiling. Nobody sees it, but the sun does: without it, what comes through the joints of the walls upstairs draws lines of light in the room.</summary>
    internal static void CloseCeiling(MapMesh mesh, IReadOnlyList<Vector2> outline, float height) => TownHouse.Cap(mesh, outline, height + 0.04f, Paint.RoomCeiling, true);

    /// <summary>The boards around a door, seen from the room.</summary>
    /// <param name="f">The street wall from inside: x along the street, y from the floor.</param>
    internal static void DoorFrame(MapMesh mesh, Frame f, Vector3 door, uint color) => mesh.At(Detail.Near, () =>
    {
        float left = door.X - door.Y / 2f, right = door.X + door.Y / 2f;
        foreach (var x in new[] { left - FrameWide, right }) mesh.Box(f, x, 0f, 0f, x + FrameWide, door.Z, 0.03f, color, back: false);
        mesh.Box(f, left - FrameWide, door.Z, 0f, right + FrameWide, door.Z + FrameWide, 0.03f, color, back: false);
    });

    internal const float FrameWide = 0.09f;

    /// <summary>Six squares of what the catalogue has, on a wooden board.</summary>
    internal static void DrawSamples(MapMesh mesh, Frame f) => mesh.At(Detail.Near, () =>
    {
        mesh.Box(f, -SamplesWide, -SamplesHigh, 0f, SamplesWide, SamplesHigh, 0.02f, Paint.DarkCounter, back: false);
        var samples = new[] { Paint.FloralPaper, Paint.GreenDado, Paint.WallSquares, Paint.CounterWood, Paint.PaleCounter, Paint.SheetMetal };
        for (var i = 0; i < samples.Length; i++)
        {
            float x = (i % 3 - 1) * 0.165f, y = i < 3 ? 0.085f : -0.085f;
            mesh.Box(f, x - 0.07f, y - 0.07f, 0.02f, x + 0.07f, y + 0.07f, 0.032f, samples[i], back: false);
        }
    });

    public static IReadOnlyList<IEstate> All(MapLayout layout) => new IEstate[] { new Flat(layout) }.Concat(Shed.All(layout)).ToList();

    public static IReadOnlyList<IEstate> Read(string layoutJson) => All(OldTown.Plan(layoutJson));

    public static bool Owns(long id) => id == Flat.HouseId || Shed.Owns(id);
}
