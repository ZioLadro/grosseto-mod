namespace GrossetoMod.Core.Pills;

/// <summary>The permanent ids of the heroin: written into save files, never change them.</summary>
public static class HeroinId
{
    public const string Kind = "grossetomod:heroin", Plain = Kind + "/plain", Base = "grossetomod:heroinbase", Liquid = "grossetomod:liquidheroin";
    /// <summary>From the pot to the oven. <see cref="Base"/> and <see cref="Liquid"/> are the old way, for the saves that still hold some.</summary>
    public const string Seed = "grossetomod:poppyseed", Pod = "grossetomod:poppypod", PoppyBase = "grossetomod:poppybase";
    /// <summary>What S1API calls the mixes of every kind of ours.</summary>
    public const string Mixes = "grossetomod:mix/";

    public static bool IsPlain(string productId) => productId.StartsWith(Kind + "/", StringComparison.OrdinalIgnoreCase);
    public static bool IsMix(string productId) => productId.StartsWith(Mixes, StringComparison.OrdinalIgnoreCase);
    public static bool IsPod(string? itemId) => string.Equals(itemId, Pod, StringComparison.OrdinalIgnoreCase);
}
