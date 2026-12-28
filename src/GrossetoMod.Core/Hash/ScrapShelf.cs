namespace GrossetoMod.Core.Hash;

/// <summary>Where a botanist leaves the scraps.</summary>
public static class ScrapShelf
{
    /// <param name="slots">For each slot of the container: how many scraps of this kind it can take, and whether it is empty.</param>
    /// <returns>How many to put in each slot. The last empty slot is left to the harvest.</returns>
    public static int[] Share(int scraps, IReadOnlyList<(int room, bool empty)> slots)
    {
        var result = new int[slots.Count];
        var empty = slots.Count(s => s.empty);
        // First on top of scraps that are already there.
        foreach (var wantEmpty in new[] { false, true })
            for (var i = 0; i < slots.Count && scraps > 0; i++)
            {
                if (slots[i].empty != wantEmpty || slots[i].room <= 0 || wantEmpty && empty < 2) continue;
                if (wantEmpty) empty--;
                result[i] = Math.Min(scraps, slots[i].room);
                scraps -= result[i];
            }
        return result;
    }
}
