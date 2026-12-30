using System.Numerics;

namespace GrossetoMod.Core.Map;

/// <summary>What the small map on the screen shows, and where. Lengths on the screen are in units of the layout, from the middle of the map.</summary>
public static class SmallMap
{
    /// <summary>Metres from the middle to the edge, for each step of the zoom.</summary>
    public static readonly IReadOnlyList<float> Zooms = new[] { 22f, 45f, 95f };

    /// <summary>The next step of the zoom; after the widest the map goes away. Zero is no map.</summary>
    public static int Next(int zoom) => zoom < 0 || zoom >= Zooms.Count ? 0 : zoom + 1;

    /// <param name="degrees">Which way is up on the map: 0 = north, clockwise.</param>
    /// <param name="scale">Units of the layout for each metre.</param>
    public static Vector2 Place(Vector2 at, Vector2 middle, float degrees, float scale)
    {
        var (sin, cos) = MathF.SinCos(degrees * MathF.PI / 180f);
        var p = (at - middle) * scale;
        return new Vector2(p.X * cos - p.Y * sin, p.X * sin + p.Y * cos);
    }

    /// <summary>Moves what is off the map to its edge, in the same direction.</summary>
    public static Vector2 OnEdge(Vector2 place, float half)
    {
        var far = MathF.Max(MathF.Abs(place.X), MathF.Abs(place.Y));
        return far <= half ? place : place * (half / far);
    }

    /// <summary>Whether a name of this kind is shown: shops only from close by, houses not from the widest view.</summary>
    public static bool Shows(Rank rank, int zoom) => rank switch { Rank.Shop => zoom == 1, Rank.House => zoom <= 2, _ => true };

    public readonly record struct Label(int Id, Rank Rank, Vector2 At, Vector2 Size);

    /// <summary>
    /// Chooses the names that fit: important ones first, and those already there before new ones of the same kind, or
    /// they would come and go while the player walks.
    /// </summary>
    /// <param name="half">Half the side of the map.</param>
    /// <returns>Their ids.</returns>
    public static List<int> Choose(IEnumerable<Label> labels, IReadOnlySet<int> shown, float half, int most)
    {
        var chosen = new List<Label>();
        foreach (var label in labels
                     // The whole word must be on the map.
                     .Where(l => MathF.Abs(l.At.X) + l.Size.X / 2f < half && MathF.Abs(l.At.Y) + l.Size.Y / 2f < half)
                     .OrderBy(l => l.Rank).ThenBy(l => shown.Contains(l.Id) ? 0 : 1).ThenBy(l => l.At.LengthSquared()))
        {
            if (chosen.Count == most) break;
            if (chosen.Any(c => MathF.Abs(c.At.X - label.At.X) < (c.Size.X + label.Size.X) / 2f && MathF.Abs(c.At.Y - label.At.Y) < (c.Size.Y + label.Size.Y) / 2f)) continue;
            chosen.Add(label);
        }
        return chosen.Select(c => c.Id).ToList();
    }
}
