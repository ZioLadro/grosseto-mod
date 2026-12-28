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

    /// <summary>The umbrella pine of the Maremma, a round holm oak or a cypress. Trunks are ours, leaves are the game's.</summary>
    public static void Tree(MapMesh mesh, Frame f, Random random)
    {
        float Next(float from, float to) => from + (to - from) * (float)random.NextDouble();
        var size = Next(0.85f, 1.2f);
        var kind = random.Next(5);
        if (kind == 4)
        {
            mesh.Turned(f, Paint.Trunk, 6, true, new Ring(0f, 0.17f, 0.17f), new Ring(1.6f, 0.1f, 0.1f));
            Cypress(mesh, f.At(0f, 0.15f), 7.5f * size, random);
            return;
        }
        float dx = Next(-0.25f, 0.25f), dz = Next(-0.25f, 0.25f);
        var pine = kind < 2;
        // Where the leaves begin, how far they reach and how thick they are.
        var (foot, reach, thick) = pine ? (6f * size, 1.9f * size, 1.5f) : (2f * size, 1.15f * size, 2f * size);
        mesh.Turned(f, Paint.Trunk, 6, true, new Ring(0f, 0.22f, 0.22f), new Ring(foot + 0.9f, 0.13f, 0.13f, dx, dz));
        var middle = f.At(dx, foot, dz);
        mesh.At(Detail.Near, () =>
        {
            var balls = pine ? 7 : 6;
            for (var i = 0; i < balls; i++)
            {
                var angle = (i + Next(-0.2f, 0.2f)) * 2f * MathF.PI / balls;
                var at = middle + new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle)) * reach * Next(0.85f, 1.1f) + Vector3.UnitY * (pine ? Next(0f, 0.25f) : Next(0f, 0.9f));
                mesh.Grow(Plant.Leaves, at, new Vector3(2.3f * size, thick * Next(0.85f, 1.1f), 2.3f * size), Leaning(angle, pine ? 0.18f : 0.4f));
                if (i % 2 == 0) mesh.Rod(f.At(dx * 0.8f, foot - (pine ? 0.9f : 0.5f), dz * 0.8f), at + Vector3.UnitY * 0.35f, 0.05f, Paint.Trunk, 4);
            }
            mesh.Grow(Plant.Leaves, middle + Vector3.UnitY * (pine ? 0.35f : 1.5f * size), new Vector3(2.9f * size, thick * 1.05f, 2.9f * size), random.Next(360));
            // Fills the middle, where the sky would show through.
            mesh.Grow(Plant.Leaves, middle + Vector3.UnitY * (pine ? 0.1f : 0.5f * size), new Vector3(3.2f * size, thick, 3.2f * size), random.Next(360));
        });
        mesh.At(Detail.Far, () =>
        {
            // Fewer and larger, but close enough together to hide the sky.
            float across = reach + 2f * size, high = thick * (pine ? 1.15f : 1.6f), turn = random.Next(360);
            for (var i = 0; i < 3; i++)
            {
                var angle = (turn + i * 120f) * MathF.PI / 180f;
                mesh.Grow(Plant.Leaves, middle + new Vector3(MathF.Cos(angle), 0f, MathF.Sin(angle)) * reach * 0.75f, new Vector3(across, high * 0.9f, across), turn + i * 77f);
            }
            mesh.Grow(Plant.Leaves, middle + Vector3.UnitY * high * 0.12f, new Vector3(across, high, across), turn);
        });
    }

    /// <summary>A dark column of leaves, narrow at both ends.</summary>
    public static void Cypress(MapMesh mesh, Vector3 at, float height, Random random)
    {
        const int pieces = 6;
        mesh.At(Detail.Near, () =>
        {
            for (var i = 0; i < pieces; i++)
            {
                var wide = height * new[] { 0.17f, 0.22f, 0.22f, 0.19f, 0.14f, 0.08f }[i];
                mesh.Grow(Plant.Cypress, at + Vector3.UnitY * height * i * 0.145f, new Vector3(wide, height * 0.27f, wide), random.Next(360));
            }
        });
        mesh.At(Detail.Far, () => FarCypress(mesh, at, height, random));
    }

    /// <summary>The same, as seen from the town.</summary>
    public static void FarCypress(MapMesh mesh, Vector3 at, float height, Random random)
    {
        mesh.Grow(Plant.Cypress, at, new Vector3(height * 0.21f, height * 0.72f, height * 0.21f), random.Next(360));
        mesh.Grow(Plant.Cypress, at + Vector3.UnitY * height * 0.35f, new Vector3(height * 0.15f, height * 0.65f, height * 0.15f), random.Next(360));
    }

    /// <summary>Tilted outwards, like the outer branches of a crown.</summary>
    private static Quaternion Leaning(float angle, float tilt) =>
        Quaternion.CreateFromAxisAngle(new Vector3(MathF.Sin(angle), 0f, -MathF.Cos(angle)), tilt) * Quaternion.CreateFromAxisAngle(Vector3.UnitY, angle * 3f);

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
