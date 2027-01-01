using GrossetoMod.Core.Phone;
using S1API.Internal.Abstraction;
using S1API.Saveables;

namespace GrossetoMod.Game;

/// <summary>S1API creates one instance for the whole session and fills the field from the save.</summary>
public sealed class BatterySave : Saveable
{
    private static BatterySave? _instance;

    [SaveableField("grossetomod_battery")]
    private BatteryState _state = new();

    public BatterySave() => _instance = this;

    internal static BatteryState State
    {
        get
        {
            var state = (_instance ??= new BatterySave())._state ??= new BatteryState();
            state.Charges ??= new();
            return state;
        }
    }

    /// <summary>Before each load: a save without our file must not inherit the previous one's.</summary>
    internal static void Reset()
    {
        if (_instance != null) _instance._state = new BatteryState();
    }
}
