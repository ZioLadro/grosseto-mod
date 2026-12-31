using System.Text.Json;

namespace GrossetoMod.Core.Clients;

/// <summary>A place of the town where a client goes, and when. Times are the game's, for example 1830.</summary>
public sealed class Stop
{
    public int From { get; set; }
    /// <summary>One of <see cref="Map.MapMesh.Places"/>.</summary>
    public string At { get; set; } = "";
}

/// <summary>One entry of clients.json. Qualities go from 0 (trash) to 4 (heavenly).</summary>
public sealed class ClientProfile
{
    public string Id { get; set; } = "";
    /// <summary>The client who knows this one. Empty for those anybody can meet in town.</summary>
    public string IntroducedBy { get; set; } = "";
    /// <summary>Last three digits of the phone number: all that is seen of the client until the contact is saved.</summary>
    public string Number { get; set; } = "";
    public int WeeklyBudgetMin { get; set; }
    public int WeeklyBudgetMax { get; set; }
    public int MinQuality { get; set; }
    /// <summary>Preferred first. Anything else is only asked for when none of these is on sale.</summary>
    public string[] Drugs { get; set; } = Array.Empty<string>();
    /// <summary>The favourite pill of those who have MDMA among their drugs. Nobody else has one.</summary>
    public Pills.PillLook? Pill { get; set; }
    /// <summary>What a friend adds to the orders in town.</summary>
    public int VisitsPerWeek { get; set; } = 2;

    // The game's own appointments.
    public int OrdersPerWeekMin { get; set; } = 1;
    public int OrdersPerWeekMax { get; set; } = 3;
    public int OrderTime { get; set; } = 1200;
    /// <summary>Favourite effects, by the game's ids.</summary>
    public string[] Effects { get; set; } = Array.Empty<string>();

    /// <summary>The house is the nearest free front door to this place.</summary>
    public string Home { get; set; } = "";
    public int LeavesHome { get; set; } = 900;
    public int BackHome { get; set; } = 2300;
    public Stop[] Stops { get; set; } = Array.Empty<Stop>();

    /// <summary>From coming back until going out again.</summary>
    public int MinutesAtHome => (GameClock.Absolute(1, LeavesHome) - GameClock.Absolute(0, BackHome) - 1) % GameClock.Day + 1;

    /// <summary>How many of a friend's appointments, out of 100, are at the player's door.</summary>
    public int HomePercent => 100 * VisitsPerWeek / (VisitsPerWeek + OrdersPerWeekMax);

    /// <summary>The game goes from the least to the most as the client grows fond of the player.</summary>
    public int OrdersOfAFriend => Math.Min(7, OrdersPerWeekMax + VisitsPerWeek);

    /// <summary>In a week, in town and at the door together.</summary>
    public int BudgetOfAFriend => WeeklyBudgetMax + (WeeklyBudgetMin + WeeklyBudgetMax) / 2;

    /// <summary>How much a drug is liked, from -1 to 1, as the game counts it. All of them smoke.</summary>
    public float Affinity(string drug)
    {
        var place = Array.IndexOf(Drugs, drug);
        return place == 0 ? 0.8f : place > 0 ? 0.55f : drug == "Marijuana" ? 0.35f : -0.1f;
    }

    public static List<ClientProfile> Parse(string json)
    {
        var profiles = JsonSerializer.Deserialize<List<ClientProfile>>(json) ?? new List<ClientProfile>();
        foreach (var p in profiles)
            if (p.Id.Length == 0 || p.WeeklyBudgetMin <= 0 || p.WeeklyBudgetMax < p.WeeklyBudgetMin || p.VisitsPerWeek <= 0
                || p.OrdersPerWeekMin <= 0 || p.OrdersPerWeekMax < p.OrdersPerWeekMin || p.OrdersPerWeekMax > 7
                || p.Home.Length == 0 || p.Stops.Length == 0 || p.Stops[0].From != p.LeavesHome
                || p.Number.Length != 3 || !p.Number.All(c => c is >= '0' and <= '9') || profiles.Count(q => q.Number == p.Number) != 1
                || p.Drugs.Contains("MDMA") != (p.Pill is { Exists: true })
                || p.IntroducedBy.Length > 0 && profiles.All(q => q.Id != p.IntroducedBy))
                throw new FormatException($"clients.json: invalid values for '{p.Id}'");
        return profiles;
    }
}
