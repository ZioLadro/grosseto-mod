using System.Numerics;
using static GrossetoMod.Core.Map.Shapes;

namespace GrossetoMod.Core.Map;

/// <summary>
/// San Lorenzo: white and rose bands, a tiled aisle, the plain clerestory with the sundial,
/// the rough stone transept and the brick bell tower.
/// </summary>
public static class Cathedral
{
    public const long OsmId = 184749108, TowerOsmId = 184749107;

    // Real metres along the nave (from the front) and across it (from the south side).
    private const float Front = 0f, Transept = 28.5f, Choir = 38.6f, Back = 51.5f, Width = 22.3f, AisleWidth = 5.5f;

    /// <param name="corner">South-west corner of the front.</param>
    /// <param name="along">Direction of the nave.</param>
    public static void Build(MapMesh mesh, Vector2 corner, Vector2 along, float scale)
    {
        along = Vector2.Normalize(along);
        var across = new Vector2(-along.Y, along.X);
        Vector2 P(float u, float v) => corner + (along * u + across * v) * scale;
        List<Vector2> Block(float u0, float v0, float u1, float v1) => new() { P(u0, v0), P(u1, v0), P(u1, v1), P(u0, v1) };

        const float aisle = 6f, leanTo = 7.1f, nave = 10.8f, transept = 6.5f;
        var south = Block(Front, 0f, Transept, AisleWidth);
        var north = Block(Front, Width - AisleWidth, Transept, Width);
        var middle = Block(Front + 1.2f, AisleWidth, Choir, Width - AisleWidth);
        Banded(mesh, south, 0f, aisle);
        Banded(mesh, north, 0f, aisle);
        TownHouse.Shell(mesh, middle, 0f, nave, Paint.White, true);
        LeanTo(mesh, south, 0, aisle, leanTo);
        LeanTo(mesh, north, 2, aisle, leanTo);
        Gable(mesh, middle, nave, 1.5f);

        var arm = Block(Transept, -4.8f, Choir, AisleWidth);
        TownHouse.Shell(mesh, arm, 0f, transept, Paint.WarmStone, true);
        Rubble(Facade.Over(mesh, arm, 0), transept);
        Rubble(Facade.Over(mesh, arm, 3), transept);
        TownHouse.TiledRoof(mesh, arm, transept, Paint.Tiles, Paint.WarmStone, i => i != 2, 0.3f, 0.35f);
        var upperArm = Block(Transept + 0.4f, -1f, Choir - 0.4f, AisleWidth);
        TownHouse.Shell(mesh, upperArm, transept, nave + 0.5f, Paint.White, false);
        TownHouse.TiledRoof(mesh, upperArm, nave + 0.5f, Paint.Tiles, Paint.Stone, i => i != 2, 0.3f, 0.3f);
        ArchedWindow(Facade.Over(mesh, upperArm, 0), (Choir - Transept - 0.8f) * scale / 2f, 8.2f, 1.5f, 0.8f);
        var farArm = Block(Transept, Width - AisleWidth, Choir, Width - 2.3f);
        TownHouse.Shell(mesh, farArm, 0f, transept, Paint.WarmStone, true);
        TownHouse.TiledRoof(mesh, farArm, transept, Paint.Tiles, Paint.Stone, i => i != 0, 0.3f, 0.35f);
        var choir = Block(Choir, 4.3f, Back, 15.2f);
        TownHouse.Shell(mesh, choir, 0f, nave - 1.2f, Paint.White, true);
        TownHouse.TiledRoof(mesh, choir, nave - 1.2f, Paint.Tiles, Paint.Stone, i => i != 3, 0.3f, 0.4f);
        ArchedWindow(Facade.Over(mesh, choir, 0), 2f, 6.6f, 1.6f, 0.8f);

        SouthSide(Facade.Over(mesh, south, 0), aisle);
        Clerestory(Facade.Over(mesh, middle, 0), scale, nave);
        FrontSide(mesh, P, scale, aisle, nave);
        foreach (var (u, v) in new[] { (0.9f, 0.9f), (0.9f, Width - 0.9f) }) Turret(mesh, Ground(P(u, v), aisle), 1.1f);
    }

