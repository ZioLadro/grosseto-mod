namespace GrossetoMod.Core.Gear;

/// <summary>What the vacuum cleaner reaches and how much it holds.</summary>
public sealed record Suction(int Capacity, float Reach, float HalfAngle)
{
    /// <summary>Written into save files: never change it.</summary>
    public const string Id = "grossetomod:vacuum";
    /// <summary>Closer than this it goes in.</summary>
    public const float Mouth = 1.1f;

    public int Room(int held) => Math.Max(0, Capacity - held);

    public int Percent(int held) => Math.Clamp(held * 100 / Capacity, 0, 100);

    /// <param name="distance">From the eyes, metres.</param>
    /// <param name="angle">From where they look, degrees.</param>
    public bool Pulls(float distance, float angle) => distance <= Reach && (angle <= HalfAngle || distance < Mouth && angle < 90f);

    /// <summary>Metres a second: harder from close.</summary>
    public float Speed(float distance) => 3f + 5f * (1f - Math.Clamp(distance / Reach, 0f, 1f));
}
