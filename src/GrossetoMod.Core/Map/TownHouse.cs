using System.Numerics;

namespace GrossetoMod.Core.Map;

public enum Crown { Eaves, Battlements }

/// <summary>What a side of a building looks onto.</summary>
public enum Side { Blind, Street, Square }

/// <summary>The kit for ordinary buildings: change the style, not the code.</summary>
public sealed record HouseStyle
{
    public uint Wall { get; init; } = Paint.Cream;
    /// <summary>Ground floor, if different.</summary>
    public uint? Base { get; init; }
    public uint Trim { get; init; } = Paint.Stone;
    /// <summary>Zero for none.</summary>
    public uint Shutter { get; init; } = Paint.GreenShutter;
    public uint Roof { get; init; } = Paint.Tiles;
    public int UpperFloors { get; init; } = 2;
    public float GroundHeight { get; init; } = 3.7f;
    public float FloorHeight { get; init; } = 2.7f;
    public Arch Window { get; init; } = Arch.Flat;
    /// <summary>Arches to walk under, on the sides that look onto the square.</summary>
    public bool Arcade { get; init; }
    public bool Buttresses { get; init; }
    /// <summary>Joints of a rusticated ground floor.</summary>
    public bool Rusticated { get; init; }
    /// <summary>Balcony on this upper floor (1 is the first), on the square only.</summary>
    public int Balcony { get; init; }
    public Crown Crown { get; init; }
    public float BayWidth { get; init; } = 2.6f;
    /// <summary>Shop windows among the doors of the ground floor.</summary>
    public bool Shops { get; init; } = true;
    /// <summary>A street lamp on the longest side.</summary>
    public bool Lamp { get; init; }
    /// <summary>Small details, worth their triangles only near the player.</summary>
    public bool Fine { get; init; } = true;

    public float Height => GroundHeight + UpperFloors * FloorHeight;
}

public static class TownHouse
{
    private const float PorticoDepth = 2.6f;
    private const float WallThickness = 0.5f;

    /// <param name="ownGroundFloor">Walls whose ground floor is drawn by somebody else.</param>
    public static void Build(MapMesh mesh, IReadOnlyList<Vector2> outline, HouseStyle style, long seed, Func<Vector2, Side> looksOnto, Func<int, bool>? ownGroundFloor = null)
    {
        var random = new Random((int)(seed % int.MaxValue));
        var sides = Enumerable.Range(0, outline.Count).Select(i =>
        {
            var middle = (outline[i] + outline[(i + 1) % outline.Count]) / 2f;
            return looksOnto(middle + Outline.OutOf(outline, i) * 0.5f);
        }).ToArray();
        bool Arcaded(int i) => style.Arcade && sides[i] == Side.Square && Length(outline, i) > 1.6f;
        var arcade = Enumerable.Range(0, outline.Count).Any(Arcaded);

        // Under the arcade the ground floor steps back.
        var ground = outline;
        if (arcade)
        {
            for (var i = 0; i < outline.Count; i++)
            {
                if (!Arcaded(i)) continue;
                var back = Outline.KeepLeft(ground, outline[i] - Outline.OutOf(outline, i) * PorticoDepth, outline[(i + 1) % outline.Count] - outline[i]);
                if (back.Count >= 3) ground = back;
            }
            Shell(mesh, ground, 0f, style.GroundHeight, Paint.PorticoWall, true);
            Cap(mesh, outline, style.GroundHeight, Paint.Beam, false);
            Shell(mesh, outline, style.GroundHeight, style.Height, style.Wall, true);
        }
        else
        {
            Shell(mesh, outline, 0f, style.GroundHeight, style.Base ?? style.Wall, true, ownGroundFloor);
            Shell(mesh, outline, style.GroundHeight, style.Height, style.Wall, true);
        }

        for (var i = 0; i < outline.Count; i++)
        {
            if (sides[i] == Side.Blind) continue;
            var wall = Facade.Over(mesh, outline, i);
            var onSquare = sides[i] == Side.Square;
            var arcaded = Arcaded(i);
            var (own, edge) = (ownGroundFloor?.Invoke(i) == true, i);
            mesh.At(Detail.Near, () =>
            {
                if (arcaded) DrawArcade(wall, style, random);
                else if (!own) DrawGroundFloor(wall, style, random);
                DrawUpperFloors(wall, style, onSquare, random);
                if (!own) Wear(wall, style, arcaded, new Random((int)(seed % 100003) * 31 + edge));
            });
        }
        if (arcade) mesh.At(Detail.Near, () => DrawShops(mesh, ground, outline, style, looksOnto, random));
        else if (style.Lamp)
        {
            var longest = Enumerable.Range(0, outline.Count).Where(i => sides[i] != Side.Blind).OrderByDescending(i => Length(outline, i)).FirstOrDefault(-1);
            // Between two windows, or at the corner of a narrow house.
            if (longest >= 0 && Length(outline, longest) is var width && width > 3f)
                mesh.At(Detail.Near, () => Lantern(Facade.Over(mesh, outline, longest), Bays(width, style) is var bays && bays > 1 ? width / bays * (bays / 2) : 0.3f, style.GroundHeight - 0.65f));
        }
        DrawTop(mesh, outline, style, sides);
    }

