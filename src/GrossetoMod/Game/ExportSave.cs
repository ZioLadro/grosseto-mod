using GrossetoMod.Core.Export;
using S1API.Internal.Abstraction;
using S1API.Saveables;

namespace GrossetoMod.Game;

/// <summary>S1API creates one instance for the whole session and fills the field from the save.</summary>
public sealed class ExportSave : Saveable
{
    private static ExportSave? _instance;

    [SaveableField("grossetomod_export")]
    private ExportState _state = new();

    public ExportSave() => _instance = this;

    internal static ExportState State => (_instance ??= new ExportSave())._state ??= new ExportState();

    /// <summary>Before each load: a save without our file must not inherit the previous one's load.</summary>
    internal static void Reset()
    {
        if (_instance != null) _instance._state = new ExportState();
    }
}
