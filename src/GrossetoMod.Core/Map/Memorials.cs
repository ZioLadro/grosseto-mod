using System.Numerics;
using static GrossetoMod.Core.Map.Shapes;

namespace GrossetoMod.Core.Map;

/// <summary>Wells, statues and busts.</summary>
public static class Memorials
{
    /// <summary>Two columns carry a beam with three stone balls: the wells of the Bufala and of the Spedale.</summary>
    /// <param name="sides">Six for a hexagonal base, many for a round one.</param>
    public static void ColumnWell(MapMesh mesh, Frame f, int sides)
    {
        uint stone = Paint.Shade(Paint.WarmStone, 0.95f), dark = Paint.Stone;
        mesh.Turned(f, dark, sides, true, new Ring(0f, 2.1f, 2.1f), new Ring(0.17f, 2.1f, 2.1f));
        mesh.Turned(f, stone, sides, true, new Ring(0.17f, 1.7f, 1.7f), new Ring(0.34f, 1.7f, 1.7f));
        mesh.Turned(f, stone, sides, true, new Ring(0.34f, 0.8f, 0.8f), new Ring(1.12f, 0.76f, 0.76f));
        mesh.Turned(f, dark, sides, false, new Ring(1.12f, 0.88f, 0.88f), new Ring(1.24f, 0.88f, 0.88f));
        mesh.Turned(f, Paint.DarkWood, sides, false, new Ring(1.2f, 0.64f, 0.64f), new Ring(1.25f, 0.64f, 0.64f));
        mesh.Box(f, -0.2f, 0.55f, 0.6f, 0.2f, 1.02f, 0.84f, Paint.Marble);
        foreach (var x in new[] { -1.2f, 1.2f })
        {
            mesh.Box(f, x - 0.24f, 0.34f, -0.24f, x + 0.24f, 0.72f, 0.24f, dark, true);
            mesh.Turned(f.Moved(x, 0f), stone, 9, true, new Ring(0.72f, 0.18f, 0.18f), new Ring(3.1f, 0.14f, 0.14f), new Ring(3.32f, 0.24f, 0.24f));
            Ball(mesh, f.Moved(x, 3.86f), 0.17f, dark);
        }
        mesh.Box(f, -1.5f, 3.32f, -0.2f, 1.5f, 3.6f, 0.2f, stone);
        mesh.Box(f, -1.6f, 3.6f, -0.28f, 1.6f, 3.72f, 0.28f, dark);
        mesh.Box(f, -0.45f, 3.72f, -0.17f, 0.45f, 3.95f, 0.17f, stone);
        Ball(mesh, f.Moved(0f, 4.05f), 0.29f, dark);
        mesh.Rod(f.At(0f, 3.34f), f.At(0f, 2.05f), 0.018f, Paint.Iron, 4);
        mesh.Turned(f.Moved(0f, 1.8f), Paint.Iron, 7, false, new Ring(0f, 0.12f, 0.12f), new Ring(0.26f, 0.16f, 0.16f));
    }

    /// <summary>The eight-sided well of the fortress, closed by a grate.</summary>
    public static void FortressWell(MapMesh mesh, Frame f)
    {
        mesh.Turned(f, Paint.Stone, 8, true, new Ring(0f, 1.75f, 1.75f), new Ring(0.16f, 1.7f, 1.7f));
        mesh.Turned(f, Paint.WarmStone, 8, true, new Ring(0.16f, 1.12f, 1.12f), new Ring(1f, 1.05f, 1.05f));
        mesh.Turned(f, Paint.Shade(Paint.WarmStone, 1.08f), 8, false, new Ring(1f, 1.2f, 1.2f), new Ring(1.13f, 1.2f, 1.2f));
        mesh.Turned(f, Paint.DarkWood, 8, false, new Ring(1.1f, 0.88f, 0.88f), new Ring(1.14f, 0.88f, 0.88f));
        foreach (var x in new[] { -0.45f, 0f, 0.45f })
        {
            mesh.Rod(f.At(x, 1.17f, -0.78f), f.At(x, 1.17f, 0.78f), 0.025f, Paint.Iron, 4);
            mesh.Rod(f.At(-0.78f, 1.17f, x), f.At(0.78f, 1.17f, x), 0.025f, Paint.Iron, 4);
        }
        mesh.Box(f, -0.2f, 0.4f, 0.9f, 0.2f, 0.88f, 1.1f, Paint.Marble);
    }

