using GrossetoMod.Core.Sting;
using S1API.Internal.Abstraction;
using S1API.Saveables;

namespace GrossetoMod.Game;

/// <summary>S1API creates one instance for the whole session and fills the field from the save.</summary>
public sealed class StrangerSave : Saveable
{
    private static StrangerSave? _instance;

    [SaveableField("grossetomod_stranger")]
    private StrangerState _state = new();

    public StrangerSave() => _instance = this;

    internal static StrangerState State => (_instance ??= new StrangerSave())._state ??= new StrangerState();

    /// <summary>Before each load: a save without our file must not inherit the previous one's.</summary>
    internal static void Reset()
    {
        if (_instance != null) _instance._state = new StrangerState();
    }
}
