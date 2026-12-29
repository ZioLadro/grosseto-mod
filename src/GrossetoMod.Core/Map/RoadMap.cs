using System.Numerics;

namespace GrossetoMod.Core.Map;

/// <summary>The streets as cars see them: where they join, the way from one spot to another, and the ring around the walls.</summary>
public sealed class RoadMap
{
    /// <param name="To">Index of the corner at the other end.</param>
    private readonly record struct Link(int To, float Length, float Width, bool Outside);

    /// <summary>Narrower ones are car parks and service lanes.</summary>
    private const float Lane = 6f * OldTown.Scale;

    private readonly List<Vector2> _corners = new();
    private readonly List<List<Link>> _links = new();
    private readonly MapLayout _layout;

    /// <param name="open">Whether a car fits there. Streets that only exist on paper are left out.</param>
    public RoadMap(MapLayout layout, Func<Vector2, bool> open)
    {
        _layout = layout;
        var known = new Dictionary<(int, int), int>();
        int Corner(Vector2 p)
        {
            var key = ((int)MathF.Round(p.X * 50f), (int)MathF.Round(p.Y * 50f));
            if (known.TryGetValue(key, out var index)) return index;
            _corners.Add(p);
            _links.Add(new List<Link>());
            return known[key] = _corners.Count - 1;
        }
        foreach (var street in layout.Streets.Where(s => !s.Foot))
            for (var i = 0; i + 1 < street.Line.Count; i++)
            {
                Vector2 a = street.Line[i], b = street.Line[i + 1];
                var length = Vector2.Distance(a, b);
                if (length < 0.02f || !Enumerable.Range(0, (int)length + 2).All(k => open(Vector2.Lerp(a, b, k / ((int)length + 1f))))) continue;
                int from = Corner(a), to = Corner(b);
                if (from == to) continue;
                var outside = !Outline.Contains(layout.OuterWall, (a + b) / 2f);
                _links[from].Add(new Link(to, length, street.Width, outside));
                _links[to].Add(new Link(from, length, street.Width, outside));
            }
        Ring = FindRing();
    }

    /// <summary>All around the walls and back to the start, counter-clockwise, which keeps the town on the left.</summary>
    public IReadOnlyList<Vector2> Ring { get; }

    /// <summary>Half a car, with a hand's breadth on each side.</summary>
    private const float Room = 1.1f;

    public static RoadMap Read(MapLayout layout, Rampart rampart, Lots lots) =>
        new(layout, p => !lots.Near(p, Room) && (!rampart.Covers(p) || rampart.Passages.Any(g => g.Contains(p))));

    /// <summary>From the corner nearest to one spot to the corner nearest to another. Empty if no street joins them.</summary>
    /// <param name="notBack">The corner the car comes from: it does not turn round.</param>
    public List<Vector2> Way(Vector2 from, Vector2 to, Vector2? notBack = null)
    {
        // Only corners one can really get to: a yard cut off from the rest may be nearer.
        var start = Nearest(from, _ => true);
        var closed = notBack is { } back ? Nearest(back, _ => true) : -1;
        var reached = Reach(start, _ => 1f, closed);
        var end = Nearest(to, i => reached.Cost[i] < float.MaxValue);
        return Back(reached.Before, start, end).Select(i => _corners[i]).ToList();
    }

    private List<Vector2> FindRing()
    {
        // A post every few metres of wall would follow every bastion: a handful, well apart, gives the road its sense.
        const int posts = 7;
        var middle = Outline.Center(_layout.OuterWall);
        var home = Enumerable.Range(0, _corners.Count).Where(i => _links[i].Any(l => l.Outside && l.Width > Lane)).ToList();
        if (home.Count == 0) return new List<Vector2>();
        var corners = new List<int>();
        for (var i = 0; i < posts; i++)
        {
            var angle = i * 2f * MathF.PI / posts;
            var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            // Where the ray leaves the walls, and some metres more.
            var far = Enumerable.Range(1, 1000).Select(k => k * 0.5f).Last(d => Outline.Contains(_layout.OuterWall, middle + direction * d));
            corners.Add(home.MinBy(c => Vector2.Distance(_corners[c], middle + direction * (far + 9f))));
        }
        corners = corners.Distinct().ToList();
        // Roads far from the walls only when there is no other.
        float Dear(Link l) => l.Outside ? 1f + MathF.Max(0f, Streets.Distance(_corners[l.To], Closed(_layout.OuterWall)) - 12f) / 60f + (l.Width > Lane ? 0f : 2f) : 50f;
        var ring = new List<int>();
        for (var i = 0; i < corners.Count; i++)
        {
            var leg = Back(Reach(corners[i], Dear).Before, corners[i], corners[(i + 1) % corners.Count]);
            if (leg.Count == 0) return new List<Vector2>();
            ring.AddRange(leg.Take(leg.Count - 1));
        }
        return Unspurred(ring).Select(i => _corners[i]).ToList();
    }

    private static List<Vector2> Closed(List<Vector2> outline) => outline.Append(outline[0]).ToList();

    /// <summary>Without the bits driven up and down again to touch a post.</summary>
    private static List<int> Unspurred(List<int> ring)
    {
        for (var again = true; again && ring.Count > 3;)
        {
            again = false;
            for (var i = 0; i < ring.Count && !again; i++)
            {
                int before = ring[(i + ring.Count - 1) % ring.Count], after = ring[(i + 1) % ring.Count];
                if (before != after && ring[i] != after) continue;
                ring.RemoveAt(i);
                if (before == after) ring.RemoveAt(i % ring.Count);
                again = true;
            }
        }
        return ring;
    }

    private int Nearest(Vector2 p, Func<int, bool> allowed) => Enumerable.Range(0, _corners.Count).Where(allowed).MinBy(i => Vector2.DistanceSquared(_corners[i], p));

    private (float[] Cost, int[] Before) Reach(int start, Func<Link, float> dear, int closed = -1)
    {
        var cost = Enumerable.Repeat(float.MaxValue, _corners.Count).ToArray();
        var before = Enumerable.Repeat(-1, _corners.Count).ToArray();
        var queue = new PriorityQueue<int, float>();
        cost[start] = 0f;
        queue.Enqueue(start, 0f);
        while (queue.TryDequeue(out var at, out var paid))
        {
            if (paid > cost[at]) continue;
            foreach (var link in _links[at])
            {
                if (link.To == closed && at == start) continue;
                var next = paid + link.Length * dear(link);
                if (next >= cost[link.To]) continue;
                cost[link.To] = next;
                before[link.To] = at;
                queue.Enqueue(link.To, next);
            }
        }
        return (cost, before);
    }

    private static List<int> Back(int[] before, int start, int end)
    {
        var way = new List<int>();
        for (var at = end; at != -1; at = before[at])
        {
            way.Add(at);
            if (at != start) continue;
            way.Reverse();
            return way;
        }
        return new List<int>();
    }
}
