using GrossetoMod.Core.Modules;
using MelonLoader;

namespace GrossetoMod.Modules;

/// <summary>Stands in for a module until its phase. Only logs, so switching can be checked.</summary>
internal sealed class PlaceholderModule : IGameModule
{
    private readonly MelonLogger.Instance _log;

    public PlaceholderModule(ModuleId id, MelonLogger.Instance log)
    {
        Id = id;
        _log = log;
    }

    public ModuleId Id { get; }
    public void OnStart() => _log.Msg($"Module {Id}: started (empty)");
    public void OnUpdate() { }
    public void OnStop() => _log.Msg($"Module {Id}: stopped");
}
