using GrossetoMod.Core.Modules;

namespace GrossetoMod.Core.Net;

public enum SessionRole { SinglePlayer, Host, Client }

public static class SessionPolicy
{
    /// <summary>
    /// The host decides. A client runs only what the host runs too, and nothing
    /// until the host has answered with the same version.
    /// </summary>
    public static ModuleId AllowedModules(SessionRole role, ModuleId local, Peer? host)
    {
        if (role != SessionRole.Client) return local;
        return host is { Status: PeerStatus.Ready } ? local & host.Modules : ModuleId.None;
    }
}
