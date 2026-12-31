namespace GrossetoMod.Core.Pills;

/// <summary>
/// The powders of the black market come in three grades, as the game's own pseudo does: what the ingredient is worth is what
/// comes out, whoever does the work. The standard one keeps the id it had when it was the only one.
/// </summary>
public static class BaseGrade
{
    public const int Low = 1, Standard = 2, High = 3;
    public static readonly IReadOnlyList<int> All = new[] { Standard, Low, High };

    /// <summary>Written into save files: never change it.</summary>
    public static string Id(string powder, int grade) => powder + (grade switch { Low => "low", High => "high", _ => "" });

    /// <summary>The standard first: its icon stands for all of them in the recipes.</summary>
    public static string[] Ids(string powder) => All.Select(g => Id(powder, g)).ToArray();

    /// <summary>Text key of its name.</summary>
    public static string Key(string powder, int grade) => powder + (grade switch { Low => ".low", High => ".high", _ => ".name" });

    /// <summary>1 poor, 2 standard, 3 premium, as the game counts. Null for anything else.</summary>
    public static int? Of(string powder, string id)
    {
        foreach (var grade in All)
            if (string.Equals(Id(powder, grade), id, StringComparison.OrdinalIgnoreCase)) return grade;
        return null;
    }

    /// <summary>The distances between the prices of the game's three kinds of pseudo.</summary>
    public static float Price(float standard, int grade) => MathF.Round(standard * (grade switch { Low => 0.75f, High => 1.375f, _ => 1f }));
}
