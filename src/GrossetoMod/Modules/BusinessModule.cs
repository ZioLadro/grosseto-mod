using GrossetoMod.Core.Modules;
using GrossetoMod.Game;
using MelonLoader;

namespace GrossetoMod.Modules;

/// <summary>
/// The businesses for sale and the cash machine. With the module off nothing new is sold and the machine is gone; what
/// is already owned goes on, see <see cref="EstateDesk"/>.
/// </summary>
internal sealed class BusinessModule : IGameModule
{
    private readonly MelonLogger.Instance _log;

    public BusinessModule(MelonLogger.Instance log) => _log = log;

    public ModuleId Id => ModuleId.Business;

    public bool Open { get; private set; }

    public void OnStart()
    {
        Open = true;
        _log.Msg("Module Business: started");
    }

    public void OnUpdate() { }

    public void OnStop()
    {
        Open = false;
        if (GameApi.InGame) TownAtm.Show(false);
        _log.Msg("Module Business: stopped");
    }
}
