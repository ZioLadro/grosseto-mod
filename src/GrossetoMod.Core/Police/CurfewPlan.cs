using GrossetoMod.Core.Clients;

namespace GrossetoMod.Core.Police;

/// <summary>
/// Under curfew the gates of the town are guarded, all but one: which one changes every night, so there is always a
/// way in and out without being seen.
/// </summary>
public static class CurfewPlan
{
    public const int Guards = 2;

    /// <summary>The hours of the game's own curfew.</summary>
    public const int From = 21 * 60, Until = 5 * 60;

    /// <summary>Game minutes on one side of a gate before crossing to the other.</summary>
    public const int MinutesPerSide = 30;

    /// <summary>A gate, and the known places where its guard stands in turn.</summary>
    public sealed record Post(string Gate, IReadOnlyList<string> Places);

    public static readonly IReadOnlyList<Post> Posts = new Post[]
    {
        new("Porta Vecchia", new[] { "Porta Vecchia, inside", "Porta Vecchia, outside" }),
        new("Porta Corsica", new[] { "Porta Corsica, inside", "Porta Corsica, outside" }),
        new("Porta Nuova", new[] { "Porta Nuova" }),
    };

    /// <summary>Where a guard stands, or null by day.</summary>
    /// <param name="minute">Absolute, see <see cref="GameClock"/>.</param>
    public static Post? Of(int guard, int minute)
    {
        var time = minute % GameClock.Day;
        if (guard < 0 || guard >= Guards || time is >= Until and < From) return null;
        return Posts[(Night(minute) + 1 + guard) % Posts.Count];
    }

    /// <summary>The gate without a guard.</summary>
    public static Post Open(int minute) => Posts[Night(minute) % Posts.Count];

    /// <summary>What starts in the evening belongs to that evening until dawn.</summary>
    private static int Night(int minute) => GameClock.DayOf(minute) - (minute % GameClock.Day < 12 * 60 ? 1 : 0) + Posts.Count;
}
