namespace GrossetoMod.Core.Map;

/// <summary>The picture of a roof of "coppi", the round tiles of Tuscany: Hyland Point has nothing like them. Repeats on every side.</summary>
public static class RoofTiles
{
    public const int Size = 512;
    /// <summary>Metres covered by the picture.</summary>
    public const float Metres = 1.6f;
    private const int Columns = 8, Rows = 4;

    /// <summary>Shades of grey, 0 to 1, from the bottom left. The colour of the roof comes on top.</summary>
    public static float[] Draw()
    {
        var random = new Random(58100);
        var tones = Enumerable.Range(0, Columns * Rows).Select(_ => 0.8f + (float)random.NextDouble() * 0.28f).ToArray();
        var pixels = new float[Size * Size];
        const float width = Size / (float)Columns, height = Size / (float)Rows;
        for (var y = 0; y < Size; y++)
        for (var x = 0; x < Size; x++)
        {
            var column = (int)(x / width);
            var across = (x / width - column) * 2f - 1f;
            // Ridges and channels take turns, half a tile apart along the slope.
            var ridge = column % 2 == 0;
            var along = y / height + (ridge ? 0f : 0.5f);
            var row = (int)along % Rows;
            along -= MathF.Floor(along);
            var round = MathF.Sqrt(Math.Max(0f, 1f - across * across));
            var light = ridge ? 0.5f + 0.5f * round : 0.62f - 0.34f * (1f - MathF.Abs(across));
            // The lower end of each tile lies on the next one and throws a shadow.
            if (along < 0.07f) light *= 0.55f + along * 6f;
            else if (along < 0.12f) light *= 1.08f;
            pixels[y * Size + x] = Math.Clamp(light * tones[row * Columns + column] * (0.96f + (float)random.NextDouble() * 0.08f), 0f, 1f);
        }
        return pixels;
    }
}
