using GrossetoMod.Core.Graffiti;
using S1API.Internal.Abstraction;
using S1API.Saveables;

namespace GrossetoMod.Game;

/// <summary>S1API creates one instance for the whole session and fills the field from the save.</summary>
public sealed class MuralSave : Saveable
{
    private static MuralSave? _instance;

    [SaveableField("grossetomod_murals")]
    private MuralState _state = new();

    public MuralSave() => _instance = this;

    internal static MuralState State => (_instance ??= new MuralSave())._state ??= new MuralState();

    /// <summary>Before each load: a save without our file must not inherit the previous one's order.</summary>
    internal static void Reset()
    {
        if (_instance != null) _instance._state = new MuralState();
    }
}
