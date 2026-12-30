using System.Numerics;
using System.Text.Json;

namespace GrossetoMod.Core.Map;

/// <summary>The real plan of the town, written by tools/osm-layout.mjs.</summary>
public sealed class MapLayout
{
    public sealed record Lot(long Id, string Name, int Levels, List<Vector2> Outline);
    /// <param name="Foot">Only for people: paths, steps.</param>
    public sealed record Street(long Id, string Name, float Width, bool Foot, List<Vector2> Line);
    /// <param name="From">Outside the walls.</param>
    /// <param name="To">Inside the walls.</param>
    /// <param name="Gap">Width of the break in the walls, or zero for a vaulted passage.</param>
    public sealed record Gate(string Name, Vector2 From, Vector2 To, float Gap);

    public List<Lot> Buildings { get; } = new();
    /// <summary>Buildings just outside the walls.</summary>
    public List<Lot> Backdrop { get; } = new();
    public List<Lot> Squares { get; } = new();
    public List<Lot> Greens { get; } = new();
    public List<Street> Streets { get; } = new();
    /// <summary>Garden walls.</summary>
    public List<List<Vector2>> Fences { get; } = new();
    public List<Vector2> Trees { get; } = new();
    /// <summary>Real shops, by tools/osm-shops.mjs.</summary>
    public List<(string Name, Vector2 At)> Shops { get; } = new();
    public Dictionary<string, Vector2> Points { get; } = new();
    /// <summary>Foot of the walls towards the country, counter-clockwise.</summary>
    public List<Vector2> OuterWall { get; } = new();
    /// <summary>Foot of the walls towards the town, counter-clockwise.</summary>
    public List<Vector2> InnerWall { get; } = new();
    /// <summary>In the order of the walls.</summary>
    public List<Gate> Gates { get; } = new();

    /// <param name="scale">Size of the map compared with the real town.</param>
    public static MapLayout Read(string json, float scale)
    {
        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        var layout = new MapLayout();
        Vector2 Point(JsonElement e) => new Vector2(e[0].GetSingle(), e[1].GetSingle()) * scale;
        List<Vector2> Points(JsonElement e) => e.EnumerateArray().Select(Point).ToList();
        List<Lot> Lots(string name) => root.GetProperty(name).EnumerateArray().Select(e => new Lot(
            e.GetProperty("id").GetInt64(), e.GetProperty("name").GetString() ?? "", e.GetProperty("levels").GetInt32(),
            Outline.Clean(Points(e.GetProperty("outline"))))).ToList();
        layout.Buildings.AddRange(Lots("buildings"));
        layout.Backdrop.AddRange(Lots("backdrop"));
        layout.Squares.AddRange(Lots("squares"));
        layout.Greens.AddRange(Lots("greens"));
        layout.Streets.AddRange(root.GetProperty("streets").EnumerateArray().Select(e => new Street(
            e.GetProperty("id").GetInt64(), e.GetProperty("name").GetString() ?? "", e.GetProperty("width").GetSingle() * scale, e.GetProperty("foot").GetBoolean(), Points(e.GetProperty("line")))));
        layout.Fences.AddRange(root.GetProperty("fences").EnumerateArray().Select(e => Points(e.GetProperty("line"))));
        layout.Shops.AddRange(root.GetProperty("shops").EnumerateArray().Select(e => (e.GetProperty("name").GetString()!, Point(e.GetProperty("at")))));
        layout.Trees.AddRange(Points(root.GetProperty("trees")));
        foreach (var point in root.GetProperty("points").EnumerateArray())
            layout.Points[point.GetProperty("name").GetString()!] = Point(point.GetProperty("at"));
        var walls = root.GetProperty("walls");
        layout.OuterWall.AddRange(Outline.Untied(Outline.Clean(Points(walls.GetProperty("outer")), 0.25f * scale)));
        layout.InnerWall.AddRange(Outline.Clean(Points(walls.GetProperty("inner")), 0.8f * scale));
        layout.Gates.AddRange(walls.GetProperty("gates").EnumerateArray().Select(e => new Gate(
            e.GetProperty("name").GetString()!, Point(e.GetProperty("from")), Point(e.GetProperty("to")), e.TryGetProperty("gap", out var gap) ? gap.GetSingle() * scale : 0f)));
        return layout;
    }
}
