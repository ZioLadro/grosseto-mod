using GrossetoMod.Core.Shops;
using S1API.Internal.Abstraction;
using S1API.Saveables;

namespace GrossetoMod.Game;

/// <summary>S1API creates one instance for the whole session and fills the field from the save.</summary>
public sealed class MarketSave : Saveable
{
    private static MarketSave? _instance;

    [SaveableField("grossetomod_market")]
    private MarketState _state = new();

    public MarketSave() => _instance = this;

    internal static MarketState State => (_instance ??= new MarketSave())._state ??= new MarketState();

    /// <summary>Before each load: a save without our file must not inherit the previous one's goods.</summary>
    internal static void Reset()
    {
        if (_instance != null) _instance._state = new MarketState();
    }
}
