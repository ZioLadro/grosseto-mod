using GrossetoMod.Core.Map;

namespace GrossetoMod.Game;

/// <summary>The shapes of the town, worked out once in the background and the same for the whole session. Touches nothing of the game.</summary>
internal static class TownPlan
{
    private static Task<MapMesh>? _map;

    public static string Layout { get; private set; } = "";

    /// <summary>Waits, if it is not ready yet.</summary>
    public static MapMesh Map => (_map ?? throw new InvalidOperationException("the town has no plan")).GetAwaiter().GetResult();

    public static void Start(string layout)
    {
        Layout = layout;
        _map = Task.Run(() => OldTown.Build(layout));
    }
}
