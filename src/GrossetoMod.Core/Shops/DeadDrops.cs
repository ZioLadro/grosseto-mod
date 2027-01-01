using System.Numerics;

namespace GrossetoMod.Core.Shops;

/// <summary>A box on a wall of the town where the supplier leaves the goods, or takes the money.</summary>
/// <param name="Key">For the texts, and part of the ids written into save files: never change it.</param>
/// <param name="Number">Part of the ids written into save files: never change it.</param>
/// <param name="Wall">On the face of the wall, in the town.</param>
/// <param name="Degrees">Where the box looks: away from the wall.</param>
public sealed record DropSpot(string Key, int Number, Vector3 Wall, float Degrees)
{
    public string Id => DeadDrops.Prefix + Key;

    public string Guid => $"6f1b1a52-7c1e-4d0b-9a36-{400 + Number:000000000000}";

    /// <summary>The game registers the box and what is inside it one by one.</summary>
    public string ContentsGuid => $"6f1b1a52-7c1e-4d0b-9a36-{450 + Number:000000000000}";

    public Vector3 Out => new(MathF.Sin(Degrees * MathF.PI / 180f), 0f, MathF.Cos(Degrees * MathF.PI / 180f));
}

/// <summary>Where the supplier of Grosseto leaves the goods, and how one of the boxes is chosen.</summary>
public static class DeadDrops
{
    public const string Prefix = "grossetomod_drop_";

    /// <summary>One for each stack: the game loses what does not fit.</summary>
    public const int Slots = 10;

    /// <summary>Out of the way: behind the houses, at the foot of the walls, inside the fortress.</summary>
    public static readonly IReadOnlyList<DropSpot> All = new DropSpot[]
    {
        new("sanfrancesco", 0, new(13.65f, 1.1f, 147.94f), -21.5f),
        new("spedale", 1, new(39.65f, 1.1f, 157.01f), 166.2f),
        new("bigi", 2, new(-2.94f, 1.1f, 130.17f), -24.1f),
        new("fortezza", 3, new(142.77f, 5.7f, 135.63f), 60.4f),
        new("dante", 4, new(19.09f, 1.1f, -3.1f), -109.8f),
        new("rampa", 5, new(125.52f, 1.1f, 102.71f), 60f),
        new("mazzini", 6, new(-100.56f, 1.1f, 103.3f), 180f),
        new("mulino", 7, new(-44.33f, 1.1f, -18.21f), -132.7f),
        new("amiata", 8, new(166.79f, 1.1f, 102.89f), 149.5f),
    };

    /// <summary>For the money only: the goods never end up here.</summary>
    public static readonly DropSpot Stash = new("cassa", 20, new(-76.2f, 1.1f, -5.94f), 122.8f);

    /// <summary>The same for the herbalist.</summary>
    public static readonly DropSpot HerbStash = new("erbe", 22, new(22.62f, 1.1f, 25.95f), 9f);

    /// <summary>Where the gang wants its tribute: nobody else uses it.</summary>
    public static readonly DropSpot Tribute = new("maremmani", 21, new(-12.81f, 1.1f, 58.96f), 156.9f);

    /// <summary>The crates for the port. They stand on the ground: see <see cref="Map.PortCrates"/>.</summary>
    public static readonly DropSpot Port = new("porto", 23, new(76.87f, -0.05f, -68.04f), 320f);

    /// <summary>A whole load, even in small packs: the most that the game allows.</summary>
    public const int PortSlots = 20;

    /// <summary>Those that hang on a wall.</summary>
    public static IEnumerable<DropSpot> Hung => All.Append(Stash).Append(Tribute).Append(HerbStash);

    /// <summary>In the order in which every PC makes them.</summary>
    public static IEnumerable<DropSpot> Everything => Hung.Append(Port);

    /// <summary>Whether a supplier may leave goods in it.</summary>
    public static bool ForGoods(string? id) => All.Any(b => b.Id == id);

    public static bool IsOurs(string? id) => id?.StartsWith(Prefix, StringComparison.Ordinal) == true;

    /// <summary>
    /// The game's own rule: never the nearest to the player, then one of the nearer half. Its rounding is part of it,
    /// so that the suppliers of Hyland Point choose exactly as they do without the mod.
    /// </summary>
    /// <param name="empty">How many boxes are empty.</param>
    /// <returns>Places in the list of the empty ones, nearest first, from which one is drawn.</returns>
    public static IReadOnlyList<int> Candidates(int empty)
    {
        var left = Enumerable.Range(1, Math.Max(0, empty - 1)).ToList();
        left.RemoveRange(left.Count / 2, left.Count / 2);
        return left;
    }

    /// <summary>The same for Grosseto, where the last empty box is good too: the order would be lost.</summary>
    public static IReadOnlyList<int> OurCandidates(int empty) => empty == 1 ? new[] { 0 } : Candidates(empty);
}
