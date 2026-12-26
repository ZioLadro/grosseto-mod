using System.Numerics;
using static GrossetoMod.Core.Map.Shapes;

namespace GrossetoMod.Core.Map;

/// <summary>
/// The monument to Leopold II, called Canapone: he raises Maremma, a sad woman with her child,
/// while a griffin crushes the snake of malaria.
/// </summary>
public static class Canapone
{
    public static void Build(MapMesh mesh, Vector3 at, float degrees)
    {
        var f = Frame.Standing(at, degrees);
        uint light = Paint.Marble, shade = Paint.Shade(Paint.Marble, 0.87f);

        for (var i = 0; i < 3; i++)
        {
            var half = 2f - i * 0.32f;
            mesh.Box(f, -half, i * 0.16f, -half, half, (i + 1) * 0.16f, half, i % 2 == 0 ? shade : light, true);
        }
        Block(1.12f, 0.48f, 0.8f, shade);
        Block(0.98f, 0.8f, 0.92f, light);
        Block(0.86f, 0.92f, 2.05f, light);
        Block(1.02f, 2.05f, 2.2f, shade);
        Block(1.1f, 2.2f, 2.32f, light);
        // Inscriptions on the four sides.
        for (var side = 0; side < 4; side++)
        {
            var panel = Frame.Standing(at, degrees + side * 90f);
            mesh.Box(panel, -0.62f, 1.08f, 0.86f, 0.62f, 1.9f, 0.89f, shade);
            for (var line = 0; line < 4; line++) mesh.Box(panel, -0.42f + line % 2 * 0.08f, 1.72f - line * 0.16f, 0.89f, 0.42f - line % 2 * 0.08f, 1.75f - line * 0.16f, 0.895f, Paint.DarkStone);
        }

        var top = f.Moved(0f, 2.32f);
        mesh.Turned(top, shade, 8, false, new Ring(0f, 0.98f, 0.85f), new Ring(0.2f, 0.9f, 0.78f));

        // Leopold, wrapped in a Roman cloak.
        var man = top.Moved(-0.1f, 0.2f, -0.12f);
        mesh.Turned(man, light, 10, false, new Ring(0f, 0.44f, 0.38f), new Ring(0.35f, 0.38f, 0.34f), new Ring(0.95f, 0.36f, 0.3f), new Ring(1.4f, 0.33f, 0.26f, 0f, 0.02f),
            new Ring(1.72f, 0.4f, 0.26f), new Ring(1.9f, 0.31f, 0.21f), new Ring(1.98f, 0.12f, 0.12f), new Ring(2.08f, 0.1f, 0.1f));
        var head = man.Moved(0f, 2.07f, 0.03f);
        Head(head, 0.17f, light);
        // The pale hair and whiskers that gave him his nickname.
        mesh.Turned(head, shade, 8, false, new Ring(0.17f, 0.16f, 0.13f, 0f, -0.07f), new Ring(0.3f, 0.185f, 0.18f, 0f, -0.05f), new Ring(0.42f, 0.12f, 0.13f, 0f, -0.02f));
        foreach (var side in new[] { -1f, 1f }) mesh.Box(head, side * 0.15f - 0.03f, 0.06f, -0.03f, side * 0.15f + 0.03f, 0.25f, 0.08f, shade);
        // Folds of the cloak.
        for (var i = 0; i < 6; i++) mesh.Rod(man.At(-0.34f + i * 0.035f, 1.78f - i * 0.1f, 0.16f + i * 0.02f), man.At(0.34f, 1.15f - i * 0.17f, 0.24f), 0.05f, i % 2 == 0 ? light : shade);
        for (var i = 0; i < 5; i++) mesh.Rod(man.At(-0.28f + i * 0.13f, 0.95f, 0.27f), man.At(-0.33f + i * 0.16f, 0.02f, 0.34f), 0.045f, i % 2 == 0 ? shade : light);
        // One arm raises Maremma, the other rests on the cloak.
        Limb(man, new(0.36f, 1.74f, 0.02f), new(0.56f, 1.36f, 0.14f), new(0.62f, 1.12f, 0.3f), 0.09f, light);
        Limb(man, new(-0.36f, 1.74f, 0.02f), new(-0.5f, 1.32f, 0.08f), new(-0.2f, 1.22f, 0.32f), 0.09f, light);

        // Maremma, half kneeling, holds her child.
        var woman = top.Moved(0.55f, 0.18f, 0.28f);
        mesh.Turned(woman, light, 9, false, new Ring(0f, 0.4f, 0.4f), new Ring(0.3f, 0.36f, 0.36f), new Ring(0.55f, 0.24f, 0.24f), new Ring(0.85f, 0.25f, 0.2f), new Ring(1.0f, 0.18f, 0.15f), new Ring(1.06f, 0.07f, 0.07f), new Ring(1.13f, 0.07f, 0.07f));
        Head(woman.Moved(-0.03f, 1.11f, 0.04f), 0.135f, light);
        mesh.Turned(woman.Moved(-0.03f, 1.18f, -0.08f), shade, 7, false, new Ring(-0.32f, 0.1f, 0.08f), new Ring(0f, 0.14f, 0.12f), new Ring(0.13f, 0.08f, 0.08f));
        Limb(woman, new(-0.22f, 0.92f, 0.02f), new(-0.3f, 0.66f, 0.2f), new(-0.04f, 0.6f, 0.36f), 0.06f, light);
        Limb(woman, new(0.22f, 0.92f, 0.02f), new(0.3f, 0.64f, 0.18f), new(0.1f, 0.52f, 0.36f), 0.06f, light);
        var child = woman.Moved(0.04f, 0.42f, 0.34f);
        mesh.Turned(child, shade, 7, false, new Ring(-0.1f, 0.14f, 0.12f), new Ring(0.1f, 0.12f, 0.1f), new Ring(0.22f, 0.05f, 0.05f));
        Head(child.Moved(0f, 0.23f), 0.09f, light);

        // The griffin and the snake.
        var griffin = top.Moved(-0.62f, 0.18f, 0.25f);
        mesh.Turned(griffin, light, 8, false, new Ring(0f, 0.27f, 0.36f), new Ring(0.3f, 0.23f, 0.28f), new Ring(0.55f, 0.16f, 0.17f, 0f, 0.08f), new Ring(0.72f, 0.1f, 0.12f, 0f, 0.14f));
        mesh.Turned(griffin, light, 6, false, new Ring(0.68f, 0.11f, 0.14f, 0f, 0.18f), new Ring(0.84f, 0.12f, 0.15f, 0f, 0.2f), new Ring(0.93f, 0.05f, 0.07f, 0f, 0.17f));
        mesh.Rod(griffin.At(0f, 0.8f, 0.3f), griffin.At(0f, 0.7f, 0.43f), 0.045f, shade, 4);
        foreach (var side in new[] { -1f, 1f })
        {
            mesh.Rod(griffin.At(side * 0.13f, 0.4f, 0.2f), griffin.At(side * 0.15f, 0f, 0.38f), 0.06f, light);
            Vector3 root = griffin.At(side * 0.2f, 0.5f, 0f), tip = griffin.At(side * 0.38f, 1.05f, -0.28f), low = griffin.At(side * 0.33f, 0.3f, -0.42f);
            mesh.Face(griffin.Right, light, root, tip, low);
            mesh.Face(-griffin.Right, light, root, tip, low);
        }
        for (var i = 0; i < 6; i++)
        {
            Vector3 Coil(int k) => griffin.At(-0.28f + k * 0.12f, 0.04f + (k == 6 ? 0.12f : 0f), 0.44f + MathF.Sin(k * 1.6f) * 0.08f);
            mesh.Rod(Coil(i), Coil(i + 1), 0.045f - i * 0.003f, Paint.Stone);
        }

        void Block(float half, float y0, float y1, uint color) => mesh.Box(f, -half, y0, -half, half, y1, half, color, true);
        void Head(Frame neck, float r, uint color)
        {
            mesh.Turned(neck, color, 8, false, new Ring(0f, r * 0.55f, r * 0.6f), new Ring(r * 0.6f, r * 0.9f, r), new Ring(r * 1.5f, r * 0.95f, r * 1.05f), new Ring(r * 2.1f, r * 0.7f, r * 0.8f), new Ring(r * 2.4f, r * 0.3f, r * 0.3f));
            mesh.Box(neck, -r * 0.13f, r * 0.9f, r * 0.8f, r * 0.13f, r * 1.4f, r * 1.25f, color);
        }
        void Limb(Frame body, Vector3 a, Vector3 b, Vector3 c, float r, uint color)
        {
            mesh.Rod(body.At(a.X, a.Y, a.Z), body.At(b.X, b.Y, b.Z), r, color, 6);
            mesh.Rod(body.At(b.X, b.Y, b.Z), body.At(c.X, c.Y, c.Z), r * 0.85f, color, 6);
        }
    }
}
