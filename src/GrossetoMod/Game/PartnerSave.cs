using GrossetoMod.Core.Clients;
using S1API.Internal.Abstraction;
using S1API.Saveables;

namespace GrossetoMod.Game;

/// <summary>S1API creates one instance for the whole session and fills the field from the save.</summary>
public sealed class PartnerSave : Saveable
{
    private static PartnerSave? _instance;

    [SaveableField("grossetomod_partner")]
    private PartnerState _state = new();

    public PartnerSave() => _instance = this;

    internal static PartnerState State => (_instance ??= new PartnerSave())._state ??= new PartnerState();

    /// <summary>Before each load: a save without our file must not inherit the previous one's dealer.</summary>
    internal static void Reset()
    {
        if (_instance != null) _instance._state = new PartnerState();
    }
}
