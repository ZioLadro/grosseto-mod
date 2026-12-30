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
    /// <summary>Where employees wait for work.</summary>
    IReadOnlyList<Vector3> Idle { get; }
    /// <summary>The wall end of every loading dock. The van stands from there outwards.</summary>
    IReadOnlyList<Vector3> Docks { get; }
}

/// <summary>Everything for sale in the town: homes and places for work from the smallest to the largest, then the businesses.</summary>
public static class Estates
{
    public static IReadOnlyList<IEstate> All(MapLayout layout) => new IEstate[] { new Flat(layout) }.Concat(Shed.All(layout)).ToList();

    public static IReadOnlyList<IEstate> Read(string layoutJson) => All(OldTown.Plan(layoutJson));

    public static bool Owns(long id) => id == Flat.HouseId || Shed.Owns(id);
}
