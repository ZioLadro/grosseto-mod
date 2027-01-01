using GrossetoMod.Core.Driver;
using S1API.Internal.Abstraction;
using S1API.Saveables;

namespace GrossetoMod.Game;

/// <summary>S1API creates one instance for the whole session and fills the field from the save.</summary>
public sealed class DriverSave : Saveable
{
    private static DriverSave? _instance;

    [SaveableField("grossetomod_driver")]
    private DriverState _state = new();

    public DriverSave() => _instance = this;

    internal static DriverState State => (_instance ??= new DriverSave())._state ??= new DriverState();

    /// <summary>Before each load: a save without our file must not inherit the previous one's van.</summary>
    internal static void Reset()
    {
        if (_instance != null) _instance._state = new DriverState();
    }
}