    public static void Tower(MapMesh mesh, IReadOnlyList<Vector2> outline)
    {
        const float top = 17.5f;
        TownHouse.Shell(mesh, outline, 0f, top, Paint.Brick, true);
        for (var i = 0; i < outline.Count; i++)
        {
            var wall = Facade.Over(mesh, outline, i);
            if (wall.Width < 1f) continue;
            for (var y = 3.5f; y < top; y += 3.5f) wall.Slab(-0.08f, y - 0.1f, wall.Width + 0.08f, y + 0.1f, 0.08f, Paint.Stone);
            // More openings on every floor, as the real tower has.
            for (var floor = 1; floor <= 4; floor++) Lancets(wall, wall.Width / 2f, floor * 3.5f + 0.7f, floor == 4 ? 4 : floor, 0.42f, 1.5f);
            wall.Brackets(top - 0.35f, 0.3f, 0.12f, 0.4f, Paint.Stone);
        }
        TownHouse.Cap(mesh, outline, top, Paint.DarkBrick, true);
        var center = Outline.Center(outline);
        var radius = outline.Average(p => (p - center).Length());
        var f = Frame.Standing(Ground(center, top));
        mesh.Turned(f, Paint.Brick, 8, false, new Ring(0f, radius * 0.72f, radius * 0.72f), new Ring(0.9f, radius * 0.72f, radius * 0.72f), new Ring(4.3f, 0.05f, 0.05f));
        mesh.Rod(f.At(0f, 4.2f), f.At(0f, 5.3f), 0.03f, Paint.Iron);
        foreach (var corner in outline)
        {
            var at = Vector2.Lerp(corner, center, 0.16f);
            mesh.Turned(Frame.Standing(Ground(at, top)), Paint.Brick, 4, false, new Ring(0f, 0.32f, 0.32f), new Ring(0.9f, 0.32f, 0.32f), new Ring(1.9f, 0.02f, 0.02f));
        }
    }

    /// <summary>Pointed openings side by side, with white columns.</summary>
    public static void Lancets(Facade wall, float center, float bottom, int count, float width, float height)
    {
        var step = width + 0.1f;
        var first = center - step * (count - 1) / 2f;
        for (var i = 0; i < count; i++)
        {
            var x = first + step * i;
            wall.Band(Arch.Pointed, x, bottom, bottom + height - 0.35f, width, 0.07f, 0.09f, Paint.Marble);
            wall.Fill(Arch.Pointed, x, bottom, bottom + height - 0.35f, width, 0.03f, Paint.Glass, i % 2 == 0 ? Surface.Window : Surface.Plain);
        }
        wall.Slab(first - step * 0.6f, bottom - 0.12f, first + step * (count - 0.4f), bottom, 0.14f, Paint.Marble);
    }

    private static void Banded(MapMesh mesh, List<Vector2> outline, float bottom, float top)
    {
        const float white = 0.52f, rose = 0.24f;
        for (var y = bottom; y < top - 0.01f;)
        {
            var next = Math.Min(top, y + white);
            TownHouse.Shell(mesh, outline, y, next, Paint.Marble, false);
            if (next < top) TownHouse.Shell(mesh, outline, next, Math.Min(top, next + rose), Paint.RoseMarble, false);
            y = next + rose;
        }
        var solid = new MapMesh();
        TownHouse.Shell(solid, outline, bottom, top, 0, true);
        mesh.Solid.AddRange(solid.Solid);
    }

