using GrossetoMod.Core.Localization;
using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;
using GrossetoMod.Game;
using MelonLoader;

namespace GrossetoMod;

/// <summary>Knows who is host and which lobby members run the same mod.</summary>
internal sealed class Session
{
    private const double MemberRefreshSeconds = 1;

    private readonly MelonLogger.Instance _log;
    private readonly Localizer _texts;
    private readonly PeerTracker _peers;
    private double _nextRefresh;
    private ulong _hostId;
    private bool _warnedPlatform;
    private bool _broken;

    /// <summary>Everything but the handshake, only from players with the same mod: sender, type, payload.</summary>
    public event Action<ulong, MessageType, byte[]>? Received;

    public ulong HostId => _hostId;

    public bool HasReadyPeers => _peers.Peers.Any(p => p.Status == PeerStatus.Ready);

    public bool IsReady(ulong id) => _peers.Get(id) is { Status: PeerStatus.Ready };

    public void Send(ulong to, MessageType type, byte[] payload)
    {
        if (!_broken && !SteamChannel.Send(to, Envelope.Encode(type, payload))) _log.Warning($"A co-op message ({type}) could not be sent.");
    }

    public Session(MelonLogger.Instance log, Localizer texts, Func<ModuleId> localModules)
    {
        _log = log;
        _texts = texts;
        _peers = new PeerTracker(BuildInfo.Version, localModules, SendHello, OnPeerChanged);
    }

    public ModuleId AllowedModules(ModuleId local) =>
        SessionPolicy.AllowedModules(GameApi.Role, local, _peers.Get(_hostId));

    public void Update()
    {
        if (_broken) return;
        try
        {
            if (!GameApi.InLobby)
            {
                _peers.Clear();
                _hostId = 0;
                _nextRefresh = 0;
                return;
            }
            var now = Environment.TickCount64 / 1000.0;
            if (now >= _nextRefresh)
            {
                _nextRefresh = now + MemberRefreshSeconds;
                RefreshMembers(now);
            }
            foreach (var (sender, data) in SteamChannel.Receive(Envelope.MaxSize)) Handle(sender, data, now);
            _peers.Tick(now);
        }
        catch (Exception e)
        {
            // Without the channel a client keeps every module off, a host carries on alone.
            _broken = true;
            _peers.Clear();
            _log.Error($"Co-op channel disabled until the game restarts: {e}");
        }
    }

    /// <summary>To every player with the same mod.</summary>
    public void SendToAll(MessageType type, byte[] payload)
    {
        foreach (var peer in _peers.Peers.Where(p => p.Status == PeerStatus.Ready).ToList()) Send(peer.Id, type, payload);
    }

    private void RefreshMembers(double now)
    {
        var me = SteamChannel.LocalId;
        var others = new List<ulong>();
        foreach (var raw in GameApi.LobbyMemberIds())
        {
            if (ulong.TryParse(raw, out var id))
            {
                if (id != me && id != 0) others.Add(id);
            }
            else if (!_warnedPlatform)
            {
                _warnedPlatform = true;
                _log.Warning("A lobby member is not on Steam: the mod cannot talk to them.");
            }
        }
        _hostId = SteamChannel.LobbyOwner(GameApi.LobbyId);
        _peers.SetMembers(others, now);
    }

    private void Handle(ulong sender, byte[] data, double now)
    {
        if (!Envelope.TryDecode(data, out var protocol, out var type, out var payload)) return;
        if (type == MessageType.Hello && Hello.TryDecode(payload, out var hello))
            _peers.Receive(sender, protocol, hello!, now);
        else if (type != MessageType.Hello && IsReady(sender)) Received?.Invoke(sender, type, payload);
    }

    private void SendHello(ulong to, Hello hello)
    {
        if (!SteamChannel.Send(to, Envelope.Encode(MessageType.Hello, hello.Encode())))
            _log.Warning("A co-op message could not be sent; it will be retried.");
    }

    private void OnPeerChanged(Peer peer)
    {
        var key = peer.Status switch
        {
            PeerStatus.Ready => "peer.ready",
            PeerStatus.VersionMismatch => "peer.mismatch",
            _ => "peer.silent",
        };
        var text = _texts.Get(key, SteamChannel.NameOf(peer.Id), peer.ModVersion);
        if (peer.Status == PeerStatus.Ready) _log.Msg(text);
        else _log.Warning(text);
        GameApi.Notify(text);
    }
}
