using System.Numerics;
using static GrossetoMod.Core.Map.Shapes;

namespace GrossetoMod.Core.Map;

/// <summary>The hydrants of Hyland Point along the streets of Grosseto: against a wall, far from each other, out of everybody's way.</summary>
public static class Hydrants
{
    public const int Most = 14;
    public const float Apart = 34f;
    private const float FromWall = 0.42f;

    /// <param name="taken">Yards, monuments, and where the police drive.</param>
    public static void Build(MapMesh mesh, MapLayout layout, Rampart rampart, Lots lots, Func<Vector2, bool> taken)
    {
        foreach (var (at, away) in WallSpots.Spread(WallSpots.Find(mesh, layout, rampart, lots, taken, FromWall), Most, Apart).ToList())
            mesh.Place(Prop.Hydrant, Ground(at), MathF.Atan2(away.X, away.Y) * 180f / MathF.PI, true);
    }
}