    /// <summary>Upright walls all around an outline.</summary>
    public static void Shell(MapMesh mesh, IReadOnlyList<Vector2> outline, float bottom, float top, uint color, bool solid, Func<int, bool>? without = null)
    {
        for (var i = 0; i < outline.Count; i++)
        {
            if (without?.Invoke(i) == true) continue;
            Vector2 a = outline[i], b = outline[(i + 1) % outline.Count];
            mesh.Face(Shapes.Ground(Outline.OutOf(outline, i)), color, solid, Surface.Plain, Shapes.Ground(a, bottom), Shapes.Ground(b, bottom), Shapes.Ground(b, top), Shapes.Ground(a, top));
        }
    }

    public static void Cap(MapMesh mesh, IReadOnlyList<Vector2> outline, float y, uint color, bool up, bool solid = false)
    {
        foreach (var (a, b, c) in Outline.Triangles(outline))
            mesh.Face(up ? Vector3.UnitY : -Vector3.UnitY, color, solid, Surface.Plain, Shapes.Ground(outline[a], y), Shapes.Ground(outline[b], y), Shapes.Ground(outline[c], y));
    }

    /// <summary>A low tiled roof, sloping from the sides that are free.</summary>
    public static void TiledRoof(MapMesh mesh, IReadOnlyList<Vector2> outline, float y, uint tiles, uint underside, Func<int, bool> free, float overhang = 0.45f, float slope = 0.45f)
    {
        var eaves = Outline.Moved(outline, i => free(i) ? overhang : 0f) ?? outline.ToList();
        List<Vector2>? ridge = null;
        var depth = 2.4f;
        for (; depth > 0.2f && ridge == null; depth *= 0.7f)
        {
            var inset = depth;
            ridge = Outline.Moved(outline, i => free(i) ? -inset : 0f);
        }
        ridge ??= outline.ToList();
        const float thick = 0.14f;
        Cap(mesh, eaves, y, underside, false);
        Shell(mesh, eaves, y, y + thick, Paint.Shade(tiles, 0.85f), false);
        var top = y + thick + (depth / 0.7f + overhang) * slope;
        for (var i = 0; i < outline.Count; i++)
        {
            var next = (i + 1) % outline.Count;
            var towards = free(i) ? Vector3.UnitY : Shapes.Ground(Outline.OutOf(outline, i));
            Vector3 a = Shapes.Ground(eaves[i], y + thick), b = Shapes.Ground(eaves[next], y + thick), c = Shapes.Ground(ridge[next], top), d = Shapes.Ground(ridge[i], top);
            mesh.Face(towards, free(i) ? tiles : underside, a, b, c);
            mesh.Face(towards, free(i) ? tiles : underside, a, c, d);
        }
        Cap(mesh, ridge, top, tiles, true);
    }

    private static float Length(IReadOnlyList<Vector2> p, int i) => (p[(i + 1) % p.Count] - p[i]).Length();

    private static int Bays(float width, HouseStyle style) => width < 1.5f ? 0 : Math.Max(1, (int)MathF.Round(width / style.BayWidth));

