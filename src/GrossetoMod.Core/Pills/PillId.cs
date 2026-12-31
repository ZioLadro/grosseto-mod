namespace GrossetoMod.Core.Pills;

/// <summary>The permanent id of a kind of pill: its look, and the ingredient of the game pressed into it if there is one.</summary>
public static class PillId
{
    public const string Kind = "grossetomod:mdma";
    private const int MaxIngredient = 60;

    public static string For(PillLook look, string ingredient = "") => $"{Kind}/{look.Color}-{look.Stamp}{(ingredient.Length == 0 ? "" : "-" + Clean(ingredient))}";

    public static bool IsPill(string productId) => productId.StartsWith(Kind + "/", StringComparison.OrdinalIgnoreCase);

    /// <summary>Null for anything that is not a pill of ours.</summary>
    public static PillLook? LookOf(string productId)
    {
        if (!IsPill(productId)) return null;
        var parts = productId[(Kind.Length + 1)..].ToLowerInvariant().Split('-');
        return parts.Length >= 2 && new PillLook(parts[0], parts[1]) is { Exists: true } look ? look : null;
    }

    /// <summary>Ids of the game are simple, those of other mods can hold anything.</summary>
    private static string Clean(string id) => new(id.Trim().ToLowerInvariant().Where(c => c is >= 'a' and <= 'z' or >= '0' and <= '9').Take(MaxIngredient).ToArray());
}
