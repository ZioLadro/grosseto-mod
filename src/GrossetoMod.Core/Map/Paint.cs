namespace GrossetoMod.Core.Map;

/// <summary>What something is made of. Decides which of the game's own textures covers it.</summary>
public enum Stuff { Flat, Plaster, Brick, Stone, Slabs, Pavers, Flags, Asphalt, Gravel, Grass, Wood, Tiles, Marble, Crops,
    // Indoors, always drawn with their picture, however small.
    Wall, Wallpaper, Boards, Squares, Sheet, Screed, Panels, PaleWood }

/// <summary>
/// The colours of the town, 0xSSRRGGBB: what it is made of (<see cref="Stuff"/>), then the colour.
/// The material travels with the colour, so whoever draws a wall need not think about it.
/// </summary>
public static class Paint
{
    private const uint
        Plaster = (uint)Stuff.Plaster << 24, Bricks = (uint)Stuff.Brick << 24, Rock = (uint)Stuff.Stone << 24, Slabs = (uint)Stuff.Slabs << 24, Pavers = (uint)Stuff.Pavers << 24,
        Flags = (uint)Stuff.Flags << 24, Tar = (uint)Stuff.Asphalt << 24, Pebbles = (uint)Stuff.Gravel << 24, Lawn = (uint)Stuff.Grass << 24, Boards = (uint)Stuff.Wood << 24,
        Sown = (uint)Stuff.Crops << 24, Coppi = (uint)Stuff.Tiles << 24, Polished = (uint)Stuff.Marble << 24;

    /// <summary>Indoors, with the tints that Hyland Point gives to the same pictures: they are used as they are.</summary>
    public const uint
        RoomWall = (uint)Stuff.Wall << 24 | 0xC4BCAB, WorkWall = (uint)Stuff.Wall << 24 | 0xB4B6B0, GreenDado = (uint)Stuff.Wall << 24 | 0x6F7F6C, GreyDado = (uint)Stuff.Wall << 24 | 0x5E6163, RoomCeiling = (uint)Stuff.Wall << 24 | 0xCFCAC0,
        FloralPaper = (uint)Stuff.Wallpaper << 24 | 0xC2B69A, FloorBoards = (uint)Stuff.Boards << 24 | 0x65584E, FloorSquares = (uint)Stuff.Squares << 24 | 0xD4C9B9, WallSquares = (uint)Stuff.Squares << 24 | 0xDAD8D2,
        SheetMetal = (uint)Stuff.Sheet << 24 | 0x8E9496, GreenMetal = (uint)Stuff.Sheet << 24 | 0x748C6F, WorkFloor = (uint)Stuff.Screed << 24 | 0xE2DDD4,
        RoomBeam = (uint)Stuff.PaleWood << 24 | 0x574A3F, CabinetWhite = (uint)Stuff.Wall << 24 | 0xE7E7E7, CabinetWood = (uint)Stuff.PaleWood << 24 | 0x5E4A3A, DarkPlanks = (uint)Stuff.Panels << 24 | 0x57493E, CounterWood = (uint)Stuff.Panels << 24 | 0x8A6848, DarkCounter = (uint)Stuff.Panels << 24 | 0x5A4030, Tray = (uint)Stuff.PaleWood << 24 | 0x7F6850, Skirting = (uint)Stuff.PaleWood << 24 | 0x57493E, PaleCounter = (uint)Stuff.PaleWood << 24 | 0xC9C2B2;

    public static bool Indoors(Stuff stuff) => stuff >= Stuff.Wall;

    public const uint
        Cream = Plaster | 0xE8C98F, Ochre = Plaster | 0xD79A52, Peach = Plaster | 0xEDB98A, Pink = Plaster | 0xE3A08A, PaleYellow = Plaster | 0xE9D595, Rose = Plaster | 0xE9BFB0,
        RedPlaster = Plaster | 0xBF5F4C, OrangePlaster = Plaster | 0xC96F45, PorticoWall = Plaster | 0xD8C9AE,
        Brick = Bricks | 0xBA6E50, DarkBrick = Bricks | 0x9A5540, ChurchBrick = Bricks | 0xAB775C, OldBrick = Bricks | 0xA67A62, OldDarkBrick = Bricks | 0x86604F, Cotto = Bricks | 0xA88068,
        Stone = Rock | 0xB3AA98, DarkStone = Rock | 0x8F887A, WarmStone = Rock | 0xCDBB9A, Marble = Polished | 0xF1ECE2, RoseMarble = Polished | 0xD9A79B, White = 0xF3F0EA,
        Beam = Boards | 0x8A6A48, Wood = Boards | 0x6E4429, DarkWood = Boards | 0x40291C, Iron = 0x2F3230, SkateYellow = 0xFFBC19,
        GreenShutter = 0x2F6B4F, BrownShutter = 0x6B3B2A, Tiles = Coppi | 0xB9694A, Glass = 0x35434D, LampGlass = 0xFFE9B8,
        Bronze = 0x5F5B47, Grass = Lawn | 0x76894F, Field = Lawn | 0x7C8A5A, Gravel = Pebbles | 0xAC9D84, Lane = Flags | 0x7F776E, Asphalt = Tar | 0x64666A, Trunk = 0x6B4E38,
        Paving = Pavers | 0x8F867C, PaleStrip = Slabs | 0xA79D90, Platform = Slabs | 0x9B9187, Leaf = 0x4E7F3F, DarkLeaf = 0x3B6632, Wheat = Sown | 0xB9A45E, Ploughed = Sown | 0x7D6244, Clover = Sown | 0x6B7F45, Stubble = Sown | 0x9C8F58, Vines = Sown | 0x5E7040, Woods = Sown | 0x3D5232, Scrub = Sown | 0x4E6239, Hay = Sown | 0xC2A75F, Pot = 0xB5613E, Canvas = 0xF2EBDD;

    public static readonly uint[] Signs = { 0x2E5E8C, 0xA83A32, 0x2F6B4F, 0xC98A2B, 0x5A3E6B, 0x3D4A50 };

    /// <summary>Compared with the first drawings: Hyland Point is darker and less colourful. See STYLE.md.</summary>
    private const float Saturation = 0.56f;

    public static Stuff StuffOf(uint color) => (Stuff)(color >> 24);

    /// <summary>One of a few shades around a colour, for stones laid side by side. Few, because all the colours must fit in one palette.</summary>
    public static uint Grain(uint color, Random random) => Shade(color, 0.85f + random.Next(6) * 0.045f);

    public static uint Shade(uint color, float factor) => Each(color, c => c * factor);

    /// <summary>A colour as it appears in the game, in the tones of Hyland Point: bright ones lose more than dark ones.</summary>
    public static uint Toned(uint color)
    {
        if (Indoors(StuffOf(color))) return color;
        var light = ((color >> 16) & 255) * 0.3f + ((color >> 8) & 255) * 0.59f + (color & 255) * 0.11f;
        // Concrete and stone are the darkest things of Hyland Point, whatever their tint.
        var factor = (0.92f - 0.28f * light / 255f) * StuffOf(color) switch { Stuff.Stone => 0.74f, Stuff.Marble => 0.88f, _ => 1f };
        return Each(color, c => (light + (c - light) * Saturation) * factor);
    }

    private static uint Each(uint color, Func<float, float> change)
    {
        uint Part(int shift) => (uint)Math.Clamp((int)MathF.Round(change((color >> shift) & 255)), 0, 255) << shift;
        return color & 0xFF000000 | Part(16) | Part(8) | Part(0);
    }
}