    private static void DrawArcade(Facade wall, HouseStyle style, Random random)
    {
        var bays = Bays(wall.Width, style);
        var bay = wall.Width / bays;
        var color = style.Base ?? style.Wall;
        var opening = Math.Min(bay - 0.6f, 2.3f);
        var springing = style.GroundHeight - 0.55f - opening / 2f;
        for (var i = 0; i < bays; i++)
        {
            var pillar = i;
            wall.Mesh.At(Detail.Always, () => wall.Archway(Arch.Round, bay * pillar, bay * (pillar + 1), style.GroundHeight, opening, springing, WallThickness, color, Paint.Shade(color, 0.92f)));
            var center = bay * (i + 0.5f);
            if (style.Rusticated) wall.Band(Arch.Round, center, springing, springing, opening, 0.32f, 0.05f, Paint.Shade(color, 0.86f), Paint.Shade(color, 1.05f));
            else wall.Band(Arch.Round, center, springing, springing, opening, 0.14f, 0.04f, Paint.Shade(style.Trim, 1.02f));
            // A beam over each pillar, as in the real arcade.
            wall.Mesh.Box(wall.Frame, bay * i - 0.12f, style.GroundHeight - 0.25f, -PorticoDepth, bay * i + 0.12f, style.GroundHeight, -WallThickness, Paint.Shade(Paint.Beam, 0.75f));
        }
        for (var i = 0; i <= bays; i++)
        {
            var x = Math.Clamp(bay * i, 0.3f, wall.Width - 0.3f);
            if (style.Buttresses) wall.Slab(x - 0.28f, 0f, x + 0.28f, style.GroundHeight + 0.9f, 0.16f, Paint.Stone, true);
            else wall.Slab(x - 0.3f, 0f, x + 0.3f, 0.45f, 0.06f, Paint.Shade(style.Trim, 0.9f));
        }
        if (style.Rusticated) Joints(wall, style, springing);
        wall.Slab(0f, style.GroundHeight - 0.08f, wall.Width, style.GroundHeight + 0.1f, 0.09f, style.Trim);

        var lamp = bay * (bays / 2) + (bays > 1 ? 0f : 0.35f);
        Lantern(wall, lamp, style.GroundHeight - 0.7f);
    }

    /// <summary>What the years leave on a wall: posters between the openings, writings, damp from the ground and from the eaves.</summary>
    private static void Wear(Facade wall, HouseStyle style, bool arcaded, Random random)
    {
        var bays = Bays(wall.Width, style);
        if (bays == 0) return;
        var bay = wall.Width / bays;
        string One(IReadOnlyList<string> from) => from[random.Next(from.Count)];
        // One after the other: the same advert twice on a wall looks like a mistake.
        var poster = random.Next(Ads.Posters.Count);
        for (var i = 0; i <= bays; i++)
        {
            // Between two openings, or at the ends of the wall.
            var room = arcaded ? Math.Max(0.6f, bay - 2.3f) : bay - 1.7f;
            var x = bay * i;
            // At the ends there is only half the space.
            if (i == 0 || i == bays) { room /= 2f; x = i == 0 ? room / 2f : wall.Width - room / 2f; }
            var width = Math.Min(room - 0.08f, 0.62f);
            var what = random.Next(10);
            if (what < 3 && width > 0.42f && !(arcaded && style.Buttresses))
            {
                var y = 0.95f + (float)random.NextDouble() * 0.25f;
                wall.Print(Ads.Posters[(poster += 5) % Ads.Posters.Count], x - width / 2f, y, x + width / 2f, y + width / Ads.PosterShape, 0.03f);
            }
            else if (what == 3 && !arcaded && room > 0.7f)
                wall.Print(One(Ads.Writings), x - room / 2f, 0.7f, x + room / 2f, 0.7f + room / Ads.WritingShape, 0.03f);
            if (random.Next(3) == 0)
            {
                var size = 0.8f + (float)random.NextDouble() * 0.8f;
                float left = Math.Clamp(x - size / 2f, 0f, Math.Max(0f, wall.Width - size)), y = random.Next(2) == 0 ? 0.5f : style.Height - 0.2f - size;
                if (size < wall.Width) wall.Print(One(Ads.Stains), left, y, left + size, y + size, 0.012f);
            }
        }
    }

