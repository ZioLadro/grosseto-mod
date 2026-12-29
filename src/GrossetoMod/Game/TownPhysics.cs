using UnityEngine;

namespace GrossetoMod.Game;

/// <summary>
/// The game's physics only looks for collisions up to 250 metres from the middle of Hyland Point. Beyond, rays still
/// hit things, but whatever moves by itself falls through the floor: the ingredients on a table, a body on the ground.
/// </summary>
internal static class TownPhysics
{
    /// <summary>Read in the settings of the game, 0.4.9f5.</summary>
    private const float GameReach = 250f, Height = 100f;
    private const int Cells = 16;
    /// <summary>A little beyond the last thing in Grosseto.</summary>
    private const float Margin = 30f;
    private static bool _wide;

    /// <summary>From Hyland Point to Grosseto, both included.</summary>
    public static void Widen()
    {
        if (_wide) return;
        const float low = -GameReach;
        var high = Math.Max(TownWorld.Origin.x + Core.Map.OldTown.Middle.X, TownWorld.Origin.z + Core.Map.OldTown.Middle.Y) + Core.Map.OldTown.Reach + Margin;
        Set(low, high);
        _wide = true;
    }

    public static void Restore()
    {
        if (!_wide) return;
        Set(-GameReach, GameReach);
        _wide = false;
    }

    private static void Set(float low, float high)
    {
        var (middle, size) = ((low + high) / 2f, high - low);
        Physics.RebuildBroadphaseRegions(new Bounds(new Vector3(middle, 0f, middle), new Vector3(size, Height, size)), Cells);
    }
}
