using GrossetoMod.Core.Hash;

namespace GrossetoMod.Core.Pills;

public static class PillFormula
{
    /// <summary>One use of the press. The ingredient of the game is optional.</summary>
    public const int BasePerCycle = 5, IngredientsPerCycle = 1, PillsPerCycle = 10;

    /// <summary>
    /// The base gives the quality, as for a chemist; the hand that presses can make it one better or one worse.
    /// From 0 to 4, as the game counts: 1 poor, 2 standard, 3 premium, 4 heavenly.
    /// </summary>
    public static int Quality(PressResult press, int baseGrade = BaseGrade.Standard) =>
        Math.Clamp(baseGrade + press switch { PressResult.Perfect => 1, PressResult.Normal => 0, _ => -1 }, 0, 4);
}
