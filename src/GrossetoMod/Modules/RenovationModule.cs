using GrossetoMod.Core.Modules;
using MelonLoader;

namespace GrossetoMod.Modules;

/// <summary>The catalogue of walls, floors and lamps. With the module off nothing new is sold; what is already paid for stays, see <see cref="EstateDesk"/>.</summary>
internal sealed class RenovationModule : IGameModule
{
    private readonly MelonLogger.Instance _log;

    public RenovationModule(MelonLogger.Instance log) => _log = log;

    public ModuleId Id => ModuleId.Renovation;

    public bool Open { get; private set; }

    public void OnStart()
    {
        Open = true;
        _log.Msg("Module Renovation: started");
    }

    public void OnUpdate() { }

    public void OnStop()
    {
        Open = false;
        _log.Msg("Module Renovation: stopped");
    }
}
