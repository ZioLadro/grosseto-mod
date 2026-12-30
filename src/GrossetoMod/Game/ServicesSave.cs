using S1API.Internal.Abstraction;
using S1API.Saveables;

namespace GrossetoMod.Game;

public sealed class ServicesState
{
    public int Version { get; set; } = 1;
    /// <summary>The day on which the pawnbroker threw somebody out, or null.</summary>
    public int? AngryDay { get; set; }
}

/// <summary>S1API creates one instance for the whole session and fills the field from the save. Everything else the services change is saved by the game.</summary>
public sealed class ServicesSave : Saveable
{
    private static ServicesSave? _instance;

    [SaveableField("grossetomod_services")]
    private ServicesState _state = new();

    public ServicesSave() => _instance = this;

    internal static ServicesState State => (_instance ??= new ServicesSave())._state ??= new ServicesState();

    /// <summary>Before each load: a save without our file must not inherit the previous one's quarrel.</summary>
    internal static void Reset()
    {
        if (_instance != null) _instance._state = new ServicesState();
    }
}
