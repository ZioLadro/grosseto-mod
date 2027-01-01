using System.Numerics;
using GrossetoMod.Core.Shops;
using static GrossetoMod.Core.Map.Shapes;

namespace GrossetoMod.Core.Map;

/// <summary>
/// The skateboard shop: the same red container as in Hyland Point, with its boards on the wall and its big board on the
/// roof, under a name of its own. All the measures are those of the original.
/// </summary>
public static class SkateShack
{
    /// <summary>The paved corner at the end of Via Mazzini, under the walls: out of the way of the cars.</summary>
    private static readonly Vector2 Middle = new(30f, -53f);
    private const float Degrees = 30f;
    private const float Half = 4f, Deep = 1.6f, Inner = 1.21f, Floor = 0.19f, Sill = 1.25f, Lintel = 2.64f, Window = 1.97f, Top = 3.37f;
    /// <summary>The clerk stands where the one of Hyland Point does.</summary>
    private const float ClerkAt = 0.64f;
    public const string Name = "MURETTO", Trade = "SKATE";

    /// <summary>On the ground in the middle of the container, looking at the street.</summary>
    public static Frame Place => Frame.Standing(Ground(Middle), Degrees);

    public static void Build(MapMesh mesh)
    {
        var f = Place;
        mesh.Put(f, 0f, 0f, 0f, Models.Container);
        mesh.Put(f, 0f, Floor, 0.03f, Models.ContainerRoom, hung: true);
        mesh.Put(f, 0f, 1.21f, -0.15f, Models.BoardCatalog, hung: true);
        mesh.Put(f, 0f, Top, 0.475f, Models.Skateboard.Times(5f), 45f, hung: true);
        Letters(mesh, f);
        mesh.Box(f, -0.6f, 3.1f, 0.95f, 0.6f, 3.16f, 1.07f, Paint.LampGlass, surface: Surface.Tube);
        // The metal door at the end, through which the clerk comes to work.
        mesh.Box(f, -3.84f, 0.33f, -1.26f, -3.76f, 2.47f, -0.18f, Paint.SheetMetal);
        foreach (var x in new[] { -3.9f, -3.76f }) mesh.Box(f, x, 1.28f, -1.14f, x + 0.06f, 1.56f, -1.1f, Paint.Iron);
        mesh.WorkLights.Add(f.At(0f, 2.7f, 0.7f));

        // What one feels: the walls around the window, and a floor for whoever stands behind it.
        mesh.BlockBox(f, -Half, 0f, -Deep, Half, Floor, Inner);
        mesh.BlockBox(f, -Half, 0f, -Deep, Half, Top, -1.24f);
        foreach (var x in new[] { -Half, 3.6f }) mesh.BlockBox(f, x, 0f, -1.37f, x + 0.4f, Top, Inner);
        mesh.BlockBox(f, -Half, 0f, Inner, Half, Sill, Deep);
        mesh.BlockBox(f, -Half, Lintel, Inner, Half, Top, Deep);
        foreach (var x in new[] { -Half, Window }) mesh.BlockBox(f, x, Sill, Inner, x + Half - Window, Lintel, Deep);
        mesh.BlockBox(f, -Half, 3.23f, -Deep, Half, Top, Deep);

        Stalls.Add(mesh, new ShopFront(TownShops.Skate, new MapMesh.Door(f.At(0f, 0f, ClerkAt - ShopFront.Behind), f.Out), Floor));
    }

    /// <summary>Thick yellow letters on the board on the roof.</summary>
    private static void Letters(MapMesh mesh, Frame f)
    {
        const float dot = 0.095f, back = 0.72f, front = 0.94f;
        // The upper row stands on the lower one, as in Hyland Point.
        foreach (var (word, bottom) in new[] { (Trade, Top + 0.5f), (Name, Top + 0.5f + 5.6f * dot) })
        {
            // Seen from the street the right of the frame is on the left.
            var x = (word.Length * 4 - 1) * dot / 2f;
            foreach (var letter in word)
            {
                var rows = Shape(letter);
                for (var row = 0; row < rows.Length; row++)
                    for (var column = 0; column < 3; column++)
                    {
                        if (rows[row][column] != '#') continue;
                        var from = column;
                        while (column < 2 && rows[row][column + 1] == '#') column++;
                        var y = bottom + (4 - row) * dot;
                        mesh.Box(f, x - (column + 1) * dot, y, back, x - from * dot, y + dot, front, Paint.SkateYellow);
                    }
                x -= 4f * dot;
            }
        }
        foreach (var x in new[] { -0.7f, 0f, 0.7f }) mesh.Box(f, x - 0.03f, Top, 0.76f, x + 0.03f, Top + 1.1f, 0.81f, Paint.Iron);
    }

    private static string[] Shape(char letter) => letter switch
    {
        'M' => new[] { "#.#", "###", "###", "#.#", "#.#" }, 'U' => new[] { "#.#", "#.#", "#.#", "#.#", "###" }, 'R' => new[] { "##.", "#.#", "##.", "#.#", "#.#" },
        'E' => new[] { "###", "#..", "##.", "#..", "###" }, 'T' => new[] { "###", ".#.", ".#.", ".#.", ".#." }, 'O' => new[] { "###", "#.#", "#.#", "#.#", "###" },
        'S' => new[] { "###", "#..", "###", "..#", "###" }, 'K' => new[] { "#.#", "#.#", "##.", "#.#", "#.#" }, 'A' => new[] { "###", "#.#", "###", "#.#", "#.#" },
        _ => throw new ArgumentOutOfRangeException(nameof(letter), letter, "not in the name of the shop"),
    };
}
