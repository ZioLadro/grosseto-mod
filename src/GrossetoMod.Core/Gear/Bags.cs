namespace GrossetoMod.Core.Gear;

/// <param name="Id">Written into save files: never change it.</param>
/// <param name="Key">Of its texts.</param>
public sealed record Bag(string Id, string Key, int Slots);

/// <summary>What a player can wear to carry more. One at a time.</summary>
public static class Bags
{
    public static readonly Bag FannyPack = new("grossetomod:fannypack", "fannypack", 2), Backpack = new("grossetomod:backpack", "backpack", 4), Duffel = new("grossetomod:duffelbag", "duffelbag", 6);
    public static readonly IReadOnlyList<Bag> All = new[] { FannyPack, Backpack, Duffel };

    /// <summary>Slots of the biggest one. The save and the network count them after the game's own: never fewer.</summary>
    public const int Most = 6;
    /// <summary>The eight pockets and the cash.</summary>
    public const int GamePockets = 9;
    /// <summary>Pockets the officers go through in the game's own time.</summary>
    private const int Searched = 8;

    public static Bag? Of(string? id) => All.FirstOrDefault(b => b.Id == id);

    /// <summary>How many slots can be opened. What is left from a bag that is gone can still be taken out.</summary>
    /// <param name="full">For each slot, whether there is something in it.</param>
    public static int Open(Bag? worn, IReadOnlyList<bool> full)
    {
        var last = 0;
        for (var i = 0; i < full.Count; i++)
            if (full[i]) last = i + 1;
        return Math.Clamp(Math.Max(worn?.Slots ?? 0, last), 0, Most);
    }

    /// <summary>Every slot gets as long as a pocket does without a bag.</summary>
    public static float SearchSeconds(float usual, int slots) => usual * (Searched + Math.Clamp(slots, 0, Most)) / Searched;
}
