using GrossetoMod.Core.Driver;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Police;

namespace GrossetoMod.Game;

/// <summary>The shapes of the town, worked out once in the background and the same for the whole session. Touches nothing of the game.</summary>
internal static class TownPlan
{
    private static Task<MapMesh>? _map;
    private static Task<PoliceRoads>? _roads;
    private static Task<VanRoads>? _van;
    private static Task<IReadOnlyList<IEstate>>? _estates;
    private static Task<byte[]>? _picture;

    public static string Layout { get; private set; } = "";

    /// <summary>Waits, if it is not ready yet.</summary>
    public static MapMesh Map => (_map ?? throw new InvalidOperationException("the town has no plan")).GetAwaiter().GetResult();

    /// <summary>Where the police cars drive. Waits too.</summary>
    public static PoliceRoads Roads => (_roads ?? throw new InvalidOperationException("the town has no plan")).GetAwaiter().GetResult();

    /// <summary>Where the van of the driver goes. Waits too.</summary>
    public static VanRoads VanRoads => (_van ?? throw new InvalidOperationException("the town has no plan")).GetAwaiter().GetResult();

    /// <summary>What is for sale, from the smallest. Waits too, but not for the whole town.</summary>
    public static IReadOnlyList<IEstate> ForSale => (_estates ?? throw new InvalidOperationException("the town has no plan")).GetAwaiter().GetResult();

    public static bool PictureReady => _picture is { IsCompletedSuccessfully: true };

    /// <summary>The town from above, ready for the picture card. Comes last.</summary>
    public static Task<byte[]> Picture => _picture ?? throw new InvalidOperationException("the town has no plan");

    public static void Start(string layout)
    {
        Layout = layout;
        _estates = Task.Run(() => Estates.Read(layout));
        var map = _map = Task.Run(() => OldTown.Build(layout));
        var solid = Task.Run(async () => new Obstacles((await map).Solid));
        _roads = Task.Run(async () =>
        {
            var town = await map;
            return new PoliceRoads(town.Roads!, town.Station!, await solid);
        });
        _van = Task.Run(async () => new VanRoads((await map).Roads!, await solid));
        _picture = Task.Run(async () =>
        {
            // A few processors: the game is starting meanwhile.
            var workers = Math.Clamp(Environment.ProcessorCount / 4, 1, 4);
            return AerialView.Pack(AerialView.Take(await map, workers), AerialView.Size, workers);
        });
    }
}
