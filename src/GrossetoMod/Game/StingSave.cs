using GrossetoMod.Core.Sting;
using S1API.Internal.Abstraction;
using S1API.Saveables;

namespace GrossetoMod.Game;

/// <summary>S1API creates one instance for the whole session and fills the field from the save.</summary>
public sealed class StingSave : Saveable
{
    private static StingSave? _instance;

    [SaveableField("grossetomod_sting")]
    private StingState _state = new();

    public StingSave() => _instance = this;

    internal static StingState State => (_instance ??= new StingSave())._state ??= new StingState();

    /// <summary>Before each load: a save without our file must not inherit the previous one's raid.</summary>
    internal static void Reset()
    {
        if (_instance != null) _instance._state = new StingState();
    }
}
