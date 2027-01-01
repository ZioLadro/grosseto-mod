namespace GrossetoMod.Core.Modules;

/// <summary>Bit flags, sent over the network: never renumber.</summary>
[Flags]
public enum ModuleId : uint
{
    None = 0,
    Map = 1,
    Clients = 2,
    PoliceSting = 4,
    Pets = 8,
    VideoPoker = 16,
    Hash = 32,
    Shops = 64,
    Police = 128,
    Dealer = 256,
    Supplier = 512,
    Business = 1024,
    Gang = 2048,
    Graffiti = 4096,
    Services = 8192,
    Renovation = 16384,
    Surgeon = 32768,
    // From here on in the second half of Net.Hello.
    Attention = 65536,
    Undercover = 131072,
    Pills = 262144,
    Heroin = 524288,
    Bags = 1048576,
    Vacuum = 2097152,
    Smg = 4194304,
    Tutorials = 8388608,
    Streets = 16777216,
    Export = 33554432,
    Driver = 67108864,
    Battery = 134217728,
}

public interface IGameModule
{
    ModuleId Id { get; }

    /// <summary>A save is loaded and the module may touch the world.</summary>
    void OnStart();

    void OnUpdate();

    /// <summary>The save is closing, or the module is being switched off.</summary>
    void OnStop();
}
