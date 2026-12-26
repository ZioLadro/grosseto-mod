using GrossetoMod.Core.Pets;
using S1API.Internal.Abstraction;
using S1API.Saveables;

namespace GrossetoMod.Game;

/// <summary>S1API creates one instance for the whole session and fills the field from the save.</summary>
public sealed class PetsSave : Saveable
{
    private static PetsSave? _instance;

    [SaveableField("grossetomod_pets")]
    private PetsState _state = new();

    public PetsSave() => _instance = this;

    internal static PetsState State => (_instance ??= new PetsSave())._state ??= new PetsState();

    /// <summary>Before each load: a save without our file must not inherit the previous one's cats.</summary>
    internal static void Reset()
    {
        if (_instance != null) _instance._state = new PetsState();
    }
}
