namespace GrossetoMod.Core.Police;

/// <summary>
/// When the seizure starts. Seconds. In Hyland Point after a fixed time; in Grosseto when the officers who left the
/// station are at the door, never sooner than that time and never later than a limit.
/// </summary>
/// <param name="Longest">Null: nobody is waited for.</param>
public sealed record RaidClock(float Start, float Shortest, float? Longest = null)
{
    public bool Due(float now, bool arrived) =>
        now >= Start + Shortest && (Longest is not { } longest || arrived || now >= Start + Math.Max(Shortest, longest));

    /// <summary>What the player is told, from how long the trip should take.</summary>
    public int Expected(float trip) => (int)MathF.Round(Longest is { } longest ? Math.Clamp(trip, Shortest, Math.Max(Shortest, longest)) : Shortest);
}
