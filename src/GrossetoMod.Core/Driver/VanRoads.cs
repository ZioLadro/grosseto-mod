using System.Numerics;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Police;

namespace GrossetoMod.Core.Driver;

/// <summary>The way of the van to one place and on from there. Along them runs the rear axle, as in <see cref="Drive"/>.</summary>
/// <param name="In">From far away to the place.</param>
/// <param name="Back">Followed in reverse from its end, out of a dock. Null where it stops along the road.</param>
/// <param name="To">Where on <paramref name="Back"/> that ends.</param>
/// <param name="Out">From there on, far away again.</param>
public sealed record VanRoute(Track In, Track? Back, float To, Track Out);

/// <summary>
/// Where the van drives in the town: nose first into a loading dock, out of it in reverse and on the same way, or back
/// where it came from if the streets ahead are too narrow.
/// </summary>
public sealed class VanRoads
{
    /// <summary>Between the axles of the van of the game, in metres.</summary>
    public const float Wheelbase = 3.44f;
    /// <summary>From the wall end of a dock to the middle of the van, as the game parks it.</summary>
    public const float DockToMiddle = 1.8f;
    /// <summary>It comes into the world this far away, and leaves it.</summary>
    private const float Far = 190f;

    /// <summary>A street further than this in front of a dock is another street.</summary>
    private const float Courtyard = 16f;

    private readonly RoadMap _roads;
    private readonly Obstacles? _obstacles;

    public VanRoads(RoadMap roads, Obstacles? obstacles = null) => (_roads, _obstacles) = (roads, obstacles);

    /// <param name="dock">The wall end.</param>
    /// <param name="outwards">Away from the wall.</param>
    public VanRoute ToDock(Vector2 dock, Vector2 outwards)
    {
        outwards = Vector2.Normalize(outwards);
        var nose = dock + outwards * (DockToMiddle - Wheelbase / 2f);
        if (_roads.Across(dock, outwards, Courtyard) is not { } street)
        {
            // The dock looks into a courtyard: in from the street at its side.
            var middle = dock + outwards * 9.5f;
            return Best(_roads.Beside(middle), (a, b) => (Streets.Nearest(middle, new[] { a, b }), new[] { middle, nose }));
        }
        return Best(street, (a, b) =>
        {
            // Where the line of the dock meets the street.
            var cross = Meet(dock, outwards, a, Vector2.Normalize(b - a));
            return (cross, new[] { nose });
        });
    }

    /// <summary>It stops in the road, beside a spot.</summary>
    public VanRoute Past(Vector2 spot) => Best(_roads.Beside(spot), (a, b) =>
    {
        var beside = Streets.Nearest(spot, new[] { a, b });
        return (beside + Vector2.Normalize(b - a) * (Wheelbase / 2f), Array.Empty<Vector2>());
    });

    private VanRoute Best((Vector2 One, Vector2 Other) street, Func<Vector2, Vector2, (Vector2 Turn, Vector2[] Then)> shape)
    {
        var (one, other) = street;
        VanRoute? best = null;
        var least = float.MaxValue;
        foreach (var (a, b) in new[] { (one, other), (other, one) })
        {
            var (turn, then) = shape(a, b);
            var way = Vector2.Normalize(b - a);
            // Many ways lead there: the first on which it touches nothing.
            (Track Track, float Start)? coming = null;
            var wrongIn = float.MaxValue;
            foreach (var from in _roads.Aways(a, b, Far))
            {
                from.Reverse();
                // A corner too close to the turn would be cut.
                var lead = from.Take(from.Count - 1).Append(Vector2.Dot(turn - a, way) > 1f ? a : turn - way);
                var track = Ways.Eased(new Track(Ways.Plain(lead.ToList()).Append(turn).Concat(then).ToList()), _obstacles);
                var start = then.Length > 0 ? Math.Max(0f, track.Closest(turn - way * 5.5f) - Wheelbase) : track.Length - Wheelbase;
                var wrong = Touches(track);
                if (wrong >= wrongIn) continue;
                (coming, wrongIn) = ((track, start), wrong);
                if (wrong == 0f) break;
            }
            if (coming is not { } into || wrongIn >= least) continue;
            var ends = new List<(Track Back, float To, Vector2 From, Vector2 NotBack, Vector2 Way)> { (into.Track, into.Start, b, a, way) };
            if (then.Length > 0)
            {
                // The tail the other way.
                var turned = new Track(new[] { turn + way * (Wheelbase + 7f), turn }.Concat(then).ToList());
                ends.Add((turned, 0f, a, b, -way));
            }
            foreach (var (back, to, next, notBack, onwards) in ends)
            {
                var wrongBack = back == into.Track ? 0f : Touches(back);
                Vector2 rear = back.PointAt(to), front = back.PointAt(to + Wheelbase), ahead = Vector2.Normalize(front - rear);
                foreach (var on in _roads.Aways(next, notBack, Far))
                {
                    // Straight on for a step: it starts as it stands.
                    var step = front + ahead * 2f;
                    var track = Ways.Eased(new Track(new[] { rear, front }.Concat(Ways.Plain(on.Skip(Vector2.Dot(on[0] - step, onwards) > 2f ? 0 : 1).Prepend(step).ToList())).ToList()), _obstacles);
                    var wrong = wrongIn + wrongBack + Touches(track);
                    if (wrong >= least) continue;
                    least = wrong;
                    best = new VanRoute(into.Track, then.Length > 0 ? back : null, to, track);
                    if (wrong == 0f) return best;
                }
            }
        }
        return best ?? throw new InvalidOperationException($"no van gets to the street from {one} to {other}");
    }

    /// <summary>Along how much of its way the van would touch something.</summary>
    private float Touches(Track track)
    {
        if (_obstacles == null) return 0f;
        const float step = 0.3f;
        var wrong = 0f;
        for (var at = 0f; at <= track.Length - Wheelbase; at += step)
        {
            var (middle, degrees) = new Drive(track, 1f, Wheelbase, at).Pose();
            if (!Clear(_obstacles, middle, degrees, 0.12f)) wrong += step;
        }
        return wrong;
    }

    /// <summary>The whole van except the bumpers and the mirrors: they may brush a wall.</summary>
    /// <param name="more">Room on each side.</param>
    public static bool Clear(Obstacles obstacles, Vector2 middle, float degrees, float more = 0f)
    {
        var (sin, cos) = MathF.SinCos(degrees * MathF.PI / 180f);
        Vector2 ahead = new(sin, cos), right = new(cos, -sin);
        for (var z = -5; z <= 5; z++)
        for (var x = -2; x <= 2; x++)
            if (!obstacles.Free(middle + ahead * z * 0.46f + right * x * (0.4f + more / 2f))) return false;
        return true;
    }

    private static Vector2 Meet(Vector2 p, Vector2 d, Vector2 q, Vector2 e)
    {
        var cross = d.X * e.Y - d.Y * e.X;
        var t = ((q.X - p.X) * e.Y - (q.Y - p.Y) * e.X) / cross;
        return p + d * t;
    }
}
