using S1API.Internal.Abstraction;
using S1API.Saveables;

namespace GrossetoMod.Game;

public sealed class LitterState
{
    public int Version { get; set; } = 1;
    /// <summary>The streets have had their first rubbish. The pieces themselves are in the game's own file.</summary>
    public bool Begun { get; set; }
}

/// <summary>Whether the streets have ever been dirty. S1API creates one instance for the whole session and fills the field from the save.</summary>
public sealed class LitterSave : Saveable
{
    private static LitterSave? _instance;

    [SaveableField("grossetomod_litter")]
    private LitterState _state = new();

    public LitterSave() => _instance = this;

    internal static LitterState State => (_instance ??= new LitterSave())._state ??= new LitterState();

    /// <summary>Before each load: a save without our file must not inherit the previous one's streets.</summary>
    internal static void Reset()
    {
        if (_instance != null) _instance._state = new LitterState();
    }
}
