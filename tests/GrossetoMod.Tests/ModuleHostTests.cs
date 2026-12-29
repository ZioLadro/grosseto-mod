using GrossetoMod.Core.Modules;

public static class ModuleHostTests
{
    private sealed class Fake : IGameModule
    {
        public Fake(ModuleId id) => Id = id;
        public ModuleId Id { get; }
        public int Starts, Updates, Stops;
        public bool ThrowOnStart, ThrowOnUpdate, ThrowOnStop;
        public void OnStart() { Starts++; if (ThrowOnStart) throw new Exception("start"); }
        public void OnUpdate() { Updates++; if (ThrowOnUpdate) throw new Exception("update"); }
        public void OnStop() { Stops++; if (ThrowOnStop) throw new Exception("stop"); }
    }

    private static (ModuleHost host, Fake pets, Fake poker, List<string> errors) Create()
    {
        var errors = new List<string>();
        var host = new ModuleHost((id, phase, _) => errors.Add($"{id}:{phase}"));
        var pets = new Fake(ModuleId.Pets);
        var poker = new Fake(ModuleId.VideoPoker);
        host.Register(pets);
        host.Register(poker);
        return (host, pets, poker, errors);
    }

    public static void AModuleStopsWithTheOneItNeeds()
    {
        var host = new ModuleHost((_, _, _) => { });
        host.Register(new Fake(ModuleId.Map));
        host.Register(new Fake(ModuleId.Clients), ModuleId.Map);
        host.Apply(ModuleId.Clients);
        Check.Equal(ModuleId.None, host.Running);
        host.Apply(ModuleId.Clients | ModuleId.Map);
        Check.Equal(ModuleId.Clients | ModuleId.Map, host.Running);
        host.Apply(ModuleId.Clients);
        Check.Equal(ModuleId.None, host.Running);
    }

    public static void OnlyAllowedModulesRun()
    {
        var (host, pets, poker, _) = Create();
        host.Apply(ModuleId.Pets);
        host.Update();
        Check.Equal(1, pets.Updates);
        Check.Equal(0, poker.Starts);
        host.Apply(ModuleId.VideoPoker);
        Check.Equal(1, pets.Stops);
        Check.Equal(ModuleId.VideoPoker, host.Running);
    }

    public static void ApplyTwiceStartsOnce()
    {
        var (host, pets, _, _) = Create();
        host.Apply(ModuleId.Pets);
        host.Apply(ModuleId.Pets);
        Check.Equal(1, pets.Starts);
    }

    public static void FailingModuleStopsAndOthersContinue()
    {
        var (host, pets, poker, errors) = Create();
        pets.ThrowOnUpdate = true;
        host.Apply(host.Registered);
        host.Update();
        host.Update();
        host.Apply(host.Registered);
        Check.Equal(1, pets.Updates);
        Check.Equal(1, pets.Stops);
        Check.Equal(1, pets.Starts);
        Check.Equal(2, poker.Updates);
        Check.Equal("Pets:update", string.Join(",", errors));
    }

    public static void FailureInStartAndStopDoesNotEscape()
    {
        var (host, pets, _, errors) = Create();
        pets.ThrowOnStart = pets.ThrowOnStop = true;
        host.Apply(host.Registered);
        Check.Equal(ModuleId.VideoPoker, host.Running);
        Check.Equal("Pets:start,Pets:stop", string.Join(",", errors));
    }

    public static void ShutdownGivesFailedModulesAnotherChance()
    {
        var (host, pets, _, _) = Create();
        pets.ThrowOnStart = true;
        host.Apply(host.Registered);
        host.Shutdown();
        pets.ThrowOnStart = false;
        host.Apply(host.Registered);
        Check.Equal(host.Registered, host.Running);
    }
}
