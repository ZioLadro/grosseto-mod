using S1API.Internal.Abstraction;
using S1API.Saveables;

namespace GrossetoMod.Game;

public sealed class RoomsState
{
    public int Version { get; set; } = 1;
    /// <summary>See <see cref="Core.Homes.RoomLooks"/>.</summary>
    public Dictionary<string, string> Looks { get; set; } = new();
}

/// <summary>How the rooms look. S1API creates one instance for the whole session and fills the field from the save.</summary>
public sealed class RoomsSave : Saveable
{
    private static RoomsSave? _instance;

    [SaveableField("grossetomod_rooms")]
    private RoomsState _state = new();

    public RoomsSave() => _instance = this;

    internal static Dictionary<string, string> Looks
    {
        get
        {
            var state = (_instance ??= new RoomsSave())._state ??= new RoomsState();
            return state.Looks ??= new Dictionary<string, string>();
        }
    }

    /// <summary>Before each load: a save without our file must not inherit the previous one's rooms.</summary>
    internal static void Reset()
    {
        if (_instance != null) _instance._state = new RoomsState();
    }
}
