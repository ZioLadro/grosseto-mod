using System.Numerics;

namespace GrossetoMod.Core.Map;

/// <summary>What the rain meets first in each place: roofs, arcades, walls or the street.</summary>
public sealed class Shelter
{
    private const float Step = 0.5f, Half = OldTown.Reach + 40f;
    private const int Side = (int)(Half * 2f / Step);
    private readonly float[] _top = new float[Side * Side];
    private static readonly Vector2 Corner = OldTown.Middle - new Vector2(Half);

    public Shelter(MapMesh mesh)
    {
        Array.Fill(_top, -0.05f);
        Meadow.FromAbove(mesh, Corner.X, Corner.Y, Step, Side, Side, (x, z) => Corner + new Vector2(x + 0.5f, z + 0.5f) * Step, (i, y, _) => { if (y > _top[i]) _top[i] = y; });
    }

    /// <summary>Height where a drop stops.</summary>
    public float Top(float x, float z)
    {
        int i = (int)((x - Corner.X) / Step), k = (int)((z - Corner.Y) / Step);
        return i < 0 || k < 0 || i >= Side || k >= Side ? -0.05f : _top[k * Side + i];
    }

    /// <summary>From 0 (open sky) to 1: how much of the sky right above is covered.</summary>
    public float Cover(Vector3 head)
    {
        var covered = 0;
        for (var x = -1; x <= 1; x++)
        for (var z = -1; z <= 1; z++)
            if (Top(head.X + x * 1.2f, head.Z + z * 1.2f) > head.Y + 0.3f) covered++;
        return covered / 9f;
    }
}

/// <summary>Where each drop is, at any moment. There is no state: the same time always gives the same rain.</summary>
public static class Drops
{
    /// <summary>Side of the square of rain that moves with who watches, height of the clouds above the eyes, and how far down one sees it.</summary>
    public const float Side = 26f, Above = 9f, Below = 9f;
    public const float Speed = 15f;
    /// <summary>Metres sideways for each metre of fall.</summary>
    public const float Slant = 0.16f;
    /// <summary>Seconds that a splash lasts.</summary>
    public const float Splash = 0.14f;

    /// <param name="Splashed">0 while it falls, then up to 1 as the splash fades.</param>
    public readonly record struct Drop(Vector3 At, float Splashed);

    /// <summary>Null when it is hidden by a roof, or already gone.</summary>
    public static Drop? At(int index, double time, Vector3 eye, Shelter shelter)
    {
        const float fall = (Above + Below) / Speed + Splash;
        var turns = time / fall + Noise(index, 0);
        var turn = (int)Math.Floor(turns);
        var passed = (float)(turns - Math.Floor(turns)) * fall;
        // The same place in the world while the square moves along.
        float x = Around(Noise(index, turn * 2 + 1) * Side, eye.X), z = Around(Noise(index, turn * 2 + 2) * Side, eye.Z);
        var ground = shelter.Top(x, z);
        var y = eye.Y + Above - passed * Speed;
        if (y >= ground)
        {
            // The wind brings it over a roof: not through it.
            var aside = x + (y - ground) * Slant;
            return shelter.Top(aside, z) <= y ? new Drop(new Vector3(aside, y, z), 0f) : null;
        }
        var splashed = (ground - y) / Speed / Splash;
        return ground < eye.Y + Above && splashed < 1f ? new Drop(new Vector3(x, ground, z), MathF.Max(splashed, 0.01f)) : null;
    }

    private static float Around(float at, float middle) => at + MathF.Round((middle - at) / Side) * Side;

    private static float Noise(int a, int b)
    {
        unchecked
        {
            var n = (uint)a * 374761393u + (uint)b * 668265263u;
            n = (n ^ (n >> 13)) * 1274126177u;
            return ((n ^ (n >> 16)) & 0xFFFFFF) / 16777216f;
        }
    }
}
