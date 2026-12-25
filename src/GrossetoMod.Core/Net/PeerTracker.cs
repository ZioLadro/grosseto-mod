using GrossetoMod.Core.Modules;

namespace GrossetoMod.Core.Net;

public enum PeerStatus
{
    Waiting,
    Ready,
    VersionMismatch,
    /// <summary>No answer for a while: probably does not have the mod.</summary>
    Silent,
}

public sealed class Peer
{
    internal Peer(ulong id, double now) { Id = id; FirstSeen = now; }

    public ulong Id { get; }
    public PeerStatus Status { get; internal set; }
    public string ModVersion { get; internal set; } = "?";
    public ModuleId Modules { get; internal set; }
    internal double FirstSeen;
    internal double LastSent = double.NegativeInfinity;
    internal bool GotTheirs;
    internal bool TheyGotOurs;
}

/// <summary>
/// Handshake with the other lobby members. Both sides keep sending Hello until each
/// knows the other has received it. Sending first on both sides also opens the Steam
/// session, so no session-request callback is needed.
/// </summary>
public sealed class PeerTracker
{
    public const double ResendSeconds = 2;
    public const double SilentAfterSeconds = 30;

    private readonly string _modVersion;
    private readonly Func<ModuleId> _localModules;
    private readonly Action<ulong, Hello> _send;
    private readonly Action<Peer> _statusChanged;
    private readonly Dictionary<ulong, Peer> _peers = new();

    public PeerTracker(string modVersion, Func<ModuleId> localModules, Action<ulong, Hello> send, Action<Peer> statusChanged)
    {
        _modVersion = modVersion;
        _localModules = localModules;
        _send = send;
        _statusChanged = statusChanged;
    }

    public IReadOnlyCollection<Peer> Peers => _peers.Values;

    public Peer? Get(ulong id) => _peers.TryGetValue(id, out var peer) ? peer : null;

    public void SetMembers(IReadOnlyCollection<ulong> others, double now)
    {
        foreach (var gone in _peers.Keys.Where(id => !others.Contains(id)).ToList()) _peers.Remove(gone);
        foreach (var id in others)
            if (!_peers.ContainsKey(id)) _peers[id] = new Peer(id, now);
    }

    public void Clear() => _peers.Clear();

    public void Tick(double now)
    {
        foreach (var peer in _peers.Values.ToList())
        {
            if (peer.Status == PeerStatus.Waiting && now - peer.FirstSeen >= SilentAfterSeconds)
                SetStatus(peer, PeerStatus.Silent);
            if ((!peer.GotTheirs || !peer.TheyGotOurs) && now - peer.LastSent >= ResendSeconds)
                SendTo(peer, now);
        }
    }

    /// <summary>Ignores senders that are not in the lobby.</summary>
    public void Receive(ulong sender, byte protocol, Hello hello, double now)
    {
        if (Get(sender) is not { } peer) return;
        peer.GotTheirs = true;
        peer.TheyGotOurs = hello.Received;
        peer.ModVersion = hello.ModVersion;
        peer.Modules = hello.Modules;
        var matches = protocol == Envelope.ProtocolVersion && hello.ModVersion == _modVersion;
        SetStatus(peer, matches ? PeerStatus.Ready : PeerStatus.VersionMismatch);
        // Answer only a Hello that lacks the confirmation, or the two sides would ping-pong forever.
        if (!hello.Received) SendTo(peer, now);
    }

    private void SendTo(Peer peer, double now)
    {
        peer.LastSent = now;
        _send(peer.Id, new Hello(_modVersion, _localModules(), peer.GotTheirs));
    }

    private void SetStatus(Peer peer, PeerStatus status)
    {
        if (peer.Status == status) return;
        peer.Status = status;
        _statusChanged(peer);
    }
}
