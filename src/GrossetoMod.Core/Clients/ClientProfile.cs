using System.Text.Json;

namespace GrossetoMod.Core.Clients;

/// <summary>One entry of clients.json. Qualities go from 0 (trash) to 4 (heavenly).</summary>
public sealed class ClientProfile
{
    public string Id { get; set; } = "";
    public int WeeklyBudgetMin { get; set; }
    public int WeeklyBudgetMax { get; set; }
    public int MinQuality { get; set; }
    /// <summary>Preferred first. Anything else is only asked for when none of these is on sale.</summary>
    public string[] Drugs { get; set; } = Array.Empty<string>();
    /// <summary>First offer, relative to the market value.</summary>
    public double PriceFactor { get; set; } = 1;
    public double MaxPriceFactor { get; set; } = 1;
    /// <summary>How many times the player can ask for more.</summary>
    public int PriceRounds { get; set; } = 1;
    public int PunctualityPercent { get; set; } = 100;
    public int PatienceMinutes { get; set; } = 60;
    public int VisitsPerWeek { get; set; } = 2;

    public static List<ClientProfile> Parse(string json)
    {
        var profiles = JsonSerializer.Deserialize<List<ClientProfile>>(json) ?? new List<ClientProfile>();
        foreach (var p in profiles)
            if (p.Id.Length == 0 || p.WeeklyBudgetMin <= 0 || p.WeeklyBudgetMax < p.WeeklyBudgetMin || p.VisitsPerWeek <= 0
                || p.PriceFactor <= 0 || p.MaxPriceFactor < p.PriceFactor || p.PatienceMinutes <= 0 || p.PriceRounds <= 0)
                throw new FormatException($"clients.json: invalid values for '{p.Id}'");
        return profiles;
    }
}
