namespace GrossetoMod.Core.Clients;

/// <param name="Units">Doses in each package.</param>
/// <param name="Count">Packages of this kind in the slot.</param>
public sealed record PackageStack(int Units, int Count, int Quality);

public static class HandoverPlan
{
    /// <summary>
    /// How many packages to take from each stack to make exactly the needed doses, or null if
    /// it cannot be done without opening a package. Uses the lowest acceptable quality first.
    /// </summary>
    public static int[]? Find(IReadOnlyList<PackageStack> stacks, int needed, int minQuality)
    {
        var order = Enumerable.Range(0, stacks.Count)
            .Where(i => stacks[i].Quality >= minQuality && stacks[i].Units > 0 && stacks[i].Count > 0)
            .OrderBy(i => stacks[i].Quality).ThenByDescending(i => stacks[i].Units)
            .ToList();
        var taken = new int[stacks.Count];
        var deadEnds = new HashSet<(int, int)>();
        return needed > 0 && Fill(0, needed) ? taken : null;

        bool Fill(int position, int left)
        {
            if (left == 0) return true;
            if (position == order.Count || deadEnds.Contains((position, left))) return false;
            var index = order[position];
            var stack = stacks[index];
            for (var n = Math.Min(stack.Count, left / stack.Units); n >= 0; n--)
            {
                taken[index] = n;
                if (Fill(position + 1, left - n * stack.Units)) return true;
            }
            taken[index] = 0;
            deadEnds.Add((position, left));
            return false;
        }
    }
}
