using System.Numerics;

namespace GrossetoMod.Core.Police;

/// <summary>A line to drive along, with its corners rounded, measured in metres from its start.</summary>
public sealed class Track
{
    private const float Corner = 4f, Step = 0.8f;
    private readonly List<Vector2> _points;
    private readonly float[] _at;

    /// <param name="closed">Whether the end joins the start.</param>
    /// <param name="aside">How far to the right of the line, as traffic goes in Italy and in Hyland Point.</param>
    public Track(IReadOnlyList<Vector2> corners, bool closed = false, float aside = 0f)
    {
        if (corners.Count < 2) throw new ArgumentException("a track needs two corners");
        Closed = closed;
        _points = Rounded(Aside(corners, closed, aside), closed);
        if (closed) _points.Add(_points[0]);
        _at = new float[_points.Count];
        for (var i = 1; i < _points.Count; i++) _at[i] = _at[i - 1] + Vector2.Distance(_points[i - 1], _points[i]);
    }

    public bool Closed { get; }
    public float Length => _at[^1];

    public Vector2 PointAt(float distance)
    {
        distance = Closed ? Wrap(distance) : Math.Clamp(distance, 0f, Length);
        var i = Array.BinarySearch(_at, distance);
        if (i < 0) i = ~i;
        if (i == 0) return _points[0];
        i = Math.Min(i, _points.Count - 1);
        var part = _at[i] - _at[i - 1];
        return part < 1e-5f ? _points[i] : Vector2.Lerp(_points[i - 1], _points[i], (distance - _at[i - 1]) / part);
    }

    /// <summary>Which way the line goes there.</summary>
    public Vector2 HeadingAt(float distance)
    {
        // Past the ends of an open line the line goes straight on.
        var d = Closed ? distance : Math.Clamp(distance, 0.5f, Math.Max(0.5f, Length - 0.5f));
        var way = PointAt(d + 0.5f) - PointAt(d - 0.5f);
        return way.LengthSquared() < 1e-8f ? Vector2.UnitY : Vector2.Normalize(way);
    }

    /// <summary>The distance at which the line passes closest to a spot.</summary>
    public float Closest(Vector2 spot)
    {
        float best = 0f, nearest = float.MaxValue;
        for (var i = 1; i < _points.Count; i++)
        {
            Vector2 a = _points[i - 1], b = _points[i] - a;
            var t = Math.Clamp(Vector2.Dot(spot - a, b) / Math.Max(1e-6f, b.LengthSquared()), 0f, 1f);
            var away = Vector2.DistanceSquared(spot, a + b * t);
            if (away >= nearest) continue;
            nearest = away;
            best = _at[i - 1] + (_at[i] - _at[i - 1]) * t;
        }
        return best;
    }

    /// <summary>A stretch as corners, going forward. On a closed line it may pass the start.</summary>
    public List<Vector2> Cut(float from, float to)
    {
        if (to < from && Closed) to += Length;
        var cut = new List<Vector2>();
        for (var d = from; d < to; d += 2f) cut.Add(PointAt(d));
        cut.Add(PointAt(to));
        return cut;
    }

    private float Wrap(float distance) => (distance % Length + Length) % Length;

    private static List<Vector2> Aside(IReadOnlyList<Vector2> p, bool closed, float aside)
    {
        if (aside == 0f) return p.ToList();
        var moved = new List<Vector2>();
        for (var i = 0; i < p.Count; i++)
        {
            Vector2 before = i > 0 ? p[i - 1] : closed ? p[^1] : p[0], after = i + 1 < p.Count ? p[i + 1] : closed ? p[0] : p[^1];
            var way = Vector2.Normalize(after - before);
            moved.Add(p[i] + new Vector2(way.Y, -way.X) * aside);
        }
        return moved;
    }

    /// <summary>Every corner becomes a curve that starts some metres before it and ends as many after.</summary>
    private static List<Vector2> Rounded(IReadOnlyList<Vector2> p, bool closed)
    {
        var line = new List<Vector2>();
        void Add(Vector2 q)
        {
            if (line.Count == 0 || Vector2.Distance(line[^1], q) > 0.05f) line.Add(q);
        }
        for (var i = 0; i < p.Count; i++)
        {
            if (!closed && (i == 0 || i == p.Count - 1)) { Add(p[i]); continue; }
            Vector2 before = p[(i + p.Count - 1) % p.Count], after = p[(i + 1) % p.Count];
            Vector2 a = p[i] + Shortened(before - p[i]), b = p[i] + Shortened(after - p[i]);
            var steps = Math.Max(2, (int)(Vector2.Distance(a, b) / Step));
            for (var k = 0; k <= steps; k++)
            {
                var t = k / (float)steps;
                Add(Vector2.Lerp(Vector2.Lerp(a, p[i], t), Vector2.Lerp(p[i], b, t), t));
            }
        }
        return line;
    }

    private static Vector2 Shortened(Vector2 side)
    {
        var length = side.Length();
        return length < 1e-5f ? Vector2.Zero : side / length * Math.Min(Corner, length / 2f);
    }
}
