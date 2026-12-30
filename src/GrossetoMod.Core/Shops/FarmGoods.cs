namespace GrossetoMod.Core.Shops;

/// <summary>What the supplier of Grosseto sells on credit: what a farm needs. Prices and ranks are the game's.</summary>
public static class FarmGoods
{
    public static readonly IReadOnlyList<string> Ids = new[]
    {
        "ogkushseed", "sourdieselseed", "greencrackseed", "granddaddypurpleseed",
        "soil", "longlifesoil", "extralonglifesoil", "fertilizer", "pgr", "speedgrow",
    };

    /// <summary>The countrymen among the clients: at a good relationship they pass his number on, as in Hyland Point.</summary>
    /// <summary>
    /// What a supplier writes and says, by the game's keys. The game fills in what is between braces; the text it keeps for
    /// new characters also has a name and a product that nobody fills in.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, string> Lines = new Dictionary<string, string>
    {
        ["unlocked"] = "", ["dead_drop_requested"] = "{Time}", ["dead_drop_ready"] = "{LocationDescription}", ["request_repayment"] = "{Amount}",
        ["meetings_unlocked"] = "", ["agree_to_meeting"] = "{LocationDescription}", ["meeting_greeting"] = "", ["deliveries_unlocked"] = "",
        ["repayment_explanation"] = "{LocationDescription}", ["received_repayment"] = "{Amount}", ["debt_cleared"] = "", ["debt_reduced"] = "{Amount}",
    };

    public static readonly IReadOnlyList<string> Friends = new[] { "horseman", "cinghio" };
}