    private static void Joints(Facade wall, HouseStyle style, float upTo)
    {
        var color = Paint.Shade(style.Base ?? style.Wall, 0.8f);
        for (var y = 0.45f; y < style.GroundHeight - 0.15f; y += 0.42f)
        {
            var bays = Bays(wall.Width, style);
            var bay = wall.Width / bays;
            var pillar = y < upTo ? bay - Math.Min(bay - 0.6f, 2.3f) : 0.5f;
            for (var i = 0; i <= bays; i++)
                wall.Rect(Math.Max(0f, bay * i - pillar / 2f), y, Math.Min(wall.Width, bay * i + pillar / 2f), y + 0.04f, 0.012f, color);
        }
    }

    private static void DrawShops(MapMesh mesh, IReadOnlyList<Vector2> ground, IReadOnlyList<Vector2> outline, HouseStyle style, Func<Vector2, Side> looksOnto, Random random)
    {
        for (var i = 0; i < ground.Count; i++)
        {
            var wall = Facade.Over(mesh, ground, i);
            // Only the walls that stepped back: just outside them is still inside the building.
            var front = (ground[i] + ground[(i + 1) % ground.Count]) / 2f + Outline.OutOf(ground, i) * 0.8f;
            if (!Outline.Contains(outline, front) || wall.Width < 1.5f) continue;
            var bays = Bays(wall.Width, style);
            var bay = wall.Width / bays;
            for (var b = 0; b < bays; b++)
            {
                float center = bay * (b + 0.5f), half = Math.Min(bay / 2f - 0.2f, 0.95f);
                var (name, sign) = Ads.Shops[random.Next(Ads.Shops.Count)];
                wall.Slab(center - half - 0.08f, 0f, center + half + 0.08f, 2.45f, 0.05f, Paint.DarkWood);
                wall.Rect(center - half, 0.45f, center + half, 2.35f, 0.06f, Paint.Glass, Surface.Window);
                mesh.At(Detail.Far, () =>
                {
                    wall.Rect(center - half, 0f, center + half, 2.35f, 0.06f, Paint.Glass, Surface.Window);
                    wall.Rect(center - half, 2.5f, center + half, 2.95f, 0.06f, sign);
                });
                if (b % 2 == 0) wall.Rect(center - 0.03f, 0.05f, center + 0.03f, 2.35f, 0.07f, Paint.DarkWood);
                else wall.Slab(center - half, 0.05f, center - 0.02f, 2.3f, 0.09f, Paint.Wood);
                wall.Slab(center - half - 0.08f, 2.5f, center + half + 0.08f, 2.95f, 0.1f, sign);
                wall.Print(name, center - half - 0.08f, 2.5f, center + half + 0.08f, 2.95f, 0.105f);
            }
        }
    }

    private static void DrawGroundFloor(Facade wall, HouseStyle style, Random random)
    {
        wall.Slab(0f, 0f, wall.Width, 0.5f, 0.05f, Paint.Shade(style.Trim, 0.9f));
        wall.Slab(0f, style.GroundHeight - 0.08f, wall.Width, style.GroundHeight + 0.06f, 0.07f, style.Trim);
        var bays = Bays(wall.Width, style);
        for (var i = 0; i < bays; i++)
        {
            var center = wall.Width * (i + 0.5f) / bays;
            switch (random.Next(3))
            {
                case 0:
                    var door = random.Next(2) == 0 ? Paint.GreenShutter : Paint.Wood;
                    if (wall.Mesh.Rise == 0f) wall.Mesh.Doors.Add(new MapMesh.Door(wall.Frame.At(center, 0f, 0f), wall.Frame.Out));
                    wall.Mesh.At(Detail.Far, () => wall.Rect(center - 0.55f, 0f, center + 0.55f, 2.45f, 0.06f, door));
                    wall.Band(Arch.Round, center, 0f, 2.05f, 1.1f, 0.15f, 0.1f, style.Trim);
                    wall.Fill(Arch.Round, center, 0f, 2.05f, 1.1f, 0.07f, door);
                    wall.Rect(center - 0.015f, 0f, center + 0.015f, 2.5f, 0.075f, Paint.DarkWood);
                    break;
                case 1 when style.Shops:
                    var (name, sign) = Ads.Shops[random.Next(Ads.Shops.Count)];
                    wall.Mesh.At(Detail.Far, () =>
                    {
                        wall.Rect(center - 0.75f, 0f, center + 0.75f, 2.45f, 0.06f, Paint.Glass, Surface.Window);
                        wall.Rect(center - 0.8f, 2.55f, center + 0.8f, 2.95f, 0.06f, sign);
                    });
                    wall.Slab(center - 0.8f, 0f, center + 0.8f, 2.5f, 0.07f, Paint.DarkWood);
                    wall.Rect(center - 0.7f, 0.5f, center + 0.7f, 2.4f, 0.08f, Paint.Glass, Surface.Window);
                    wall.Slab(center - 0.8f, 2.55f, center + 0.8f, 2.95f, 0.1f, sign);
                    wall.Print(name, center - 0.8f, 2.55f, center + 0.8f, 2.95f, 0.105f);
                    break;
                default:
                    Window(wall, style, center, 1.15f, 0.8f, 1.2f, random, false);
                    break;
            }
        }
    }

