using System.Numerics;

namespace GrossetoMod.Core.Map;

/// <summary>How the pictures of the materials lie on the faces: always at the size of the real thing, upright on the walls, down the slope on the roofs.</summary>
public static class Cover
{
    /// <summary>Metres covered by one repetition, as in Hyland Point (see STYLE.md).</summary>
    public static float Metres(Stuff stuff) => stuff switch
    {
        Stuff.Plaster => 3f, Stuff.Stone or Stuff.Pavers or Stuff.Flags or Stuff.Asphalt => 1f / 0.75f, Stuff.Slabs => 1f / 0.35f, Stuff.Grass => 2f, Stuff.Crops => 6f, Stuff.Gravel => 2.5f, Stuff.Tiles => RoofTiles.Metres, Stuff.Wall => 2f, Stuff.Boards => 1f / 0.8f, Stuff.Sheet or Stuff.Screed => 1f / 0.75f, Stuff.Panels => 1f / 0.4f, _ => 1f,
    };

    /// <summary>The two directions of the picture on a face that looks along <paramref name="normal"/>.</summary>
    /// <param name="along">For floors: the way the boards run. Zero follows the map.</param>
    public static (Vector3 Across, Vector3 Up) Axes(Vector3 normal, Vector3 along = default)
    {
        // Rounded, so that the pieces of one wall agree.
        normal = new Vector3(MathF.Round(normal.X, 3), MathF.Round(normal.Y, 3), MathF.Round(normal.Z, 3));
        if (new Vector2(normal.X, normal.Z).Length() < 0.05f) return along == default ? (Vector3.UnitX, Vector3.UnitZ) : (along, new Vector3(-along.Z, 0f, along.X));
        var across = Vector3.Normalize(Vector3.Cross(normal, Vector3.UnitY));
        var up = Vector3.Normalize(Vector3.Cross(across, normal));
        return (across, up.Y < 0f ? -up : up);
    }

    /// <summary>Shades of one material that nobody can tell apart are drawn as one: fewer things to draw. Gives the colour to use for each of the given ones.</summary>
    public static uint[] Merge(IReadOnlyList<uint> colors)
    {
        const int close = 9;
        var kept = new List<uint>();
        return colors.Select(color =>
        {
            foreach (var other in kept)
                if (color >> 24 == other >> 24 && Enumerable.Range(0, 3).All(i => Math.Abs((int)((color >> i * 8) & 255) - (int)((other >> i * 8) & 255)) <= close)) return other;
            kept.Add(color);
            return color;
        }).ToArray();
    }
}
