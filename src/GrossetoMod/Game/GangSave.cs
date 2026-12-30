using GrossetoMod.Core.Gang;
using S1API.Internal.Abstraction;
using S1API.Saveables;

namespace GrossetoMod.Game;

/// <summary>S1API creates one instance for the whole session and fills the field from the save.</summary>
public sealed class GangSave : Saveable
{
    private static GangSave? _instance;

    [SaveableField("grossetomod_gang")]
    private GangState _state = new();

    public GangSave() => _instance = this;

    internal static GangState State => (_instance ??= new GangSave())._state ??= new GangState();

    /// <summary>Before each load: a save without our file must not inherit the previous one's war.</summary>
    internal static void Reset()
    {
        if (_instance != null) _instance._state = new GangState();
    }
}
