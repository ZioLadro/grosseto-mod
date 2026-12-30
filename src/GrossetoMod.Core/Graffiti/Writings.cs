using System.Numerics;

namespace GrossetoMod.Core.Graffiti;

public enum Writing { Signature, Boar, Maremma }

/// <summary>One stroke of the spray can, in the points of the wall, from its lower left corner.</summary>
/// <param name="Color">As the game numbers them.</param>
public readonly record struct Line(int X1, int Y1, int X2, int Y2, int Color, int Size)
{
    public double Length => Math.Sqrt((X2 - X1) * (double)(X2 - X1) + (Y2 - Y1) * (double)(Y2 - Y1));
}

/// <summary>What the Maremmani leave on the walls, and what it does to the clients who live nearby.</summary>
public static class Writings
{
    public const int Black = 1, White = 2, Red = 3;

    /// <summary>For cleaning one, as the game pays for those of the Benzies, and for stopping the man who writes.</summary>
    public const int CleanXp = 25, StopXp = 50;

    /// <summary>Drawing over one takes at least two metres of paint: a dot does not hide it.</summary>
    public const int CoverPoints = 300;

    /// <summary>Metres from a client's home, and days without orders that each writing costs, out of 100.</summary>
    public const float Around = 60f;
    public const int EachPercent = 15, MostPercent = 45;

    /// <summary>The finest and the thickest stroke of the game.</summary>
    private const int Finest = 10, Thickest = 32;
    private const int Margin = 28;

    private static readonly Dictionary<char, float[][]> Letters = new()
    {
        ['S'] = new[] { new[] { .95f, .84f, .75f, 1f, .25f, 1f, .05f, .82f, .12f, .6f, .9f, .42f, .96f, .18f, .75f, 0f, .2f, 0f, .03f, .16f } },
        ['B'] = new[] { new[] { 0f, 0f, 0f, 1f, .65f, 1f, .9f, .86f, .9f, .66f, .65f, .52f, 0f, .52f }, new[] { .65f, .52f, .98f, .36f, .98f, .14f, .7f, 0f, 0f, 0f } },
        ['M'] = new[] { new[] { 0f, 0f, 0f, 1f, .5f, .4f, 1f, 1f, 1f, 0f } },
        ['A'] = new[] { new[] { 0f, 0f, .5f, 1f, 1f, 0f }, new[] { .2f, .35f, .8f, .35f } },
        ['R'] = new[] { new[] { 0f, 0f, 0f, 1f, .7f, 1f, .95f, .86f, .95f, .66f, .7f, .5f, 0f, .5f }, new[] { .45f, .5f, 1f, 0f } },
        ['E'] = new[] { new[] { 1f, 1f, 0f, 1f, 0f, 0f, 1f, 0f }, new[] { 0f, .52f, .8f, .52f } },
    };

    /// <summary>It looks to the left. As wide as 1.5 times its height.</summary>
    private static readonly float[][] Animal =
    {
        new[]
        {
            0f, .27f, .01f, .4f, .15f, .52f, .22f, .66f, .23f, .88f, .31f, .76f, .44f, .88f, .56f, .86f, .8f, .68f, .92f, .5f, .9f, .28f,
            .91f, 0f, .82f, 0f, .77f, .24f, .5f, .2f, .46f, 0f, .37f, 0f, .35f, .22f, .2f, .22f, 0f, .27f,
        },
        new[] { .92f, .5f, .99f, .4f, .98f, .28f },
        new[] { .36f, .81f, .4f, .96f }, new[] { .44f, .88f, .49f, 1f }, new[] { .52f, .87f, .58f, .99f }, new[] { .61f, .82f, .67f, .93f }, new[] { .69f, .76f, .75f, .87f },
    };

    private static readonly float[] Tusk = { .12f, .27f, .07f, .36f, .08f, .54f }, Eye = { .27f, .6f, .285f, .6f };

