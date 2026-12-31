using System.Numerics;

namespace GrossetoMod.Core.Damage;

/// <summary>How a pane looks after a blow: a ragged hole around the point that was hit, and the pieces that were in it.</summary>
/// <param name="Hole">Around <paramref name="Hit"/>, counter-clockwise. In metres from the lower left corner of the pane.</param>
/// <param name="Edge">The same a little wider: the thickness of the glass, which catches the light.</param>
public sealed record BrokenGlass(Vector2 Hit, IReadOnlyList<Vector2> Hole, IReadOnlyList<Vector2> Edge, IReadOnlyList<(Vector2 A, Vector2 B, Vector2 C)> Shards)
{
    private const int Teeth = 9;
    private const float Border = 0.02f, Rim = 0.022f, Gravity = 9.81f;

    /// <summary>The same number gives the same hole: every player sees it alike.</summary>
    public static BrokenGlass Of(float width, float height, Vector2 hit, int seed)
    {
        var random = new Random(seed);
        float Next(float from, float to) => from + (to - from) * (float)random.NextDouble();
        hit = Vector2.Clamp(hit, new Vector2(width * 0.2f, height * 0.2f), new Vector2(width * 0.8f, height * 0.8f));
        List<Vector2> hole = new(), edge = new();
        for (var i = 0; i < Teeth * 2; i++)
        {
            var angle = (i + Next(-0.3f, 0.3f)) * MathF.PI / Teeth;
            var way = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            var far = ToBorder(width, height, hit, way);
            // Teeth of glass stay in the frame, one point yes and one no.
            var reach = far * (i % 2 == 0 ? Next(0.86f, 0.99f) : Next(0.5f, 0.78f));
            hole.Add(hit + way * reach);
            edge.Add(hit + way * MathF.Min(far, reach + Rim));
        }
        var shards = new List<(Vector2, Vector2, Vector2)>();
        for (var i = 0; i < hole.Count; i++)
        {
            Vector2 b = hole[i], c = hole[(i + 1) % hole.Count], half = Vector2.Lerp(hit, b, Next(0.4f, 0.6f)), other = Vector2.Lerp(hit, c, Next(0.4f, 0.6f));
            shards.Add((hit, half, other));
            shards.Add((half, b, c));
        }
        return new BrokenGlass(hit, hole, edge, shards);
    }

    /// <summary>Seconds until a piece thrown upwards at <paramref name="speed"/> is <paramref name="height"/> metres lower.</summary>
    public static float FallTime(float height, float speed) => (speed + MathF.Sqrt(speed * speed + 2f * Gravity * MathF.Max(0f, height))) / Gravity;

    /// <summary>How much higher it is after <paramref name="time"/>.</summary>
    public static float Lift(float speed, float time) => speed * time - Gravity * time * time / 2f;

    private static float ToBorder(float width, float height, Vector2 from, Vector2 way)
    {
        var x = MathF.Abs(way.X) < 1e-5f ? float.MaxValue : ((way.X > 0f ? width - Border : Border) - from.X) / way.X;
        var y = MathF.Abs(way.Y) < 1e-5f ? float.MaxValue : ((way.Y > 0f ? height - Border : Border) - from.Y) / way.Y;
        return MathF.Min(x, y);
    }
}
