using System.Numerics;

namespace GrossetoMod.Core.Map;

/// <summary>What a car would bump into, as small squares on the ground.</summary>
public sealed class Obstacles
{
    private const float Cell = 0.25f, Low = 0.35f, High = 1.7f;
    /// <summary>The invisible fence around the land that can be walked on is higher than anything else, and cars belong outside of it too.</summary>
    private const float Fence = 30f;
    private readonly HashSet<(int, int)> _taken = new();

    public Obstacles(IReadOnlyList<Vector3> solid)
    {
        for (var i = 0; i + 2 < solid.Count; i += 3)
        {
            Vector3 a = solid[i], b = solid[i + 1], c = solid[i + 2];
            float low = Math.Min(a.Y, Math.Min(b.Y, c.Y)), high = Math.Max(a.Y, Math.Max(b.Y, c.Y));
            if (high < Low || low > High || high > Fence) continue;
            // Upright pieces, nearly always: their trace on the ground at the height of a car is a line.
            Trace(a, b, c, Math.Clamp((Low + High) / 2f, low, high));
            Trace(a, b, c, Math.Clamp(0.6f, low, high));
        }
    }

    public bool Free(Vector2 p) => !_taken.Contains(Key(p));

    /// <summary>Whether something as wide as a car passes through there.</summary>
    public bool Fits(Vector2 middle, Vector2 heading, float half)
    {
        var right = new Vector2(heading.Y, -heading.X);
        for (var x = -half; x <= half + 0.01f; x += Cell)
            if (!Free(middle + right * x)) return false;
        return true;
    }

    private void Trace(Vector3 a, Vector3 b, Vector3 c, float height)
    {
        var ends = new List<Vector2>();
        foreach (var (p, q) in new[] { (a, b), (b, c), (c, a) })
        {
            if (Math.Min(p.Y, q.Y) > height || Math.Max(p.Y, q.Y) < height) continue;
            var t = Math.Abs(q.Y - p.Y) < 1e-4f ? 0f : (height - p.Y) / (q.Y - p.Y);
            var on = Vector3.Lerp(p, q, t);
            ends.Add(new Vector2(on.X, on.Z));
            if (Math.Abs(q.Y - p.Y) < 1e-4f) ends.Add(new Vector2(q.X, q.Z));
        }
        for (var i = 1; i < ends.Count; i++)
        {
            var steps = (int)(Vector2.Distance(ends[0], ends[i]) / (Cell * 0.7f)) + 1;
            for (var k = 0; k <= steps; k++) _taken.Add(Key(Vector2.Lerp(ends[0], ends[i], k / (float)steps)));
        }
    }

    private static (int, int) Key(Vector2 p) => ((int)MathF.Floor(p.X / Cell), (int)MathF.Floor(p.Y / Cell));
}
