namespace GrossetoMod.Core.Pills;

/// <summary>The color and the stamp of a pill. Both are written into save files: names may be added, never changed.</summary>
public sealed record PillLook(string Color, string Stamp)
{
    public static readonly IReadOnlyList<string> Colors = new[] { "pink", "blue", "purple", "green", "orange", "turquoise" };
    public static readonly IReadOnlyList<string> Stamps = new[] { "star", "heart", "bolt", "moon", "paw", "smile" };

    public static readonly PillLook First = new(Colors[0], Stamps[0]);

    public static IEnumerable<PillLook> All => Colors.SelectMany(c => Stamps.Select(s => new PillLook(c, s)));

    public bool Exists => Colors.Contains(Color) && Stamps.Contains(Stamp);

    /// <summary>Red, green and blue from 0 to 1. Chalky, as pressed powder is.</summary>
    public static (float R, float G, float B) Paint(string color) => color switch
    {
        "blue" => (0.36f, 0.55f, 0.85f),
        "purple" => (0.62f, 0.44f, 0.8f),
        "green" => (0.45f, 0.73f, 0.42f),
        "orange" => (0.94f, 0.6f, 0.3f),
        "turquoise" => (0.35f, 0.76f, 0.74f),
        _ => (0.93f, 0.52f, 0.66f),
    };

    /// <summary>How light a point of the top is, around 1: the drawing is pressed into it, and the light comes from above on the left.</summary>
    public static float Light(string stamp, float x, float y)
    {
        if (x * x + y * y > 0.86f * 0.86f) return 0.93f;
        if (stamp.Length == 0) return 1f;
        const float Deep = 0.045f;
        var inside = Marks(stamp, x, y);
        // The wall towards the light is in the shade, the one opposite is lit.
        if (inside) return Marks(stamp, x - Deep, y + Deep) ? 0.74f : 0.55f;
        return Marks(stamp, x - Deep, y + Deep) ? 1.18f : 1f;
    }

    /// <summary>Whether a point belongs to the drawing. The pill is the circle of radius 1, up is +y.</summary>
    public static bool Marks(string stamp, float x, float y)
    {
        // The drawings are made in a square and leave a border around them.
        x /= 0.62f;
        y /= 0.62f;
        switch (stamp)
        {
            case "star":
            {
                var angle = MathF.Atan2(x, y);
                const float Point = 2f * MathF.PI / 5f;
                // Folded onto half a point, whose edge is a straight line from the tip to the notch.
                angle = MathF.Abs(angle - Point * MathF.Round(angle / Point));
                var r = MathF.Sqrt(x * x + y * y);
                const float Notch = 0.42f;
                float px = r * MathF.Sin(angle), py = r * MathF.Cos(angle), nx = Notch * MathF.Sin(Point / 2f), ny = Notch * MathF.Cos(Point / 2f);
                return nx * (py - 1f) - (ny - 1f) * px <= 0f;
            }
            case "heart":
            {
                float hx = x * 1.2f, hy = y * 1.2f + 0.1f, a = hx * hx + hy * hy - 1f;
                return a * a * a - hx * hx * hy * hy * hy <= 0f;
            }
            case "bolt":
                return Inside(x, y, Bolt);
            case "moon":
                return Disc(x, y, -0.05f, 0f, 0.92f) && !Disc(x, y, 0.4f, 0.18f, 0.78f);
            case "paw":
                return Oval(x, y, 0f, -0.38f, 0.52f, 0.42f) || Oval(MathF.Abs(x), y, 0.27f, 0.55f, 0.2f, 0.28f) || Oval(MathF.Abs(x), y, 0.72f, 0.2f, 0.18f, 0.25f);
            default:
            {
                var r = MathF.Sqrt(x * x + y * y);
                return Oval(MathF.Abs(x), y, 0.33f, 0.38f, 0.13f, 0.24f) || r is > 0.62f and < 0.82f && y < -0.12f;
            }
        }
    }

    private static readonly (float X, float Y)[] Bolt = { (0.25f, 1f), (-0.55f, -0.12f), (-0.06f, -0.12f), (-0.25f, -1f), (0.55f, 0.18f), (0.06f, 0.18f) };

    private static bool Inside(float x, float y, (float X, float Y)[] corners)
    {
        var inside = false;
        for (int i = 0, j = corners.Length - 1; i < corners.Length; j = i++)
        {
            var (a, b) = (corners[i], corners[j]);
            if (a.Y > y != b.Y > y && x < (b.X - a.X) * (y - a.Y) / (b.Y - a.Y) + a.X) inside = !inside;
        }
        return inside;
    }

    private static bool Disc(float x, float y, float cx, float cy, float r) => Oval(x, y, cx, cy, r, r);

    private static bool Oval(float x, float y, float cx, float cy, float rx, float ry) =>
        (x - cx) / rx * ((x - cx) / rx) + (y - cy) / ry * ((y - cy) / ry) <= 1f;
}