    private static void LeanTo(MapMesh mesh, List<Vector2> aisle, int outer, float low, float high)
    {
        // One slope, from the outer wall up to the nave.
        int a = outer, b = (outer + 1) % 4, c = (outer + 2) % 4, d = (outer + 3) % 4;
        var out_ = Outline.OutOf(aisle, outer) * 0.35f;
        Vector3 low0 = Ground(aisle[a] + out_, low), low1 = Ground(aisle[b] + out_, low), high1 = Ground(aisle[c], high), high0 = Ground(aisle[d], high);
        mesh.Face(Vector3.UnitY, Paint.Tiles, low0, low1, high1, high0);
        mesh.Face(-Vector3.UnitY, Paint.Stone, low0, low1, high1, high0);
        mesh.Face(Ground(aisle[a] - aisle[b]), Paint.Marble, Ground(aisle[a], low), Ground(aisle[d], low), high0);
        mesh.Face(Ground(aisle[b] - aisle[a]), Paint.Marble, Ground(aisle[b], low), Ground(aisle[c], low), high1);
        var rows = (int)((low1 - low0).Length() / 0.5f);
        var along = Vector3.Normalize(low1 - low0) * 0.09f;
        for (var i = 1; i < rows; i++)
        {
            var t = i / (float)rows;
            Vector3 p = Vector3.Lerp(low0, low1, t) + Vector3.UnitY * 0.03f, q = Vector3.Lerp(high0, high1, t) + Vector3.UnitY * 0.03f;
            mesh.Face(Vector3.UnitY, Paint.Shade(Paint.Tiles, i % 2 == 0 ? 0.88f : 1.08f), p - along, p + along, q + along, q - along);
        }
    }

    private static void Gable(MapMesh mesh, List<Vector2> block, float y, float rise)
    {
        Vector2 west = (block[0] + block[3]) / 2f, east = (block[1] + block[2]) / 2f;
        foreach (var (a, b, side) in new[] { (0, 1, 0), (3, 2, 2) })
        {
            var out_ = Outline.OutOf(block, side) * 0.4f;
            mesh.Face(Vector3.UnitY, Paint.Tiles, Ground(block[a] + out_, y), Ground(block[b] + out_, y), Ground(east, y + rise), Ground(west, y + rise));
            mesh.Face(-Vector3.UnitY, Paint.Stone, Ground(block[a] + out_, y - 0.02f), Ground(block[b] + out_, y - 0.02f), Ground(east, y + rise - 0.02f), Ground(west, y + rise - 0.02f));
        }
        mesh.Face(Ground(block[0] - block[1]), Paint.Marble, Ground(block[0], y), Ground(block[3], y), Ground(west, y + rise));
        mesh.Face(Ground(block[1] - block[0]), Paint.White, Ground(block[1], y), Ground(block[2], y), Ground(east, y + rise));
    }

    /// <summary>The bare stone wall: a scatter of blocks of different shades.</summary>
    private static void Rubble(Facade wall, float height)
    {
        var random = new Random(7);
        for (var y = 0.05f; y < height - 0.3f; y += 0.36f)
            for (var x = 0.05f + (float)random.NextDouble() * 0.5f; x < wall.Width - 0.5f; x += 0.75f + (float)random.NextDouble() * 0.6f)
                wall.Slab(x, y, Math.Min(wall.Width - 0.05f, x + 0.5f + (float)random.NextDouble() * 0.25f), y + 0.3f, 0.02f + (float)random.NextDouble() * 0.05f, Paint.Shade(Paint.WarmStone, 0.84f + (float)random.NextDouble() * 0.24f));
    }

    private static void ArchedWindow(Facade wall, float x, float bottom, float height, float width)
    {
        wall.Band(Arch.Round, x, bottom, bottom + height - width / 2f, width, 0.1f, 0.05f, Paint.Stone);
        wall.Fill(Arch.Round, x, bottom, bottom + height - width / 2f, width, 0.03f, Paint.Glass, Surface.Window);
    }