    /// <summary>A bust on a tall white pedestal, on three steps.</summary>
    public static void Bust(MapMesh mesh, Frame f, uint color, bool beard)
    {
        for (var i = 0; i < 3; i++) Block(mesh, f, 1.25f - i * 0.28f, i * 0.17f, (i + 1) * 0.17f, i % 2 == 0 ? Paint.Stone : Paint.Shade(Paint.Stone, 1.08f));
        Block(mesh, f, 0.52f, 0.51f, 0.75f, Paint.Shade(Paint.Marble, 0.87f));
        Block(mesh, f, 0.4f, 0.75f, 2.35f, Paint.Marble);
        Block(mesh, f, 0.5f, 2.35f, 2.52f, Paint.Shade(Paint.Marble, 0.92f));
        for (var line = 0; line < 4; line++) mesh.Box(f, -0.24f + line % 2 * 0.06f, 2f - line * 0.16f, 0.4f, 0.24f - line % 2 * 0.06f, 2.03f - line * 0.16f, 0.406f, Paint.DarkStone);
        var b = Larger(f.Moved(0f, 2.52f), 1.35f);
        mesh.Turned(b, color, 9, false, new Ring(0f, 0.13f, 0.12f), new Ring(0.1f, 0.14f, 0.12f), new Ring(0.22f, 0.3f, 0.18f), new Ring(0.42f, 0.34f, 0.19f), new Ring(0.52f, 0.2f, 0.14f), new Ring(0.6f, 0.09f, 0.09f), new Ring(0.68f, 0.09f, 0.09f));
        var head = b.Moved(0f, 0.65f, 0.02f);
        Figure.Head(mesh, head, 0.16f, color);
        mesh.Turned(head, Paint.Shade(color, 0.88f), 8, false, new Ring(0.17f, 0.15f, 0.12f, 0f, -0.07f), new Ring(0.3f, 0.175f, 0.17f, 0f, -0.04f), new Ring(0.4f, 0.1f, 0.12f, 0f, -0.02f));
        if (beard) mesh.Turned(head.Moved(0f, 0f, 0.1f), Paint.Shade(color, 0.88f), 6, false, new Ring(-0.12f, 0.04f, 0.04f), new Ring(0.02f, 0.11f, 0.08f), new Ring(0.13f, 0.12f, 0.07f));
        // Lapels.
        foreach (var side in new[] { -1f, 1f }) mesh.Rod(b.At(side * 0.02f, 0.24f, 0.19f), b.At(side * 0.12f, 0.53f, 0.13f), 0.03f, Paint.Shade(color, 0.88f), 4);
    }

    /// <summary>Andrea da Grosseto, who wrote in Italian before the others: seated, reading, in a hooded gown.</summary>
    public static void Andrea(MapMesh mesh, Frame f)
    {
        uint bronze = Paint.Bronze, dark = Paint.Shade(Paint.Bronze, 0.82f);
        Block(mesh, f, 1f, 0f, 0.18f, Paint.Stone);
        Block(mesh, f, 0.75f, 0.18f, 1f, Paint.WarmStone);
        for (var line = 0; line < 3; line++) mesh.Box(f, -0.45f, 0.78f - line * 0.16f, 0.75f, 0.45f, 0.82f - line * 0.16f, 0.756f, Paint.DarkStone);
        var s = Larger(f.Moved(0f, 1f, -0.12f), 1.2f);
        mesh.Box(s, -0.32f, 0f, -0.35f, 0.32f, 0.5f, 0.1f, dark);
        // The gown falls from the knees to the feet.
        foreach (var side in new[] { -1f, 1f })
        {
            Figure.Limb(mesh, s, new(side * 0.13f, 0.6f, 0f), new(side * 0.17f, 0.62f, 0.45f), new(side * 0.17f, 0.1f, 0.5f), 0.14f, bronze);
            mesh.Box(s, side * 0.17f - 0.07f, 0f, 0.42f, side * 0.17f + 0.07f, 0.09f, 0.7f, dark);
        }
        mesh.Box(s, -0.2f, 0.12f, 0.3f, 0.2f, 0.6f, 0.52f, bronze);
        mesh.Turned(s, bronze, 9, false, new Ring(0.45f, 0.3f, 0.28f), new Ring(0.7f, 0.25f, 0.2f), new Ring(1.1f, 0.29f, 0.19f, 0f, 0.03f), new Ring(1.25f, 0.2f, 0.15f, 0f, 0.05f), new Ring(1.32f, 0.08f, 0.08f, 0f, 0.07f));
        mesh.Turned(s, dark, 9, false, new Ring(0.72f, 0.265f, 0.215f), new Ring(0.77f, 0.265f, 0.215f));
        mesh.Turned(s, dark, 8, false, new Ring(1.12f, 0.2f, 0.12f, 0f, -0.13f), new Ring(1.3f, 0.19f, 0.13f, 0f, -0.08f), new Ring(1.38f, 0.1f, 0.06f, 0f, -0.07f));
        Figure.Head(mesh, s.Moved(0f, 1.32f, 0.09f), 0.13f, bronze);
        foreach (var side in new[] { -1f, 1f }) Figure.Limb(mesh, s, new(side * 0.27f, 1.12f, 0.03f), new(side * 0.33f, 0.8f, 0.16f), new(side * 0.12f, 0.88f, 0.42f), 0.075f, bronze);
        Vector3 a = s.At(-0.2f, 0.82f, 0.38f), b = s.At(0.2f, 0.82f, 0.38f), c = s.At(0.2f, 1.02f, 0.54f), d = s.At(-0.2f, 1.02f, 0.54f);
        mesh.Face(s.Up, Paint.Stone, a, b, c, d);
        mesh.Face(-s.Up, dark, a, b, c, d);
    }