    private static void DrawUpperFloors(Facade wall, HouseStyle style, bool square, Random random)
    {
        var bays = Bays(wall.Width, style);
        var top = style.UpperFloors;
        for (var floor = 0; floor < top; floor++)
        {
            var y = style.GroundHeight + floor * style.FloorHeight;
            // The last floor under the roof has smaller windows.
            var height = floor == top - 1 && top > 2 && style.Window == Arch.Flat ? 0.85f : 1.35f;
            for (var i = 0; i < bays; i++) Window(wall, style, wall.Width * (i + 0.5f) / bays, y + 0.75f, 0.85f, height, random, true);
            if (floor > 0) wall.Slab(0f, y - 0.05f, wall.Width, y + 0.05f, 0.05f, Paint.Shade(style.Wall, 0.93f));
            if (square && style.Balcony == floor + 1 && bays > 0) Balcony(wall, style, y + 0.55f);
        }
    }

    private static void Window(Facade wall, HouseStyle style, float center, float bottom, float width, float height, Random random, bool shutters)
    {
        var springing = style.Window == Arch.Flat ? bottom + height : bottom + height - Facade.Rise(style.Window, width) * 0.6f;
        // There are thousands of these. A flat frame is one slab with the panes painted in front: no hidden faces.
        var pane = style.Window == Arch.Flat ? 0.055f : 0.02f;
        if (style.Window == Arch.Flat) wall.Slab(center - width / 2f - 0.1f, bottom, center + width / 2f + 0.1f, springing + 0.1f, 0.05f, style.Trim);
        else wall.Band(style.Window, center, bottom, springing, width, 0.1f, 0.05f, style.Trim);
        wall.Slab(center - width / 2f - 0.15f, bottom - 0.1f, center + width / 2f + 0.15f, bottom, 0.12f, style.Trim);
        var closed = shutters && style.Shutter != 0 && random.Next(4) == 0;
        var lit = !closed && random.Next(3) == 0;
        wall.Mesh.At(Detail.Far, () =>
        {
            wall.Rect(center - width / 2f, bottom, center + width / 2f, bottom + height, 0.05f, closed ? style.Shutter : Paint.Glass, lit ? Surface.Window : Surface.Plain);
            if (closed || !shutters || style.Shutter == 0 || style.Window != Arch.Flat) return;
            wall.Rect(center - width * 1.03f, bottom, center - width / 2f, bottom + height, 0.05f, style.Shutter);
            wall.Rect(center + width / 2f, bottom, center + width * 1.03f, bottom + height, 0.05f, style.Shutter);
        });
        if (closed)
        {
            wall.Fill(style.Window, center, bottom, springing, width, pane + 0.005f, style.Shutter);
            for (var y = bottom + 0.12f; style.Fine && y < springing - 0.05f; y += 0.14f) wall.Rect(center - width / 2f + 0.06f, y, center + width / 2f - 0.06f, y + 0.035f, pane + 0.011f, Paint.Shade(style.Shutter, 0.7f));
            wall.Rect(center - 0.02f, bottom, center + 0.02f, springing, pane + 0.015f, Paint.Shade(style.Shutter, 0.6f));
            return;
        }
        wall.Fill(style.Window, center, bottom, springing, width, pane, Paint.Glass, lit ? Surface.Window : Surface.Plain);
        wall.Rect(center - 0.025f, bottom, center + 0.025f, springing, pane + 0.01f, Paint.White);
        wall.Rect(center - width / 2f, bottom + height * 0.6f, center + width / 2f, bottom + height * 0.6f + 0.04f, pane + 0.01f, Paint.White);
        if (!shutters || style.Shutter == 0 || style.Window != Arch.Flat) return;
        foreach (var side in new[] { -1f, 1f })
        {
            float near = center + side * (width / 2f + 0.03f), far = near + side * width * 0.5f;
            float x0 = Math.Min(near, far), x1 = Math.Max(near, far);
            wall.Slab(x0, bottom - 0.02f, x1, bottom + height + 0.02f, 0.09f, style.Shutter);
            for (var y = bottom + 0.1f; style.Fine && y < bottom + height - 0.08f; y += 0.14f) wall.Rect(x0 + 0.05f, y, x1 - 0.05f, y + 0.035f, 0.096f, Paint.Shade(style.Shutter, 0.7f));
        }
    }