    private static void SouthSide(Facade wall, float height)
    {
        var w = wall.Width;
        foreach (var x in new[] { 0f, w * 0.31f, w * 0.545f, w * 0.83f, w }) wall.Slab(Math.Max(0f, x - 0.22f), 0f, Math.Min(w, x + 0.22f), height - 0.1f, 0.12f, Paint.Shade(Paint.Marble, 0.96f));
        wall.Slab(0f, 0f, w, 0.35f, 0.2f, Paint.Stone);
        wall.Brackets(height - 0.4f, 0.28f, 0.12f, 0.4f, Paint.RoseMarble);
        wall.Slab(0f, height - 0.12f, w, height, 0.2f, Paint.Marble);
        foreach (var x in new[] { w * 0.16f, w * 0.43f })
        {
            Lancets(wall, x, 2.1f, 2, 0.4f, 2f);
            wall.Band(Arch.Pointed, x, 2f, 3.85f, 1.05f, 0.14f, 0.14f, Paint.Marble);
            Spike(wall, x, 4.75f, 1.5f, 0.8f);
        }
        foreach (var x in new[] { w * 0.31f, w * 0.83f }) TownHouse.Lantern(wall, x, 2.8f);
        // The portal, with its steps and its gable.
        var door = w * 0.69f;
        for (var step = 0; step < 3; step++) wall.Slab(door - 1.9f + step * 0.25f, step * 0.14f, door + 1.9f - step * 0.25f, (step + 1) * 0.14f, 1.3f - step * 0.35f, Paint.Shade(Paint.Stone, 1f + step * 0.05f), true);
        for (var ring = 3; ring >= 0; ring--) wall.Band(Arch.Round, door, 0.42f, 2.95f, 1.5f + ring * 0.3f, 0.15f, 0.34f - (3 - ring) * 0.07f, ring % 2 == 0 ? Paint.Marble : Paint.RoseMarble);
        wall.Rect(door - 0.75f, 0.42f, door + 0.75f, 2.85f, 0.04f, Paint.Wood);
        foreach (var y in new[] { 0.6f, 1.35f, 2.1f })
        foreach (var x in new[] { door - 0.65f, door + 0.08f })
            wall.Slab(x, y, x + 0.57f, y + 0.62f, 0.07f, Paint.Shade(Paint.Wood, 0.8f));
        wall.Fill(Arch.Round, door, 2.95f, 2.95f, 1.5f, 0.06f, Paint.WarmStone);
        wall.Slab(door - 0.8f, 2.82f, door + 0.8f, 2.97f, 0.12f, Paint.Marble);
        wall.Slab(door - 0.12f, 2.97f, door + 0.12f, 3.5f, 0.14f, Paint.Marble);
        foreach (var side in new[] { -1f, 1f })
        {
            wall.Slab(door + side * 0.38f - 0.09f, 2.97f, door + side * 0.38f + 0.09f, 3.32f, 0.13f, Paint.Marble);
            wall.Slab(door + side * 1.75f - 0.14f, 3.1f, door + side * 1.75f + 0.14f, 4.6f, 0.4f, Paint.Marble);
        }
        Spike(wall, door, 4.4f, 3.6f, 1.25f);
    }

    /// <summary>A pointed gable drawn with two sloping bars.</summary>
    private static void Spike(Facade wall, float center, float bottom, float width, float rise)
    {
        var f = wall.Frame;
        foreach (var side in new[] { -1f, 1f })
        {
            Vector2 a = new(center + side * width / 2f, bottom), b = new(center, bottom + rise), up = new(0f, 0.16f);
            wall.Mesh.Face(f.Out, Paint.Marble, f.At(a.X, a.Y, 0.3f), f.At(b.X, b.Y, 0.3f), f.At(b.X, b.Y + up.Y, 0.3f), f.At(a.X, a.Y + up.Y, 0.3f));
            wall.Mesh.Face(Vector3.UnitY, Paint.RoseMarble, f.At(a.X, a.Y + up.Y, 0f), f.At(b.X, b.Y + up.Y, 0f), f.At(b.X, b.Y + up.Y, 0.3f), f.At(a.X, a.Y + up.Y, 0.3f));
            wall.Mesh.Face(-Vector3.UnitY, Paint.Stone, f.At(a.X, a.Y, 0f), f.At(b.X, b.Y, 0f), f.At(b.X, b.Y, 0.3f), f.At(a.X, a.Y, 0.3f));
        }
        wall.Slab(center - 0.07f, bottom + rise, center + 0.07f, bottom + rise + 0.35f, 0.25f, Paint.Marble, from: 0.1f);
    }