    /// <summary>Saint Francis in his habit, hands on his chest.</summary>
    public static void Francis(MapMesh mesh, Frame f)
    {
        uint stone = Paint.Shade(Paint.Stone, 1.08f), dark = Paint.Shade(Paint.Stone, 0.92f);
        Block(mesh, f, 0.75f, 0f, 0.2f, Paint.DarkStone);
        Block(mesh, f, 0.5f, 0.2f, 1.3f, Paint.WarmStone);
        var s = Larger(f.Moved(0f, 1.3f), 1.1f);
        mesh.Turned(s, stone, 9, false, new Ring(0f, 0.34f, 0.3f), new Ring(0.6f, 0.27f, 0.23f), new Ring(1.05f, 0.24f, 0.18f), new Ring(1.45f, 0.29f, 0.19f), new Ring(1.6f, 0.2f, 0.15f), new Ring(1.68f, 0.08f, 0.08f));
        mesh.Turned(s, dark, 9, false, new Ring(1f, 0.255f, 0.195f), new Ring(1.05f, 0.255f, 0.195f));
        mesh.Rod(s.At(0.1f, 1.02f, 0.19f), s.At(0.12f, 0.35f, 0.27f), 0.02f, dark, 4);
        mesh.Turned(s, dark, 8, false, new Ring(1.42f, 0.2f, 0.12f, 0f, -0.13f), new Ring(1.65f, 0.18f, 0.12f, 0f, -0.08f), new Ring(1.72f, 0.1f, 0.05f, 0f, -0.06f));
        Figure.Head(mesh, s.Moved(0f, 1.68f, 0.03f), 0.135f, stone);
        foreach (var side in new[] { -1f, 1f }) Figure.Limb(mesh, s, new(side * 0.28f, 1.46f, 0f), new(side * 0.34f, 1.12f, 0.12f), new(side * -0.05f, 1.28f, 0.24f), 0.075f, stone);
    }

    /// <summary>The obelisk to the fallen, watched by four lions, with the star of the republic.</summary>
    public static void Fallen(MapMesh mesh, Frame f)
    {
        uint light = Paint.Marble, shade = Paint.Shade(Paint.Marble, 0.87f);
        for (var i = 0; i < 4; i++) Block(mesh, f, 3f - i * 0.36f, i * 0.17f, (i + 1) * 0.17f, i % 2 == 0 ? Paint.Stone : Paint.Shade(Paint.Stone, 1.08f));
        const float floor = 0.68f;
        Block(mesh, f, 1.05f, floor, floor + 0.3f, shade);
        Block(mesh, f, 0.88f, floor + 0.3f, 3f, light);
        Block(mesh, f, 1f, 3f, 3.16f, shade);
        for (var side = 0; side < 4; side++)
        {
            var turned = f with { Right = side % 2 == 0 ? f.Right * (1 - side) : f.Out * (side - 2), Out = side % 2 == 0 ? f.Out * (1 - side) : f.Right * (2 - side) };
            var wall = new Facade(mesh, turned.Moved(-1f, 0f, 0.95f), 2f);
            Hall.Pediment(wall, 1f, 3.12f, 2f, 0.62f, 0.12f, light, shade);
            mesh.Box(turned, -0.55f, 1.35f, 0.88f, 0.55f, 2.6f, 0.92f, shade);
            for (var line = 0; line < 5; line++) mesh.Box(turned, -0.4f + line % 2 * 0.07f, 2.4f - line * 0.2f, 0.92f, 0.4f - line % 2 * 0.07f, 2.44f - line * 0.2f, 0.926f, Paint.DarkStone);
            Lion(mesh, turned.Moved(1.45f, floor, 1.35f), side % 2 == 0, shade);
        }
        const float corner = 1.4142f;
        mesh.Turned(f, light, 4, false, new Ring(3.16f, 0.62f * corner, 0.62f * corner), new Ring(3.6f, 0.62f * corner, 0.62f * corner));
        mesh.Turned(f, light, 4, false, new Ring(3.6f, 0.5f * corner, 0.5f * corner), new Ring(10.2f, 0.3f * corner, 0.3f * corner), new Ring(10.8f, 0.02f, 0.02f));
        var star = f.Moved(0f, 11.2f);
        Vector3 Tip(int k) => star.At(MathF.Sin(k * MathF.PI / 5f) * (k % 2 == 0 ? 0.5f : 0.2f), MathF.Cos(k * MathF.PI / 5f) * (k % 2 == 0 ? 0.5f : 0.2f));
        for (var k = 0; k < 10; k++)
        foreach (var side in new[] { -0.09f, 0.09f })
            mesh.Face(f.Out * side, Paint.Bronze, star.At(0f, 0f, side), Tip(k), Tip(k + 1));
        mesh.Rod(f.At(0f, 10.7f), f.At(0f, 11f), 0.03f, Paint.Bronze, 4);
    }