    /// <summary>Drawn to fill a wall of any size: black underneath, so that it can be read on every colour.</summary>
    public static List<Line> Draw(Writing what, int width, int height)
    {
        var lines = new List<Line>();
        int w = width - 2 * Margin, h = height - 2 * Margin;
        switch (what)
        {
            case Writing.Signature:
            {
                float tall = Math.Min(h, w * 0.75f), wide = tall * 0.55f, gap = tall * 0.22f;
                Word(lines, "SB", (width - 2 * wide - gap) / 2f, (height - tall) / 2f, wide, tall, gap, Red);
                break;
            }
            case Writing.Boar:
            {
                float tall = Math.Min(h, w / 1.5f), wide = tall * 1.5f, x = (width - wide) / 2f, y = (height - tall) / 2f;
                var size = Thickness(tall);
                Paint(lines, Animal, x, y, wide, tall, White, size);
                Paint(lines, new[] { Tusk, Eye }, x, y, wide, tall, Red, Finest);
                break;
            }
            default:
            {
                // On one row, or on two where the wall is narrow.
                var rows = width >= height * 1.3f ? new[] { "MAREMMA" } : new[] { "MARE", "MMA" };
                var most = rows.Max(r => r.Length);
                var step = w / (float)most;
                float wide = step * 0.62f, tall = Math.Min(wide * 2.5f, h * 0.9f / rows.Length - 14f), above = rows.Length == 1 ? 0f : tall + 26f;
                var bottom = (height - tall - above * (rows.Length - 1)) / 2f;
                for (var i = 0; i < rows.Length; i++)
                    Word(lines, rows[i], (width - rows[i].Length * step + step - wide) / 2f, bottom + above * (rows.Length - 1 - i), wide, tall, step - wide, White);
                Paint(lines, new[] { new[] { 0f, 0f, 1f, 1f } }, Margin, Math.Max(Margin / 2f, bottom - 28f), w, 6f, Red, Finest);
                break;
            }
        }
        return lines;
    }

    /// <summary>Whether enough has been drawn over a writing to hide it.</summary>
    public static bool IsCovered(IEnumerable<Line> before, IEnumerable<Line> now)
    {
        var old = before.ToHashSet();
        return now.Where(l => !old.Contains(l)).Sum(l => l.Length) >= CoverPoints;
    }

    /// <summary>Whether a client who lives near the writings does not feel like buying today. The same answer all day long.</summary>
    /// <param name="walls">Those that have a writing.</param>
    public static bool KeepsAway(string client, int day, Vector3 home, IEnumerable<Vector3> walls)
    {
        var percent = Math.Min(MostPercent, walls.Count(w => Vector3.Distance(w, home) <= Around) * EachPercent);
        if (percent == 0) return false;
        // Not the hash of the language: that one changes at every start.
        var roll = 2166136261u;
        foreach (var c in client + "/" + day) roll = (roll ^ c) * 16777619u;
        roll ^= roll >> 15;
        roll *= 2246822519u;
        roll ^= roll >> 13;
        return roll % 100 < percent;
    }

    private static int Thickness(float tall) => Math.Clamp((int)(tall / 11f), Finest, Thickest - 8);

    private static void Word(List<Line> lines, string word, float x, float y, float wide, float tall, float gap, int color)
    {
        var size = Math.Min(Thickness(tall), Math.Max(Finest, (int)(wide / 4f)));
        var shapes = new List<float[]>();
        var all = word.Length * wide + (word.Length - 1) * gap;
        for (var i = 0; i < word.Length; i++)
            foreach (var part in Letters[word[i]])
                shapes.Add(part.Select((v, n) => n % 2 == 0 ? (i * (wide + gap) + v * wide) / all : v).ToArray());
        Paint(lines, shapes, x, y, all, tall, color, size);
    }

    private static void Paint(List<Line> lines, IReadOnlyList<float[]> shapes, float x, float y, float wide, float tall, int color, int size)
    {
        foreach (var (ink, thick) in new[] { (Black, Math.Min(Thickest, size + 8)), (color, size) })
            foreach (var shape in shapes)
                for (var i = 0; i + 3 < shape.Length; i += 2)
                    lines.Add(new Line((int)(x + shape[i] * wide), (int)(y + shape[i + 1] * tall), (int)(x + shape[i + 2] * wide), (int)(y + shape[i + 3] * tall), ink, thick));
    }
}