    private static void Clerestory(Facade wall, float scale, float height)
    {
        foreach (var x in new[] { 3f, 9.8f, 16.4f, 23f }) ArchedWindow(wall, x * scale, 8f, 1.5f, 0.65f);
        // The sundial.
        float x0 = 10.7f * scale, x1 = 15.5f * scale, y0 = 7.45f, y1 = height - 0.35f;
        wall.Slab(x0, y0, x1, y1, 0.04f, Paint.RoseMarble);
        wall.Rect(x0 + 0.1f, y0 + 0.1f, x1 - 0.1f, y1 - 0.1f, 0.05f, 0xE4CFA0);
        var pin = new Vector2((x0 + x1) / 2f, y1 - 0.75f);
        for (var i = 0; i <= 8; i++)
        {
            var angle = (-70f + i * 17.5f) * MathF.PI / 180f;
            var tip = pin + new Vector2(MathF.Sin(angle), -MathF.Cos(angle)) * 1.75f;
            tip = new Vector2(Math.Clamp(tip.X, x0 + 0.25f, x1 - 0.25f), Math.Max(tip.Y, y0 + 0.25f));
            var side = Vector2.Normalize(new Vector2(-(tip - pin).Y, (tip - pin).X)) * 0.018f;
            Vector3 At(Vector2 p) => wall.Frame.At(p.X, p.Y, 0.06f);
            wall.Mesh.Face(wall.Frame.Out, 0x8A5A3C, At(pin - side), At(pin + side), At(tip + side), At(tip - side));
        }
        wall.Mesh.Rod(wall.Frame.At(pin.X, pin.Y, 0.05f), wall.Frame.At(pin.X, pin.Y - 0.35f, 0.6f), 0.025f, Paint.Iron);
        wall.Slab(0f, height - 0.2f, wall.Width, height - 0.05f, 0.1f, Paint.Stone);
    }

