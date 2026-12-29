using System.Numerics;

namespace GrossetoMod.Core.Map;

/// <summary>
/// At the scale of the map the real streets are too narrow to walk and drive in. The houses on both sides step back:
/// only their street walls move, and never outwards, so nobody loses a neighbour or gets into the way.
/// </summary>
public static class WideStreets
{
    /// <summary>From wall to wall.</summary>
    public const float Street = 6.2f, MainStreet = 7.4f, Alley = 3.6f;
    /// <summary>Between the edge of the walls and a house that stands against them, parapet included.</summary>
    private const float WallWalk = 2.9f;
    private const float Paved = 5f, MainPaved = 5.8f;
    /// <summary>No house loses more than this on one side.</summary>
    private const float Most = 2.4f;
    private const float Step = 0.2f;

    private static readonly string[] Main = { "Corso Carducci", "Via Mazzini", "Via Garibaldi", "Via Ricasoli" };

    /// <param name="still">Buildings that stay as they are: the other side of the street makes room for both.</param>
    public static void Widen(MapLayout layout, Rampart rampart, Func<long, bool> still)
    {
        var lots = new Lots(layout.Buildings);
        // Everything is measured before anything moves.
        var moved = layout.Buildings.Select(lot => still(lot.Id) ? lot : SetBack(lot, layout, rampart, lots, still)).ToList();
        layout.Buildings.Clear();
        layout.Buildings.AddRange(moved);

        lots = new Lots(layout.Buildings);
        bool Free(Vector2 p) => !lots.Occupied(p) && !rampart.Covers(p);
        bool AtHome(Vector2 p) => Outline.Contains(layout.InnerWall, p) && !rampart.Covers(p) && !rampart.Passages.Any(g => g.Contains(p, 4f)) && !layout.Gates.Any(g => Streets.Distance(p, new[] { g.From, g.To }) < 14f);
        for (var s = 0; s < layout.Streets.Count; s++)
            if (!layout.Streets[s].Foot) layout.Streets[s] = layout.Streets[s] with { Line = Finer(layout.Streets[s].Line, layout.InnerWall) };
        var shifts = new Dictionary<(int, int), List<Vector2>>();
        foreach (var street in layout.Streets.Where(s => !s.Foot))
            for (var i = 0; i < street.Line.Count; i++)
            {
                if (!AtHome(street.Line[i])) continue;
                if (!shifts.TryGetValue(Key(street.Line[i]), out var list)) shifts[Key(street.Line[i])] = list = new List<Vector2>();
                // A bit of the neighbours' shift, so that the street does not zigzag.
                var here = ToMiddle(street.Line, i, Free);
                list.Add(i == 0 || i == street.Line.Count - 1 ? here : (here * 2f + ToMiddle(street.Line, i - 1, Free) + ToMiddle(street.Line, i + 1, Free)) / 4f);
            }
        for (var s = 0; s < layout.Streets.Count; s++)
        {
            var street = layout.Streets[s];
            var line = street.Line.Select(p => shifts.TryGetValue(Key(p), out var list) ? p + list.Aggregate(Vector2.Zero, (a, b) => a + b) / list.Count : p).ToList();
            var paved = !street.Foot && street.Line.All(p => Outline.Contains(layout.InnerWall, p)) ? Math.Max(street.Width, Main.Contains(street.Name) ? MainPaved : Paved) : street.Width;
            layout.Streets[s] = street with { Line = line, Width = paved };
        }
    }

    /// <summary>More corners on long stretches: each finds the middle for itself.</summary>
    private static List<Vector2> Finer(IReadOnlyList<Vector2> line, IReadOnlyList<Vector2> town)
    {
        const float piece = 5f;
        var finer = new List<Vector2> { line[0] };
        for (var i = 0; i + 1 < line.Count; i++)
        {
            var pieces = Outline.Contains(town, line[i]) && Outline.Contains(town, line[i + 1]) ? Math.Max(1, (int)MathF.Round(Vector2.Distance(line[i], line[i + 1]) / piece)) : 1;
            for (var k = 1; k <= pieces; k++) finer.Add(k == pieces ? line[i + 1] : Vector2.Lerp(line[i], line[i + 1], k / (float)pieces));
        }
        return finer;
    }

    private static (int, int) Key(Vector2 p) => ((int)MathF.Round(p.X * 50f), (int)MathF.Round(p.Y * 50f));

    /// <summary>From a corner of a street to the middle between the walls.</summary>
    private static Vector2 ToMiddle(IReadOnlyList<Vector2> line, int i, Func<Vector2, bool> free)
    {
        const float far = 7f, most = 1.6f, least = 2.7f;
        var along = line[Math.Min(i + 1, line.Count - 1)] - line[Math.Max(i - 1, 0)];
        if (along.Length() < 0.01f) return Vector2.Zero;
        var side = Vector2.Normalize(new Vector2(-along.Y, along.X));
        // The plan is not exact: a street may start in a wall.
        var open = Enumerable.Range(0, 17).SelectMany(k => new[] { k * Step, -k * Step }).Where(d => free(line[i] + side * d)).Select(d => (float?)d).FirstOrDefault();
        if (open is not { } start) return Vector2.Zero;
        var from = line[i] + side * start;
        float left = Room(from, side, far, free), right = Room(from, -side, far, free);
        // Along a square or a yard it only keeps away from the wall.
        var shift = left < far && right < far ? (left - right) / 2f : left >= far && right >= far ? 0f : left >= far ? Math.Max(0f, least - right) : -Math.Max(0f, least - left);
        return side * Math.Clamp(start + shift, -most - Math.Abs(start), most + Math.Abs(start));
    }

