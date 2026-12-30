namespace GrossetoMod.Core.Pets;

/// <summary>What a cat at home does for business.</summary>
public static class Luck
{
    public const int Most = 500;

    /// <param name="percent">How much more, out of 100.</param>
    /// <returns>Whole dollars, as the game's own prices.</returns>
    public static float Raise(float payment, int percent) => percent <= 0 || payment <= 0f ? payment : MathF.Round(payment * (100 + percent) / 100f);
}
