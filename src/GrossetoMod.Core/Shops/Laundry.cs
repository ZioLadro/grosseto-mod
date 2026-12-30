namespace GrossetoMod.Core.Shops;

/// <summary>Cash on its way to the bank account.</summary>
/// <param name="Minutes">Of the game, since it started.</param>
public sealed record Wash(float Amount, int Minutes);

/// <summary>The rules of laundering, the same for the host and for the others. Everything else is the game's.</summary>
public static class Laundry
{
    /// <summary>The game's own least amount.</summary>
    public const float Least = 10f;

    /// <summary>Host only: two players at the same counter could both see the last free place.</summary>
    public static bool Accepts(bool owned, float capacity, float running, float amount) =>
        owned && float.IsFinite(amount) && amount >= Least && running + amount <= capacity + 0.5f;

    /// <summary>What a guest has to add so that every amount of the host is there once. What the guest has more of ends by itself.</summary>
    public static IReadOnlyList<Wash> Missing(IEnumerable<Wash> mine, IEnumerable<Wash> hosts)
    {
        var left = mine.Select(w => w.Amount).ToList();
        return hosts.Where(w => !left.Remove(w.Amount)).ToList();
    }
}
