using System.Numerics;

namespace GrossetoMod.Core.Homes;

/// <summary>
/// When a door opens by itself for somebody on foot. People follow the ground and do not feel walls or doors: what is
/// closed in front of them, they walk through. Those who only pass along the street do not count.
/// </summary>
/// <param name="Middle">Along the street wall.</param>
/// <param name="Wide">Of the opening.</param>
public readonly record struct Doorway(float Middle, float Wide)
{
    /// <summary>Seconds ahead: enough for the leaf to get out of the way.</summary>
    public const float Ahead = 0.9f;
    /// <summary>Seconds it stays open afterwards, as the doors of the game.</summary>
    public const float Lingers = 0.5f;
    private const float Aside = 0.35f, Deep = 0.5f;

    /// <param name="at">Along the street wall, and into the house from it.</param>
    /// <param name="speed">In the same directions, metres a second.</param>
    public bool Needed(Vector2 at, Vector2 speed)
    {
        var half = Wide / 2f + Aside;
        if (MathF.Abs(at.Y) < Deep && MathF.Abs(at.X - Middle) < half - Aside) return true;
        if (speed.Y == 0f) return false;
        var seconds = -at.Y / speed.Y;
        return seconds is >= 0f and <= Ahead && MathF.Abs(at.X + speed.X * seconds - Middle) < half;
    }
}
