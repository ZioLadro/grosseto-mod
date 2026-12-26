namespace GrossetoMod.Core.Pets;

public enum PetActivity { Wander, Sit, Sleep, Company, Beg, Weak }

/// <summary>What a cat at home feels like doing next.</summary>
public static class PetMind
{
    /// <param name="roll">0 to 99.</param>
    public static PetActivity Choose(PetKind kind, double food, int hour, int roll)
    {
        if (food <= 0) return roll < 70 ? PetActivity.Weak : PetActivity.Beg;
        if (food < PetDesk.HungryBelow) return roll < 60 ? PetActivity.Beg : PetActivity.Wander;
        var sleep = (kind == PetKind.Sphinx ? 40 : 30) + (hour is >= 22 or < 7 ? 20 : 0);
        if (roll < sleep) return PetActivity.Sleep;
        // The sphinx looks for the player, the siamese minds its own business.
        if (roll < sleep + (kind == PetKind.Sphinx ? 25 : 5)) return PetActivity.Company;
        return roll < 85 ? PetActivity.Wander : PetActivity.Sit;
    }

    public static float Seconds(PetActivity activity) => activity switch
    {
        PetActivity.Sleep => 45f,
        PetActivity.Weak => 30f,
        PetActivity.Company => 12f,
        _ => 8f,
    };

    /// <summary>Average real seconds between two meows, or 0 for a quiet cat.</summary>
    public static float MeowEvery(PetKind kind, double food) =>
        food >= PetDesk.HungryBelow ? 0f : kind == PetKind.Siamese ? 12f : 30f;
}
