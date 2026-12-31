namespace GrossetoMod.Core.Pills;

/// <summary>The permanent ids of the heroin: written into save files, never change them.</summary>
public static class HeroinId
{
    public const string Kind = "grossetomod:heroin", Plain = Kind + "/plain", Base = "grossetomod:heroinbase", Liquid = "grossetomod:liquidheroin";
    /// <summary>What S1API calls the mixes of every kind of ours.</summary>
    public const string Mixes = "grossetomod:mix/";

    public static bool IsPlain(string productId) => productId.StartsWith(Kind + "/", StringComparison.OrdinalIgnoreCase);
    public static bool IsMix(string productId) => productId.StartsWith(Mixes, StringComparison.OrdinalIgnoreCase);
}
