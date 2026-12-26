using System.Numerics;
using static GrossetoMod.Core.Map.Shapes;

namespace GrossetoMod.Core.Map;

/// <summary>Things that stand in the streets.</summary>
public static class Furniture
{
    public static void Bench(MapMesh mesh, Frame f) => mesh.At(Detail.Near, () =>
    {
        mesh.Box(f, -0.8f, 0.36f, -0.22f, 0.8f, 0.47f, 0.22f, Paint.Stone, true);
        foreach (var x in new[] { -0.55f, 0.43f }) mesh.Box(f, x, 0f, -0.16f, x + 0.12f, 0.36f, 0.16f, Paint.DarkStone);
    });

    public static void LampPost(MapMesh mesh, Frame f)
    {
        mesh.At(Detail.Near, () =>
        {
            mesh.Turned(f, Paint.Iron, 6, true, new Ring(0f, 0.14f, 0.14f), new Ring(0.5f, 0.1f, 0.1f), new Ring(0.6f, 0.05f, 0.05f), new Ring(3f, 0.04f, 0.04f));
            mesh.Turned(f, Paint.LampGlass, 6, false, Surface.Lamp, new Ring(3.02f, 0.11f, 0.11f), new Ring(3.4f, 0.2f, 0.2f));
            mesh.Turned(f, Paint.Iron, 6, false, new Ring(3.4f, 0.25f, 0.25f), new Ring(3.6f, 0.05f, 0.05f));
        });
        mesh.At(Detail.Far, () => mesh.Turned(f, Paint.LampGlass, 4, false, Surface.Lamp, new Ring(3f, 0.12f, 0.12f), new Ring(3.5f, 0.18f, 0.18f)));
        mesh.Light(f.At(0f, 3.1f, 0.35f));
    }

    /// <summary>The umbrella pine of the Maremma, or a round holm oak.</summary>
    public static void Tree(MapMesh mesh, Frame f, Random random)
    {
        var size = 0.85f + (float)random.NextDouble() * 0.35f;
        float dx = ((float)random.NextDouble() - 0.5f) * 0.5f, dz = ((float)random.NextDouble() - 0.5f) * 0.5f;
        var leaf = Paint.Shade(random.Next(2) == 0 ? Paint.Leaf : Paint.DarkLeaf, random.Next(2) == 0 ? 1f : 0.93f);
        if (random.Next(5) < 2)
        {
            var top = 6.4f * size;
            mesh.Turned(f, Paint.Trunk, 6, true, new Ring(0f, 0.22f, 0.22f), new Ring(top, 0.13f, 0.13f, dx, dz));
            mesh.Turned(f, leaf, 9, false, new Ring(top - 0.7f, 0.5f, 0.5f, dx, dz), new Ring(top + 0.1f, 2.5f * size, 2.5f * size, dx, dz), new Ring(top + 0.8f, 2.1f * size, 2.1f * size, dx, dz), new Ring(top + 1.4f, 0.7f, 0.7f, dx, dz));
            return;
        }
        var crown = 2f * size;
        mesh.Turned(f, Paint.Trunk, 6, true, new Ring(0f, 0.2f, 0.2f), new Ring(crown + 0.5f, 0.14f, 0.14f, dx, dz));
        mesh.Turned(f, leaf, 8, false, new Ring(crown, 0.6f, 0.6f, dx, dz), new Ring(crown + 0.8f, 1.7f * size, 1.6f * size, dx, dz), new Ring(crown + 2f * size, 1.6f * size, 1.7f * size, dx, dz), new Ring(crown + 3.1f * size, 0.5f, 0.5f, dx, dz));
    }

    /// <summary>A plastered garden wall.</summary>
    public static void GardenWall(MapMesh mesh, Vector2 a, Vector2 b)
    {
        var length = (b - a).Length();
        if (length < 0.4f) return;
        var along = (b - a) / length;
        var f = new Frame(Ground(a), Ground(along), Vector3.UnitY, Ground(new Vector2(along.Y, -along.X)));
        mesh.Box(f, 0f, 0f, -0.14f, length, 2.1f, 0.14f, Paint.WarmStone, true);
        mesh.Box(f, -0.04f, 2.1f, -0.2f, length + 0.04f, 2.2f, 0.2f, Paint.Tiles);
    }
}