    /// <summary>Lying down, looking ahead or with the head on its paws.</summary>
    private static void Lion(MapMesh mesh, Frame f, bool awake, uint color)
    {
        mesh.Box(f, -0.36f, 0f, -0.75f, 0.36f, 0.14f, 0.75f, Paint.Stone, true);
        // The body is a turned shape laid along the ground.
        var lying = new Frame(f.At(0f, 0.4f, -0.68f), f.Right, f.Out, -f.Up);
        mesh.Turned(lying, color, 8, true, new Ring(0f, 0.12f, 0.12f), new Ring(0.2f, 0.29f, 0.27f), new Ring(0.6f, 0.23f, 0.23f), new Ring(1f, 0.27f, 0.28f), new Ring(1.15f, 0.12f, 0.14f));
        foreach (var side in new[] { -1f, 1f })
        {
            mesh.Box(f, side * 0.2f - 0.07f, 0.14f, 0.2f, side * 0.2f + 0.07f, 0.27f, 0.74f, color);
            mesh.Box(f, side * 0.27f - 0.07f, 0.14f, -0.6f, side * 0.27f + 0.07f, 0.3f, -0.15f, color);
        }
        var head = f.Moved(0f, awake ? 0.62f : 0.26f, awake ? 0.42f : 0.55f);
        mesh.Turned(head, Paint.Shade(color, 0.92f), 8, false, new Ring(-0.12f, 0.17f, 0.15f, 0f, -0.05f), new Ring(0.1f, 0.27f, 0.22f, 0f, -0.06f), new Ring(0.3f, 0.22f, 0.18f, 0f, -0.04f), new Ring(0.38f, 0.1f, 0.1f, 0f, -0.03f));
        mesh.Box(head, -0.11f, 0f, 0.1f, 0.11f, 0.22f, 0.27f, color);
        mesh.Box(head, -0.07f, 0.02f, 0.27f, 0.07f, 0.13f, 0.36f, color);
    }

    private static void Block(MapMesh mesh, Frame f, float half, float y0, float y1, uint color) => mesh.Box(f, -half, y0, -half, half, y1, half, color, true);

    private static void Ball(MapMesh mesh, Frame f, float r, uint color) =>
        mesh.Turned(f, color, 8, false, new Ring(-0.15f * r, 0.35f * r, 0.35f * r), new Ring(0.25f * r, 0.8f * r, 0.8f * r), new Ring(r, r, r), new Ring(1.7f * r, 0.72f * r, 0.72f * r), new Ring(2f * r, 0.1f * r, 0.1f * r));

    private static Frame Larger(Frame f, float by) => new(f.Origin, f.Right * by, f.Up * by, f.Out * by);
}

/// <summary>Parts of human figures.</summary>
public static class Figure
{
    public static void Head(MapMesh mesh, Frame neck, float r, uint color)
    {
        mesh.Turned(neck, color, 8, false, new Ring(0f, r * 0.55f, r * 0.6f), new Ring(r * 0.6f, r * 0.9f, r), new Ring(r * 1.5f, r * 0.95f, r * 1.05f), new Ring(r * 2.1f, r * 0.7f, r * 0.8f), new Ring(r * 2.4f, r * 0.3f, r * 0.3f));
        mesh.Box(neck, -r * 0.13f, r * 0.9f, r * 0.8f, r * 0.13f, r * 1.4f, r * 1.25f, color);
    }

    public static void Limb(MapMesh mesh, Frame body, Vector3 a, Vector3 b, Vector3 c, float r, uint color)
    {
        mesh.Rod(body.At(a.X, a.Y, a.Z), body.At(b.X, b.Y, b.Z), r, color, 6);
        mesh.Rod(body.At(b.X, b.Y, b.Z), body.At(c.X, c.Y, c.Z), r * 0.85f, color, 6);
    }
}
