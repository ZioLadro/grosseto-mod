using GrossetoMod.Core.Police;
using S1API.Internal.Abstraction;
using S1API.Saveables;

namespace GrossetoMod.Game;

/// <summary>What the police think of the player's places. S1API creates one instance for the whole session and fills the field from the save.</summary>
public sealed class AttentionSave : Saveable
{
    private static AttentionSave? _instance;

    [SaveableField("grossetomod_attention")]
    private AttentionState _state = new();

    public AttentionSave() => _instance = this;

    internal static AttentionState State
    {
        get
        {
            var state = (_instance ??= new AttentionSave())._state ??= new AttentionState();
            state.Places ??= new();
            return state;
        }
    }

    /// <summary>Before each load: a save without our file must not inherit the previous one's.</summary>
    internal static void Reset()
    {
        if (_instance != null) _instance._state = new AttentionState();
    }
}
