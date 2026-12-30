using System.Numerics;
using GrossetoMod.Core.Shops;
using static GrossetoMod.Core.Map.Shapes;

namespace GrossetoMod.Core.Map;

/// <summary>Where a car stands to be painted, and from where one looks at it.</summary>
/// <param name="Rear">Under the back bumper of the car, which looks to the road.</param>
public sealed record PaintBay(Vector3 Rear, float Degrees, Vector3 Eye, Vector3 Target, Vector2 Middle);

/// <summary>The body shop, outside the walls: a shed open to the road, with a counter on one side and room for a car on the other.</summary>
public sealed class PaintShop
{
    /// <summary>The only open ground of this size beside the road around the walls that is also near a gate.</summary>
    private static readonly Vector2 Road = new(-64.06f, 209.52f);
    private const float Degrees = -17.34f;
    private const float Half = 5.2f, Depth = 9f, Roof = 6.9f, High = 3.7f, Low = 3.3f, Wall = 0.2f;
    /// <summary>Middles of the counter and of the bay, from left to right.</summary>
    private const float Desk = -2.9f, Bay = 2.1f, BayHalf = 1.75f;
    /// <summary>The country lies a little lower than the town.</summary>
    private const float Outdoors = -0.034f;
    private const uint Concrete = 0x8E8C86, Line = 0xE0C03A, Sheet = 0x9DA3A6, Red = 0x9C3A2C;

    private readonly Frame _frame;

    public PaintShop()
    {
        var road = Frame.Standing(Ground(Road, Outdoors), Degrees);
        _frame = road.Moved(0f, 0f, -Depth);
    }

    /// <summary>No trees, bins or other people's cars here.</summary>
    public bool Claims(Vector2 p, float room = 0f)
    {
        var from = Ground(p) - _frame.Origin;
        float x = Vector3.Dot(from, _frame.Right), z = Vector3.Dot(from, _frame.Out);
        return MathF.Abs(x) < Half + room && z > -room && z < Depth + 1f + room;
    }

    /// <summary>Whether a car stands in front of the shed or in it, wherever its middle is.</summary>
    public static bool Holds(PaintBay bay, Vector2 car) => Vector2.Distance(bay.Middle, car) < 5.5f;

    public PaintBay Place => new(_frame.At(Bay, 0f, 1f), Degrees, _frame.At(0.3f, 2f, Depth + 0.4f), _frame.At(Bay, 0.75f, 3.6f), Flat(_frame.At(Bay, 0f, 3.6f)));

