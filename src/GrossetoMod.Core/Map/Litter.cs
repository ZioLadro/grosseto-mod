using System.Numerics;

namespace GrossetoMod.Core.Map;

/// <summary>
/// The rubbish on the streets, by the rules of Hyland Point: every night a fifth of the most comes back. The things, and how
/// they are picked up and saved, are the game's.
/// </summary>
public static class Litter
{
    /// <summary>Of the most, each night. As in the game.</summary>
    public const int NightlyShare = 5;
    /// <summary>The game throws away something at random beyond two thousand: that must never happen because of Grosseto.</summary>
    public const int Ceiling = 1900;
    /// <summary>Two pieces never lie on each other.</summary>
    public const float Apart = 1f;
    private const float Step = 1.6f, Room = 0.3f, FromPlaces = 1.2f;

    /// <summary>Everywhere one can walk along the streets and in the squares. Always the same.</summary>
    /// <param name="mesh">Finished.</param>
    /// <param name="taken">The walls, the monuments and the yards.</param>
    public static void Build(MapMesh mesh, MapLayout layout, Lots lots, Func<Vector2, bool> taken)
    {
        var random = new Random(58100);
        var solid = new Obstacles(mesh.Solid);
        float Any(float low, float high) => low + (high - low) * (float)random.NextDouble();
        var seen = new HashSet<(int, int)>();
        void Try(Vector2 p)
        {
            if (!new[] { Vector2.Zero, new(Room, 0f), new(-Room, 0f), new(0f, Room), new(0f, -Room) }.All(d => solid.Free(p + d) && !lots.Occupied(p + d)) || taken(p)) return;
            if (mesh.Outer.Count > 2 && !Outline.Contains(mesh.Outer, p)) return;
            if (mesh.Fronts.Any(f => Vector2.Distance(new(f.Clerk.X, f.Clerk.Z), p) < 2.2f) || mesh.Places.Any(q => Vector2.Distance(new(q.At.X, q.At.Z), p) < FromPlaces)) return;
            // One for each square metre at the most, also where streets meet.
            if (seen.Add(((int)MathF.Floor(p.X / Apart), (int)MathF.Floor(p.Y / Apart)))) mesh.Litter.Add(p);
        }
        foreach (var street in layout.Streets)
            for (var i = 0; i + 1 < street.Line.Count; i++)
            {
                Vector2 a = street.Line[i], b = street.Line[i + 1];
                var length = Vector2.Distance(a, b);
                if (length < 0.1f) continue;
                var along = (b - a) / length;
                var across = new Vector2(along.Y, -along.X);
                for (var x = Any(0f, Step); x < length; x += Step)
                    foreach (var side in new[] { -1f, 1f })
                        // The wind and the feet push it to the sides.
                        Try(a + along * x + across * side * street.Width / 2f * MathF.Sqrt(Any(0f, 1f)));
            }
        foreach (var square in layout.Squares)
        {
            var (low, high) = (square.Outline.Aggregate(Vector2.Min), square.Outline.Aggregate(Vector2.Max));
            for (var x = low.X; x < high.X; x += Step * 1.5f)
                for (var y = low.Y; y < high.Y; y += Step * 1.5f)
                    if (new Vector2(x + Any(0f, Step), y + Any(0f, Step)) is var p && Outline.Contains(square.Outline, p)) Try(p);
        }
    }

    /// <summary>How many pieces to add.</summary>
    /// <param name="most">In the town.</param>
    /// <param name="there">Lying in the town now.</param>
    /// <param name="everywhere">In the whole game.</param>
    /// <param name="first">The streets have never been dirty in this save: all at once.</param>
    public static int Missing(int most, int there, int everywhere, bool first) =>
        Math.Max(0, Math.Min(Math.Min(most - there, first ? most : Math.Max(1, most / NightlyShare)), Ceiling - everywhere));

    /// <summary>Where the next pieces go: nowhere near what already lies there.</summary>
    public static List<Vector2> Pick(IReadOnlyList<Vector2> spots, int count, IEnumerable<Vector2> there, Random random)
    {
        var left = spots.ToList();
        var lying = there.ToList();
        var chosen = new List<Vector2>();
        while (chosen.Count < count && left.Count > 0)
        {
            var i = random.Next(left.Count);
            var spot = left[i];
            left[i] = left[^1];
            left.RemoveAt(left.Count - 1);
            if (lying.Any(p => Vector2.Distance(p, spot) < Apart)) continue;
            lying.Add(spot);
            chosen.Add(spot);
        }
        return chosen;
    }
}
