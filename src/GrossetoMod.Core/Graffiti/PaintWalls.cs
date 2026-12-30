using System.Numerics;
using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Police;

namespace GrossetoMod.Core.Graffiti;

/// <summary>A piece of empty wall that can be painted.</summary>
/// <param name="Key">Part of the names: never change it.</param>
/// <param name="Number">Part of the id written into save files: never change it.</param>
/// <param name="Middle">On the face of the wall, in the town.</param>
/// <param name="Degrees">Where the wall looks.</param>
/// <param name="Width">In the points of the game, 150 for each metre.</param>
/// <param name="Street">How people call the place: a proper name, the same in every language.</param>
public sealed record PaintWall(string Key, int Number, Vector3 Middle, float Degrees, int Width, int Height, string Street)
{
    public const float PointSize = 1f / 150f;

    public string Guid => $"6f1b1a52-7c1e-4d0b-9a36-{500 + Number:000000000000}";

    public string Place => "wall " + Key;

    public Vector3 Out => new(MathF.Sin(Degrees * MathF.PI / 180f), 0f, MathF.Cos(Degrees * MathF.PI / 180f));

    /// <summary>On the ground, where one stands to paint.</summary>
    public Vector3 Stand => new Vector3(Middle.X, 0.1f, Middle.Z) + Out * 1.4f;
}

/// <summary>The walls of Grosseto: alleys, backs of houses, the foot of the walls. No church and no monument.</summary>
public static class PaintWalls
{
    /// <summary>For the first drawing on a wall, as in Hyland Point.</summary>
    public const int Xp = 50;

    public static readonly IReadOnlyList<PaintWall> All = new PaintWall[]
    {
        new("andrea", 0, new(-9.09f, 1.5f, 123.87f), -106.3f, 270, 270, "Monumento ad Andrea da Grosseto"),
        new("carducci", 1, new(-49.33f, 1.5f, 176f), 172.3f, 360, 240, "Corso Carducci"),
        new("capannone", 2, new(-106.75f, 1.5f, 129.4f), 0f, 360, 240, "Piazza Nello Tognetti"),
        new("fuligni", 3, new(-108.5f, 1.5f, 108.2f), -90f, 270, 270, "Passo Jago Fuligni"),
        new("sale", 4, new(31.41f, 1.65f, -65.59f), -35.2f, 450, 300, "Piazza del Sale"),
        new("saffi", 5, new(147.03f, 1.5f, 53.34f), 143.2f, 270, 270, "Via Aurelio Saffi"),
        new("galilei", 6, new(30.4f, 1.5f, 3.75f), -108.8f, 270, 270, "Via Galilei"),
        new("goldoni", 7, new(-33.26f, 1.5f, 90.63f), 149.1f, 270, 270, "Via Goldoni"),
        new("mazzini", 8, new(-53.28f, 1.65f, -8.51f), -132.7f, 450, 300, "Via Mazzini"),
        new("popolo", 9, new(-1.32f, 1.65f, 212.65f), -100.2f, 450, 300, "Piazza del Popolo"),
        new("mura_sud", 10, new(75.05f, 1.65f, -38.95f), -32.1f, 450, 300, "Via Aurelio Saffi"),
        new("mura_est", 11, new(140.16f, 1.65f, 14.84f), -45.6f, 450, 300, "Via Aurelio Saffi"),
        new("mura_ovest", 12, new(-107.63f, 1.65f, 16.56f), 31f, 450, 300, "Via del Mulino a Vento"),
        new("amiata", 13, new(157.55f, 1.65f, 92.56f), -30.5f, 450, 300, "Via Amiata"),
        new("mura_nord", 14, new(84.39f, 1.65f, 179.18f), -146.7f, 450, 300, "Via Aurelio Saffi"),
    };

    public static PaintWall? Find(string? guid) => All.FirstOrDefault(w => string.Equals(w.Guid, guid, StringComparison.OrdinalIgnoreCase));
}

/// <summary>Two painted walls in one night, and a pair of officers goes round by them until dawn.</summary>
public sealed class PaintWatch
{
    public const int Enough = 2, From = 20 * 60, Until = 4 * 60;

    private readonly List<PaintWall> _tonight = new();
    private int _night = -1;

    public void Painted(PaintWall wall, int minute)
    {
        if (NightOf(minute) is not { } night) return;
        if (night != _night) _tonight.Clear();
        _night = night;
        if (!_tonight.Contains(wall)) _tonight.Add(wall);
    }

    /// <summary>The round of the first pair, or null for the usual one.</summary>
    public Beat? Round(int minute) => NightOf(minute) == _night && _tonight.Count >= Enough
        ? new Beat("paint " + string.Join(" ", _tonight.Select(w => w.Key)), _tonight.Select(w => w.Place).ToList()) : null;

    /// <summary>What happens after midnight belongs to the evening before. Null while it is light, and that pair goes home.</summary>
    private static int? NightOf(int minute)
    {
        var time = minute % GameClock.Day;
        if (time is >= Until and < From) return null;
        return GameClock.DayOf(minute) - (time < Until ? 1 : 0);
    }
}
