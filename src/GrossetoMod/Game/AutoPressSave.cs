using GrossetoMod.Core.Hash;
using S1API.Internal.Abstraction;
using S1API.Saveables;

namespace GrossetoMod.Game;

public sealed class AutoPressState
{
    /// <summary>By the id of the placed object.</summary>
    public Dictionary<string, AutoPress> Presses { get; set; } = new();
}

/// <summary>S1API creates one instance for the whole session and fills the field from the save.</summary>
public sealed class AutoPressSave : Saveable
{
    private static AutoPressSave? _instance;

    [SaveableField("grossetomod_autopress")]
    private AutoPressState _state = new();

    public AutoPressSave() => _instance = this;

    internal static AutoPressState State => (_instance ??= new AutoPressSave())._state ??= new AutoPressState();

    /// <summary>Before each load: a save without our file must not inherit the previous one's presses.</summary>
    internal static void Reset()
    {
        if (_instance != null) _instance._state = new AutoPressState();
    }
}
