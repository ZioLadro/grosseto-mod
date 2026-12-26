using System.Numerics;
using System.Text.Json;

namespace GrossetoMod.Core.Map;

/// <summary>The real plan of the town, written by tools/osm-layout.mjs.</summary>
public sealed class MapLayout
{
    public sealed record Lot(long Id, string Name, int Levels, List<Vector2> Outline);

    public List<Lot> Buildings { get; } = new();
    public List<Lot> Squares { get; } = new();
    public Dictionary<string, Vector2> Points { get; } = new();

    /// <param name="scale">Size of the map compared with the real town.</param>
    public static MapLayout Read(string json, float scale)
    {
        using var document = JsonDocument.Parse(json);
        var layout = new MapLayout();
        Vector2 Point(JsonElement e) => new Vector2(e[0].GetSingle(), e[1].GetSingle()) * scale;
        List<Lot> Lots(string name) => document.RootElement.GetProperty(name).EnumerateArray().Select(e => new Lot(
            e.GetProperty("id").GetInt64(), e.GetProperty("name").GetString() ?? "", e.GetProperty("levels").GetInt32(),
            Outline.Clean(e.GetProperty("outline").EnumerateArray().Select(Point)))).ToList();
        layout.Buildings.AddRange(Lots("buildings"));
        layout.Squares.AddRange(Lots("squares"));
        foreach (var point in document.RootElement.GetProperty("points").EnumerateArray())
            layout.Points[point.GetProperty("name").GetString()!] = Point(point.GetProperty("at"));
        return layout;
    }
}
