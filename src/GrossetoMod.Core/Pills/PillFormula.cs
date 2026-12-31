using GrossetoMod.Core.Hash;

namespace GrossetoMod.Core.Pills;

public static class PillFormula
{
    /// <summary>One use of the press. The ingredient of the game is optional.</summary>
    public const int BasePerCycle = 5, IngredientsPerCycle = 1, PillsPerCycle = 10;

    /// <summary>The base has no quality of its own: it is all in the hand that presses. 1 Poor, 2 Standard, 3 Premium.</summary>
    public static int Quality(PressResult press) => press switch
    {
        PressResult.Perfect => 3,
        PressResult.Normal => 2,
        _ => 1,
    };
}