    private static float Room(Vector2 from, Vector2 way, float most, Func<Vector2, bool> free)
    {
        for (var d = Step; d < most; d += Step)
            if (!free(from + way * d)) return d;
        return most;
    }

    private static MapLayout.Lot SetBack(MapLayout.Lot lot, MapLayout layout, Rampart rampart, Lots lots, Func<long, bool> still)
    {
        var outline = lot.Outline;
        var needs = Enumerable.Range(0, outline.Count).Select(i => Need(outline, i, layout, rampart, lots, still)).ToArray();
        if (needs.All(n => n <= 0.05f)) return lot;
        var area = Outline.Area(outline);
        // A small or crooked house folds sooner than the others: it is cut straight then, or gives what it can.
        foreach (var part in new[] { 1f, 0.8f, 0.6f, 0.4f, 0.2f })
        {
            if (Outline.Moved(outline, i => -needs[i] * part) is { } back && Fits(back)) return lot with { Outline = Outline.Clean(back) };
            if (Cut(outline, i => needs[i] * part) is { } rest && Fits(rest)) return lot with { Outline = rest };
        }
        return lot;

        bool Fits(IReadOnlyList<Vector2> p) => p.Count >= 3 && Outline.Area(p) is var left && left > area * 0.45f && left > 9f && p.All(q => Outline.Contains(outline, q) || Near(outline, q));
    }

    /// <summary>Only for walls at the very front: a wall in a recess would take the wings away.</summary>
    private static List<Vector2>? Cut(IReadOnlyList<Vector2> outline, Func<int, float> need)
    {
        var rest = outline.ToList();
        for (var i = 0; i < outline.Count; i++)
        {
            var (deep, way) = (need(i), Outline.OutOf(outline, i));
            if (deep <= 0.05f || outline.Any(p => Vector2.Dot(p - outline[i], way) > 0.6f)) continue;
            rest = Outline.KeepLeft(rest, outline[i] - way * deep, outline[(i + 1) % outline.Count] - outline[i]);
            if (rest.Count < 3) return null;
        }
        return rest;
    }

    private static bool Near(IReadOnlyList<Vector2> outline, Vector2 p) =>
        Streets.Distance(p, outline.Append(outline[0]).ToList()) < 0.05f;

    /// <summary>How far one wall has to go back.</summary>
    private static float Need(IReadOnlyList<Vector2> outline, int edge, MapLayout layout, Rampart rampart, Lots lots, Func<long, bool> still)
    {
        Vector2 a = outline[edge], b = outline[(edge + 1) % outline.Count], way = Outline.OutOf(outline, edge);
        var need = 0f;
        var samples = Math.Clamp((int)((b - a).Length() / 1.5f), 1, 12);
        for (var k = 0; k < samples; k++)
        {
            var from = Vector2.Lerp(a, b, (k + 0.5f) / samples) + way * 0.05f;
            if (rampart.IsOnTop(from))
            {
                float Edge(Vector2 p) => rampart.Stretches.Min(s => Streets.Distance(p, s.OuterTop));
                if (Edge(from + way * 0.3f) is var left && left < Edge(from) - 0.15f) need = Math.Max(need, WallWalk - left - 0.3f);
            }
            var wide = 0f;
            foreach (var street in layout.Streets)
            {
                var wanted = street.Foot ? Alley : Main.Contains(street.Name) ? MainStreet : Street;
                if (wanted > wide && Crosses(from, from + way * wanted, street.Line)) wide = wanted;
            }
            if (wide == 0f) continue;
            for (var d = 0f; d < wide; d += Step)
            {
                var p = from + way * d;
                var facing = lots.At(p);
                if (facing == null && !rampart.Covers(p)) continue;
                // Next door, or an inner corner of the same house: no street in between.
                if (d < 0.4f) break;
                need = Math.Max(need, (wide - d) / (facing == null || still(facing.Id) ? 1f : 2f));
                break;
            }
        }
        return Math.Min(need, Most);
    }

    private static bool Crosses(Vector2 a, Vector2 b, IReadOnlyList<Vector2> line)
    {
        for (var i = 0; i + 1 < line.Count; i++)
        {
            Vector2 c = line[i], d = line[i + 1], u = b - a, v = d - c;
            var cross = Outline.Cross(u, v);
            if (MathF.Abs(cross) < 1e-6f) continue;
            float s = Outline.Cross(c - a, v) / cross, t = Outline.Cross(c - a, u) / cross;
            if (s is >= 0f and <= 1f && t is >= 0f and <= 1f) return true;
        }
        return false;
    }
}
