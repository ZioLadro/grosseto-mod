namespace GrossetoMod.Core.Modules;

/// <summary>
/// Runs the modules and isolates them: one that throws is switched off until the
/// next save load, the others keep going.
/// </summary>
public sealed class ModuleHost
{
    private sealed class Slot
    {
        public Slot(IGameModule module, ModuleId needs) => (Module, Needs) = (module, needs);
        public IGameModule Module { get; }
        public ModuleId Needs { get; }
        public bool Running;
        public bool Failed;
    }

    private readonly List<Slot> _slots = new();
    private readonly Action<ModuleId, string, Exception> _onError;

    public ModuleHost(Action<ModuleId, string, Exception> onError) => _onError = onError;

    public ModuleId Registered { get; private set; }

    public ModuleId Running
    {
        get
        {
            var mask = ModuleId.None;
            foreach (var slot in _slots)
                if (slot.Running) mask |= slot.Module.Id;
            return mask;
        }
    }

    /// <param name="needs">Modules registered before this one, without which it stays off.</param>
    public void Register(IGameModule module, ModuleId needs = ModuleId.None)
    {
        if ((Registered & module.Id) != 0)
            throw new ArgumentException($"Module {module.Id} is already registered");
        Registered |= module.Id;
        _slots.Add(new Slot(module, needs));
    }

    /// <summary>Starts and stops modules so that exactly the allowed ones run (failed ones stay off).</summary>
    public void Apply(ModuleId allowed)
    {
        foreach (var slot in _slots)
        {
            var wanted = (allowed & slot.Module.Id) != 0 && !slot.Failed && (Running & slot.Needs) == slot.Needs;
            if (wanted && !slot.Running)
            {
                slot.Running = true;
                Guard(slot, "start", slot.Module.OnStart);
            }
            else if (!wanted && slot.Running)
            {
                slot.Running = false;
                Guard(slot, "stop", slot.Module.OnStop);
            }
        }
    }

    public void Update()
    {
        foreach (var slot in _slots)
            if (slot.Running) Guard(slot, "update", slot.Module.OnUpdate);
    }

    /// <summary>Stops everything and forgets failures, ready for the next save.</summary>
    public void Shutdown()
    {
        Apply(ModuleId.None);
        foreach (var slot in _slots) slot.Failed = false;
    }

    private void Guard(Slot slot, string phase, Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            slot.Failed = true;
            _onError(slot.Module.Id, phase, e);
            if (!slot.Running) return;
            slot.Running = false;
            Guard(slot, "stop", slot.Module.OnStop);
        }
    }
}
