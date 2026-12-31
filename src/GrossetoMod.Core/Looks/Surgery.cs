namespace GrossetoMod.Core.Looks;

public enum Part { Mouth, Skin, Eyelids, Brows, Figure }

/// <summary>What the surgeon can change of a player. Everything is part of the game's own save: it stays without the mod.</summary>
/// <param name="Mark">Freckles, wrinkles or tired eyes; empty for a smooth skin.</param>
/// <param name="MarkStrength">From 0, invisible, to 1.</param>
/// <param name="Weight">From 0, thin, to 1.</param>
public sealed record Features(string Mouth, string Mark, float MarkStrength, float Upper, float Lower, float BrowScale, float BrowThickness, float BrowHeight, float BrowAngle, float Weight);

/// <summary>One line of the price list.</summary>
/// <param name="Id">Of the texts.</param>
/// <param name="Name">Of the game's own mouth or mark.</param>
/// <param name="Numbers">Eyelids: upper and lower. Eyebrows: size, thickness, height and angle. Figure: weight.</param>
public sealed record Operation(Part Part, string Id, int Price, string Name = "", params float[] Numbers);

/// <summary>What the surgeon does, for how much. Names and limits were read in the game's own character creator, version 0.4.9f5.</summary>
public static class Surgery
{
    public const int Cheapest = 500, Dearest = 2500, MostPercent = 1000;

    /// <summary>Below this a mark that was paid for would hardly be seen.</summary>
    private const float LeastStrength = 0.5f;

    public static readonly IReadOnlyList<Operation> All = new Operation[]
    {
        new(Part.Mouth, "neutral", 900, "neutralface"),
        new(Part.Mouth, "slight_smile", 1000, "slightsmile"),
        new(Part.Mouth, "pout", 1000, "slightpout"),
        new(Part.Mouth, "smug", 1000, "smugpout"),
        new(Part.Mouth, "agitated", 1000, "agitatedface"),
        // From here on only people of the town have them: a player cannot choose them at the start.
        new(Part.Mouth, "frown", 1100, "slightfrown"),
        new(Part.Mouth, "smile", 1300, "smile"),
        new(Part.Mouth, "surprised", 1500, "surprisedface"),
        new(Part.Skin, "smooth", 1200),
        new(Part.Skin, "freckles", 700, "freckles"),
        new(Part.Skin, "tired", 700, "tiredeyes"),
        new(Part.Skin, "wrinkles", 800, "oldpersonwrinkles"),
        new(Part.Eyelids, "natural", 900, "", 0.5f, 0.4f),
        new(Part.Eyelids, "sleepy", 1000, "", 0.28f, 0.35f),
        new(Part.Eyelids, "narrow", 1100, "", 0.36f, 0.16f),
        new(Part.Eyelids, "wide", 1300, "", 0.95f, 0.9f),
        new(Part.Brows, "natural", 500, "", 1f, 1f, 0f, 0f),
        new(Part.Brows, "thin", 600, "", 0.95f, 0.55f, 0.15f, 0f),
        new(Part.Brows, "thick", 600, "", 1.25f, 1.9f, 0f, 0f),
        new(Part.Brows, "raised", 700, "", 1f, 0.9f, 0.8f, 0f),
        new(Part.Brows, "angry", 700, "", 1.1f, 1.3f, -0.4f, 9f),
        new(Part.Brows, "sad", 700, "", 1f, 1f, 0.2f, -9f),
        new(Part.Brows, "none", 600, "", 0f, 0.5f, 0f, 0f),
        new(Part.Figure, "thin", 2500, "", 0f),
        new(Part.Figure, "slim", 2000, "", 0.25f),
        new(Part.Figure, "average", 2000, "", 0.5f),
        new(Part.Figure, "stout", 1800, "", 0.75f),
        new(Part.Figure, "large", 1800, "", 1f),
    };

    public static IReadOnlyList<Operation> For(Part part) => All.Where(o => o.Part == part).OrderBy(o => o.Price).ToList();

    /// <param name="percent">Of the price list, from the settings.</param>
    public static int PriceOf(Operation operation, int percent) => (int)Math.Round(operation.Price * (long)Math.Clamp(percent, 0, MostPercent) / 100.0);

    public static Features Apply(Features face, Operation operation)
    {
        var n = operation.Numbers;
        return operation.Part switch
        {
            Part.Mouth => face with { Mouth = operation.Name },
            Part.Skin => face with { Mark = operation.Name, MarkStrength = operation.Name == "" ? face.MarkStrength : Math.Max(face.MarkStrength, LeastStrength) },
            Part.Eyelids => face with { Upper = n[0], Lower = n[1] },
            Part.Brows => face with { BrowScale = n[0], BrowThickness = n[1], BrowHeight = n[2], BrowAngle = n[3] },
            _ => face with { Weight = n[0] },
        };
    }

    /// <summary>Whether this is what the player already has. Someone with a face of their own has none of the list.</summary>
    public static bool Has(Features face, Operation operation)
    {
        var after = Apply(face, operation);
        return after.Mouth == face.Mouth && after.Mark == face.Mark && Near(after.MarkStrength, face.MarkStrength) && Near(after.Upper, face.Upper) && Near(after.Lower, face.Lower)
            && Near(after.BrowScale, face.BrowScale) && Near(after.BrowThickness, face.BrowThickness) && Near(after.BrowHeight, face.BrowHeight) && Near(after.BrowAngle, face.BrowAngle) && Near(after.Weight, face.Weight);

        static bool Near(float a, float b) => Math.Abs(a - b) < 0.01f;
    }
}
