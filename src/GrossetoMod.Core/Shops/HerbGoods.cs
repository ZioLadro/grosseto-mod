using GrossetoMod.Core.Pills;

namespace GrossetoMod.Core.Shops;

/// <summary>What the old herbalist sells on credit: the seeds that nobody else has, and what they grow in. Her lines have the same keys as <see cref="FarmGoods.Lines"/>.</summary>
public static class HerbGoods
{
    public static readonly IReadOnlyList<string> Ids = new[] { HeroinId.Seed, "longlifesoil", "extralonglifesoil", "fertilizer" };

    /// <summary>Two who buy heroin: at a good relationship they pass her number on.</summary>
    public static readonly IReadOnlyList<string> Friends = new[] { "b8", "zladro" };
}