    public void Build(MapMesh mesh)
    {
        var f = _frame;
        mesh.Face(Vector3.UnitY, Concrete, false, Surface.Plain, f.At(-Half, 0f, 0f), f.At(Half, 0f, 0f), f.At(Half, 0f, Depth + 0.6f), f.At(-Half, 0f, Depth + 0.6f));
        foreach (var x in new[] { Bay - BayHalf, Bay + BayHalf })
            mesh.Face(Vector3.UnitY, Line, false, Surface.Plain, f.At(x - 0.05f, 0.008f, 0.8f), f.At(x + 0.05f, 0.008f, 0.8f), f.At(x + 0.05f, 0.008f, Roof), f.At(x - 0.05f, 0.008f, Roof));

        // Sheet metal on a low wall, and a roof that leans to the road.
        mesh.Box(f, -Half, 0f, 0f, Half, High, Wall, Sheet, true);
        foreach (var (x0, x1) in new[] { (-Half, -Half + Wall), (Half - Wall, Half) })
        {
            mesh.Box(f, x0, 0f, Wall, x1, 1f, Roof - 0.6f, Paint.WarmStone, true);
            mesh.Box(f, x0 + 0.04f, 1f, Wall, x1 - 0.04f, Low - 0.05f, Roof - 0.6f, Sheet, true);
        }
        foreach (var x in new[] { -Half + 0.1f, -0.35f, Half - 0.1f }) mesh.Box(f, x - 0.08f, 0f, Roof - 0.55f, x + 0.08f, Low, Roof - 0.39f, Paint.Iron, true);
        Vector3 a = f.At(-Half - 0.25f, High, -0.2f), b = f.At(Half + 0.25f, High, -0.2f), c = f.At(Half + 0.25f, Low, Roof), d = f.At(-Half - 0.25f, Low, Roof);
        var thick = Vector3.UnitY * 0.12f;
        mesh.Face(Vector3.UnitY, Red, true, Surface.Plain, a + thick, b + thick, c + thick, d + thick);
        mesh.Face(-Vector3.UnitY, Paint.Shade(Sheet, 0.8f), true, Surface.Plain, a, b, c, d);
        mesh.Face(f.Right, Red, b, c, c + thick, b + thick);
        mesh.Face(-f.Right, Red, a, d, d + thick, a + thick);
        mesh.Face(-f.Out, Red, a, b, b + thick, a + thick);
        const float board = 1.9f;
        const float tall = 2f * board / Ads.SignShape;
        mesh.Box(f, -Half - 0.25f, Low - 0.1f, Roof, Half + 0.25f, Low + 0.3f, Roof + 0.08f, Red);
        mesh.Box(f, -board - 0.05f, Low + 0.05f, Roof, board + 0.05f, Low + 0.15f + tall, Roof + 0.12f, Paint.Iron);
        mesh.Print(Stalls.SignOf(TownShops.Paint), f, board, Low + 0.1f, -board, Low + 0.1f + tall, Roof + 0.126f);
        foreach (var x in new[] { Desk, Bay })
        {
            mesh.WorkLights.Add(f.At(x, 2.7f, 3.4f));
            mesh.Box(f, x - 0.6f, 3.1f, 3.32f, x + 0.6f, 3.18f, 3.48f, Paint.LampGlass, surface: Surface.Tube);
        }

        var front = new ShopFront(TownShops.Paint, new MapMesh.Door(f.At(Desk, 0f, Wall), f.Out));
        Stalls.Add(mesh, front);
        mesh.At(Detail.Near, () => Tools(mesh, f));
        mesh.Paint = Place;
    }

    private static void Tools(MapMesh mesh, Frame f)
    {
        // The door of the office, behind the counter.
        mesh.Box(f, Desk - 0.5f, 0f, Wall, Desk + 0.5f, 2.1f, Wall + 0.04f, Paint.DarkWood, back: false);
        mesh.Box(f, Desk + 0.36f, 1f, Wall + 0.04f, Desk + 0.42f, 1.1f, Wall + 0.09f, Paint.Bronze, back: false);
        // The colours one can have, painted on the wall over the car.
        var colors = new uint[] { 0xB8322A, 0xD98A2B, 0xE0C23C, 0x3F7A4A, 0x2F6FA8, 0x6B3F8A, 0xF0EEE6, 0x1C1D20 };
        for (var i = 0; i < colors.Length; i++) mesh.Box(f, Bay - 1.7f + i * 0.43f, 2.15f, Wall, Bay - 1.32f + i * 0.43f, 2.65f, Wall + 0.02f, colors[i], back: false);
        // A bench with tins, out of the way of the bumper.
        mesh.Box(f, Bay - 1.6f, 0.75f, Wall, Bay + 1.6f, 0.82f, Wall + 0.45f, Paint.Beam);
        foreach (var x in new[] { Bay - 1.55f, Bay + 1.47f }) mesh.Box(f, x, 0f, Wall, x + 0.08f, 0.75f, Wall + 0.42f, Paint.Iron);
        for (var i = 0; i < 6; i++)
            mesh.Turned(f.Moved(Bay - 1.35f + i * 0.5f, 0.82f, Wall + 0.23f), i % 2 == 0 ? 0xB9BEC1 : colors[i], 10, false, new Ring(0f, 0.09f, 0.09f), new Ring(0.2f, 0.09f, 0.09f), new Ring(0.21f, 0.1f, 0.1f), new Ring(0.22f, 0.08f, 0.08f));
        // Tyres, on the side of the wall.
        for (var i = 0; i < 3; i++)
            mesh.Turned(f.Moved(Half - 0.6f, i * 0.21f, 5.4f), 0x222326, 14, i == 0, new Ring(0f, 0.27f, 0.27f), new Ring(0.04f, 0.34f, 0.34f), new Ring(0.16f, 0.34f, 0.34f), new Ring(0.2f, 0.27f, 0.27f));
    }

    private static Vector2 Flat(Vector3 p) => new(p.X, p.Z);
}
