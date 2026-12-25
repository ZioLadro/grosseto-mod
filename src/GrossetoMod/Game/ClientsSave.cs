using GrossetoMod.Core.Clients;
using S1API.Internal.Abstraction;
using S1API.Saveables;

namespace GrossetoMod.Game;

/// <summary>S1API creates one instance for the whole session and fills the field from the save.</summary>
public sealed class ClientsSave : Saveable
{
    private static ClientsSave? _instance;

    [SaveableField("grossetomod_clients")]
    private ClientsState _state = new();

    public ClientsSave() => _instance = this;

    internal static ClientsState State => (_instance ??= new ClientsSave())._state ??= new ClientsState();

    /// <summary>Before each load: a save without our file must not inherit the previous one's visits.</summary>
    internal static void Reset()
    {
        if (_instance != null) _instance._state = new ClientsState();
    }
}
