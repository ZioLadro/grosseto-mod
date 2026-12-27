namespace GrossetoMod.Core.Map;

/// <summary>The colours of the town, 0xRRGGBB.</summary>
public static class Paint
{
    public const uint
        Cream = 0xE8C98F, Ochre = 0xD79A52, Peach = 0xEDB98A, Pink = 0xE3A08A, PaleYellow = 0xE9D595, Rose = 0xE9BFB0,
        RedPlaster = 0xBF5F4C, OrangePlaster = 0xC96F45, Brick = 0xBA6E50, DarkBrick = 0x9A5540,
        Stone = 0xB3AA98, DarkStone = 0x8F887A, WarmStone = 0xCDBB9A, Marble = 0xF1ECE2, RoseMarble = 0xD9A79B, White = 0xF3F0EA,
        PorticoWall = 0xD8C9AE, Beam = 0x8A6A48, Wood = 0x6E4429, DarkWood = 0x40291C, Iron = 0x2F3230,
        GreenShutter = 0x2F6B4F, BrownShutter = 0x6B3B2A, Tiles = 0xB9694A, Glass = 0x35434D, LampGlass = 0xFFE9B8,
        Cotto = 0xA88068, ChurchBrick = 0xAB775C, Bronze = 0x5F5B47, OldBrick = 0xA67A62, OldDarkBrick = 0x86604F, Grass = 0x76894F, Field = 0x7C8A5A, Gravel = 0xAC9D84, Lane = 0x7F776E, Asphalt = 0x64666A, Trunk = 0x6B4E38,
        Paving = 0x8F867C, PaleStrip = 0xA79D90, Platform = 0x9B9187, Leaf = 0x4E7F3F, DarkLeaf = 0x3B6632, Pot = 0xB5613E, Canvas = 0xF2EBDD;

    public static readonly uint[] Signs = { 0x2E5E8C, 0xA83A32, 0x2F6B4F, 0xC98A2B, 0x5A3E6B, 0x3D4A50 };

    /// <summary>One of a few shades around a colour, for stones laid side by side. Few, because all the colours must fit in one palette.</summary>
    public static uint Grain(uint color, Random random) => Shade(color, 0.85f + random.Next(6) * 0.045f);

    public static uint Shade(uint color, float factor)
    {
        uint Part(int shift) => (uint)Math.Clamp((int)MathF.Round(((color >> shift) & 255) * factor), 0, 255) << shift;
        return Part(16) | Part(8) | Part(0);
    }
}