    private static void FrontSide(MapMesh mesh, Func<float, float, Vector2> at, float scale, float aisle, float nave)
    {
        // A slab that stands in front of nave and aisles.
        List<Vector2> middle = new() { at(-0.6f, 5.2f), at(1.4f, 5.2f), at(1.4f, Width - 5.2f), at(-0.6f, Width - 5.2f) };
        Banded(mesh, middle, 0f, nave + 0.7f);
        Gable(mesh, middle, nave + 0.7f, 1.5f);
        var wall = Facade.Over(mesh, middle, 3);
        var w = wall.Width;
        wall.Slab(0f, 4.55f, w, 4.75f, 0.15f, Paint.Stone);
        wall.Slab(0f, nave + 0.5f, w, nave + 0.7f, 0.2f, Paint.Stone);
        for (var i = 0; i < 6; i++) wall.Fill(Arch.Pointed, w * (i + 0.5f) / 6f, 5f, 5.9f, w / 6f - 0.25f, 0.03f, Paint.Glass, Surface.Window);
        wall.Slab(0f, 6.5f, w, 6.65f, 0.15f, Paint.Stone);

        // Rose window.
        var rose = wall.Frame.At(w / 2f, 8.9f);
        for (var i = 0; i < 24; i++)
        {
            Vector3 Spoke(int k, float r, float z) => rose + (wall.Frame.Right * MathF.Cos(k * MathF.PI / 12f) + wall.Frame.Up * MathF.Sin(k * MathF.PI / 12f)) * r + wall.Frame.Out * z;
            mesh.Face(wall.Frame.Out, Paint.Marble, Spoke(i, 1.15f, 0.12f), Spoke(i + 1, 1.15f, 0.12f), Spoke(i + 1, 1.75f, 0.12f), Spoke(i, 1.75f, 0.12f));
            mesh.Face(wall.Frame.Out, Paint.RoseMarble, Spoke(i, 1.35f, 0.14f), Spoke(i + 1, 1.35f, 0.14f), Spoke(i + 1, 1.52f, 0.14f), Spoke(i, 1.52f, 0.14f));
            mesh.Face(wall.Frame.Out, Paint.Glass, false, Surface.Window, rose + wall.Frame.Out * 0.05f, Spoke(i, 1.15f, 0.05f), Spoke(i + 1, 1.15f, 0.05f));
            if (i % 2 == 0) mesh.Rod(rose + wall.Frame.Out * 0.09f, Spoke(i, 1.15f, 0.09f), 0.035f, Paint.Marble, 4);
        }

        foreach (var x in new[] { 0.35f, w - 0.35f }) TownHouse.Lantern(wall, x, 3f);
        Portal(wall, w / 2f, 1.9f, 3.1f);
        foreach (var (v0, v1) in new[] { (0f, 5.2f), (Width - 5.2f, Width) })
        {
            List<Vector2> side = new() { at(0f, v0), at(1f, v0), at(1f, v1), at(0f, v1) };
            var low = Facade.Over(mesh, side, 3);
            Portal(low, low.Width / 2f, 1.1f, 2.7f);
            low.Slab(0f, 4.55f, low.Width, 4.75f, 0.12f, Paint.Stone);
            for (var i = 0; i < 4; i++) low.Fill(Arch.Pointed, low.Width * (i + 0.5f) / 4f, 4.95f, 5.5f, low.Width / 4f - 0.2f, 0.03f, Paint.Glass);
            low.Slab(0f, aisle - 0.05f, low.Width, aisle + 0.12f, 0.15f, Paint.Marble);
        }

        // The steps run all along the front.
        for (var step = 0; step < 3; step++)
        {
            var reach = 0.6f + (4.2f - step * 1.1f);
            var f = new Frame(Ground(at(-reach, Width + 0.8f)), Ground(Vector2.Normalize(at(0f, 0f) - at(0f, 1f))), Vector3.UnitY, Ground(Vector2.Normalize(at(0f, 0f) - at(1f, 0f))));
            mesh.Box(f, 0f, step * 0.14f, -(reach + 0.4f) * scale, (Width + 1.6f) * scale, (step + 1) * 0.14f, 0f, Paint.Shade(Paint.Stone, 0.98f + step * 0.05f), true);
        }
    }

    private static void Portal(Facade wall, float center, float width, float springing)
    {
        for (var ring = 2; ring >= 0; ring--) wall.Band(Arch.Round, center, 0.42f, springing, width + ring * 0.26f, 0.13f, 0.1f + ring * 0.07f, ring % 2 == 0 ? Paint.Marble : Paint.RoseMarble, ring % 2 == 0 ? Paint.RoseMarble : Paint.Marble);
        wall.Rect(center - width / 2f, 0.42f, center + width / 2f, springing - 0.2f, 0.04f, Paint.Wood);
        wall.Rect(center - 0.02f, 0.42f, center + 0.02f, springing - 0.2f, 0.05f, Paint.DarkWood);
        wall.Slab(center - width / 2f, springing - 0.2f, center + width / 2f, springing, 0.1f, Paint.Marble);
        wall.Fill(Arch.Round, center, springing, springing, width, 0.05f, Paint.RoseMarble);
    }

    private static void Turret(MapMesh mesh, Vector3 at, float size)
    {
        var f = Frame.Standing(at);
        mesh.Turned(f, Paint.Marble, 8, false, new Ring(0f, 0.75f * size, 0.75f * size), new Ring(0.5f, 0.75f * size, 0.75f * size));
        mesh.Turned(f, Paint.RoseMarble, 8, false, new Ring(0.5f, 0.55f * size, 0.55f * size), new Ring(1.5f, 0.55f * size, 0.55f * size));
        mesh.Turned(f, Paint.Marble, 8, false, new Ring(1.5f, 0.7f * size, 0.7f * size), new Ring(1.65f, 0.7f * size, 0.7f * size), new Ring(2.1f, 0.4f * size, 0.4f * size), new Ring(2.5f, 0.12f, 0.12f), new Ring(3f, 0.02f, 0.02f));
    }
}
