using System.Numerics;
using static GrossetoMod.Core.Map.Shapes;

namespace GrossetoMod.Core.Map;

/// <summary>The machines of Hyland Point that pay for rubbish: against a wall, far from each other, with room in front of them.</summary>
public static class Recyclers
{
    public const int Most = 6;
    public const float Apart = 50f;
    /// <summary>Half the side of the machine, measured in the game.</summary>
    public const float Half = 0.45f;
    public const float High = 1.45f;
    private const float FromWall = 0.5f;

    public static void Build(MapMesh mesh, MapLayout layout, Rampart rampart, Lots lots, Func<MapLayout.Lot, HouseStyle?> style, Func<Vector2, bool> taken)
    {
        var spots = WallSpots.Find(mesh, layout, rampart, lots, taken, FromWall, Half, style);
        foreach (var (at, away) in WallSpots.Spread(spots, Most, Apart))
        {
            var degrees = MathF.Atan2(away.X, away.Y) * 180f / MathF.PI;
            mesh.Recyclers.Add((Ground(at), degrees));
            // The machine has its own shape, open on top: this one is only for whoever walks round it.
            mesh.BlockWalkers(() => mesh.BlockBox(Frame.Standing(Ground(at), degrees), -Half, 0f, -Half, Half, High, Half));
        }
    }
}
