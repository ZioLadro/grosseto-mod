using System.Numerics;

namespace GrossetoMod.Core.Map;

/// <summary>How important a name is on the small map: the first ones win where there is no room for all.</summary>
public enum Rank { Main, Place, Street, House, Shop }

/// <summary>Everything in the town that has a name, and where the player stands.</summary>
public sealed class TownNames
{
    /// <summary>A long street says its name again after this many metres.</summary>
    private const float Again = 45f;

    public sealed record Name(string Text, Vector2 At, Rank Rank);

    private readonly MapLayout _layout;
    private readonly Rampart _rampart;

    public IReadOnlyList<Name> All { get; }

    /// <param name="layout">As it is built: <see cref="OldTown.Plan"/>.</param>
    public TownNames(MapLayout layout, IReadOnlyList<TownChart.Spot> spots, IEnumerable<(string Name, Vector2 At)> shops)
    {
        _layout = layout;
        _rampart = Rampart.Plan(layout);
        var names = spots.Where(s => !layout.Streets.Any(l => l.Name == s.Name)).Select(s => new Name(s.Name, s.At, s.Main ? Rank.Main : Rank.Place)).ToList();
        var known = names.Select(n => n.Text).ToHashSet();
        bool Inside(Vector2 p) => Outline.Contains(layout.OuterWall, p);
        foreach (var square in layout.Squares.Where(s => s.Name != "" && Inside(Outline.Center(s.Outline))))
            if (known.Add(square.Name)) names.Add(new Name(square.Name, Outline.Center(square.Outline), Rank.Place));
        foreach (var lot in layout.Buildings.Where(b => b.Name != ""))
            if (!names.Any(n => Vector2.Distance(n.At, Outline.Center(lot.Outline)) < 1f) && known.Add(lot.Name)) names.Add(new Name(lot.Name, Outline.Center(lot.Outline), Rank.House));
        foreach (var street in layout.Streets.Where(s => s.Name != "" && !known.Contains(s.Name)).GroupBy(s => s.Name))
        {
            var said = new List<Vector2>();
            foreach (var at in street.OrderByDescending(s => Length(s.Line)).SelectMany(s => Along(s.Line)))
            {
                if (!OnPicture(at) || said.Any(p => Vector2.Distance(p, at) < Again)) continue;
                said.Add(at);
                names.Add(new Name(street.Key, at, Rank.Street));
            }
        }
        names.AddRange(shops.Where(s => OnPicture(s.At) && !known.Contains(s.Name)).Select(s => new Name(s.Name, s.At, Rank.Shop)));
        All = names;
    }

    /// <summary>The square, the street or the piece of the walls where somebody stands. Null in the fields.</summary>
    public string? Where(Vector2 at, float height)
    {
        if (height > Rampart.Height - 1f && _rampart.IsOnTop(at)) return Nearest(p => p.StartsWith("Bastione"), at, 45f) ?? "Mura Medicee";
        if (_layout.Squares.FirstOrDefault(s => s.Name != "" && Outline.Contains(s.Outline, at)) is { } square) return square.Name;
        // Many little lanes have no name of their own: the nearest one that has is close enough.
        var (far, name) = _layout.Streets.Where(s => s.Name != "").Select(s => (Vector2.Distance(Streets.Nearest(at, s.Line), at) - s.Width / 2f, s.Name)).MinBy(s => s.Item1);
        return far < 14f ? name : null;
    }

    private string? Nearest(Func<string, bool> wanted, Vector2 at, float within) =>
        All.Where(n => wanted(n.Text) && Vector2.Distance(n.At, at) < within).MinBy(n => Vector2.Distance(n.At, at))?.Text;

    private static bool OnPicture(Vector2 at) => MathF.Max(MathF.Abs(TownChart.Place(at).X), MathF.Abs(TownChart.Place(at).Y)) < 0.49f;

    private static float Length(IReadOnlyList<Vector2> line) => line.Zip(line.Skip(1), Vector2.Distance).Sum();

    /// <summary>The middle first, then the rest from both sides.</summary>
    private static IEnumerable<Vector2> Along(IReadOnlyList<Vector2> line)
    {
        var length = Length(line);
        yield return At(length / 2f);
        for (var away = Again; away < length / 2f; away += Again)
        {
            yield return At(length / 2f - away);
            yield return At(length / 2f + away);
        }

        Vector2 At(float metres)
        {
            for (var i = 0; i + 1 < line.Count; i++)
            {
                var step = Vector2.Distance(line[i], line[i + 1]);
                if (metres <= step && step > 0f) return Vector2.Lerp(line[i], line[i + 1], metres / step);
                metres -= step;
            }
            return line[^1];
        }
    }
}
