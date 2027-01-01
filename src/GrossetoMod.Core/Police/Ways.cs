using System.Numerics;
using GrossetoMod.Core.Map;

namespace GrossetoMod.Core.Police;

/// <summary>From a way on the plan of the town to one that a car can follow.</summary>
internal static class Ways
{
    /// <summary>Moved sideways where a corner or a stall sticks out into the street. Twice: moving over gently, the first time may not be enough.</summary>
    public static Track Eased(Track track, Obstacles? obstacles) => obstacles == null ? track : Aside(Aside(track, obstacles), obstacles);

    private static Track Aside(Track track, Obstacles obstacles)
    {
        const float step = 1f, half = 1.2f, most = 1.75f;
        var count = (int)(track.Length / step);
        var aside = new float[count + 1];
        for (var i = 0; i <= count; i++)
        {
            Vector2 at = track.PointAt(i * step), way = track.HeadingAt(i * step), right = new(way.Y, -way.X);
            for (var x = 0f; x <= most; x += 0.125f)
            {
                if (obstacles.Fits(at + right * x, way, half)) { aside[i] = x; break; }
                if (obstacles.Fits(at - right * x, way, half)) { aside[i] = -x; break; }
            }
        }
        // The whole length of the car needs the room, and it moves over gently.
        var wide = aside.Select((_, i) => Enumerable.Range(Math.Max(0, i - 2), Math.Min(count, i + 2) - Math.Max(0, i - 2) + 1).Select(k => aside[k]).MaxBy(MathF.Abs)).ToArray();
        for (var round = 0; round < 3; round++) wide = wide.Select((x, i) => (wide[Math.Max(0, i - 1)] + x * 2f + wide[Math.Min(count, i + 1)]) / 4f).ToArray();
        // The ends stay where they are: other lines start there.
        return new Track(Enumerable.Range(0, count + 1).Select(i =>
        {
            Vector2 at = track.PointAt(i * step), way = track.HeadingAt(i * step);
            return at + new Vector2(way.Y, -way.X) * wide[i] * Math.Min(1f, Math.Min(i, count - i) * step / 6f);
        }).Append(track.PointAt(track.Length)).ToList());
    }

    /// <summary>Without the little steps the plan draws where streets meet: a car does not follow them.</summary>
    public static List<Vector2> Plain(IReadOnlyList<Vector2> way)
    {
        const float step = 0.7f;
        if (way.Count < 3) return way.ToList();
        var ends = new[] { way[0], way[^1] };
        var far = Enumerable.Range(1, way.Count - 2).MaxBy(i => Streets.Distance(way[i], ends));
        if (Streets.Distance(way[far], ends) < step) return ends.ToList();
        return Plain(way.Take(far + 1).ToList()).Concat(Plain(way.Skip(far).ToList()).Skip(1)).ToList();
    }
}