    private static void Balcony(Facade wall, HouseStyle style, float y)
    {
        float x0 = wall.Width * 0.12f, x1 = wall.Width * 0.88f;
        wall.Slab(x0, y - 0.14f, x1, y, 0.75f, style.Trim);
        wall.Slab(x0, y + 0.72f, x1, y + 0.82f, 0.75f, style.Trim, from: 0.63f);
        for (var x = x0 + 0.08f; x < x1; x += 0.22f) wall.Slab(x - 0.04f, y, x + 0.04f, y + 0.72f, 0.07f, style.Trim, from: 0.65f);
        for (var x = x0 + 0.3f; x < x1; x += (x1 - x0 - 0.6f) / 2f) wall.Slab(x - 0.1f, y - 0.5f, x + 0.1f, y - 0.14f, 0.45f, style.Trim);
    }

    public static void Lantern(Facade wall, float x, float y)
    {
        wall.Slab(x - 0.03f, y + 0.5f, x + 0.03f, y + 0.56f, 0.6f, Paint.Iron);
        var f = wall.Frame.Moved(x, y, 0.55f);
        wall.Mesh.Turned(f, Paint.LampGlass, 6, false, Surface.Lamp, new Shapes.Ring(0f, 0.09f, 0.09f), new Shapes.Ring(0.34f, 0.17f, 0.17f));
        wall.Mesh.Turned(f, Paint.Iron, 6, false, new Shapes.Ring(0.34f, 0.21f, 0.21f), new Shapes.Ring(0.5f, 0.04f, 0.04f));
        wall.Mesh.Turned(f, Paint.Iron, 6, false, new Shapes.Ring(-0.05f, 0.05f, 0.05f), new Shapes.Ring(0f, 0.11f, 0.11f));
        wall.Mesh.Light(f.At(0f, 0.1f, 0.3f));
    }

    private static void DrawTop(MapMesh mesh, IReadOnlyList<Vector2> outline, HouseStyle style, Side[] sides)
    {
        if (style.Crown == Crown.Eaves)
        {
            for (var i = 0; i < outline.Count; i++)
                if (style.Fine && sides[i] is not Side.Blind && Facade.Over(mesh, outline, i) is var eaves) mesh.At(Detail.Near, () => eaves.Brackets(style.Height - 0.14f, 0.14f, 0.35f, 0.5f, Paint.Shade(Paint.Beam, 0.9f)));
            TiledRoof(mesh, outline, style.Height, style.Roof, Paint.Shade(style.Wall, 0.8f), i => sides[i] != Side.Blind);
            return;
        }
        Cap(mesh, outline, style.Height, style.Roof, true);
        for (var i = 0; i < outline.Count; i++)
        {
            // Against a taller or equal neighbour the teeth would run across the roofs.
            if (sides[i] == Side.Blind) continue;
            var wall = Facade.Over(mesh, outline, i);
            wall.Slab(0f, style.Height - 0.55f, wall.Width, style.Height - 0.43f, 0.1f, style.Trim);
            mesh.At(Detail.Near, () => wall.Brackets(style.Height - 0.43f, 0.3f, 0.12f, 0.35f, Paint.Shade(style.Wall, 0.8f)));
            wall.Slab(0f, style.Height - 0.13f, wall.Width, style.Height + 0.35f, 0.16f, style.Wall);
            mesh.Box(wall.Frame, 0f, style.Height, -0.3f, wall.Width, style.Height + 0.35f, 0f, style.Wall);
            wall.Battlements(style.Height + 0.35f, 0.6f, 0.3f, style.Wall);
        }
    }
}
