using System.Numerics;
using GrossetoMod.Core.Shops;

namespace GrossetoMod.Core.Map;

/// <summary>Where the loads for the port wait: crates on a pallet, by the road outside Porta Vecchia. A van gets there too.</summary>
public static class PortCrates
{
    public const string PlaceName = "port crates";

    /// <summary>What they take up, seen from the middle of their foot.</summary>
    public static (Vector3 Low, Vector3 High) Around => (new(-0.8f, 0f, -0.8f), new(0.8f, 1.6f, 0.8f));

    public static void Build(MapMesh mesh)
    {
        var spot = DeadDrops.Port;
        var f = Frame.Standing(spot.Wall, spot.Degrees);
        float floor = Models.Pallet.Space.Y, crate = Models.WoodCrate.Space.Y;
        mesh.Put(f, 0f, 0f, 0f, Models.Pallet, 0f, true);
        mesh.Put(f, -0.37f, floor, -0.36f, Models.WoodCrate, 2f, true);
        mesh.Put(f, 0.38f, floor, -0.35f, Models.WoodCrate, -3f, true);
        mesh.Put(f, -0.36f, floor, 0.38f, Models.WoodCrate, -4f, true);
        mesh.Put(f, -0.05f, floor + crate, -0.34f, Models.WoodCrate, 9f, true);
        mesh.Places.Add((PlaceName, f.At(0f, 0.1f, 2.2f), spot.Degrees + 180f));
    }
}
