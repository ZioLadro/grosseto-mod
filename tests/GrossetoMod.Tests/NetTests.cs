using GrossetoMod.Core.Modules;
using GrossetoMod.Core.Net;

public static class NetTests
{
    private const ModuleId All = (ModuleId)31;

    /// <summary>Two trackers joined by a queue, optionally losing messages.</summary>
    private sealed class Wire
    {
        public readonly PeerTracker Host, Client;
        public readonly Queue<(ulong to, ulong from, Hello hello)> Queue = new();
        public int Sent;
        public double Now;

        public Wire(string hostVersion = "1", string clientVersion = "1", ModuleId hostModules = All)
        {
            Host = new PeerTracker(hostVersion, () => hostModules, (to, h) => Send(to, 1, h), _ => { });
            Client = new PeerTracker(clientVersion, () => All, (to, h) => Send(to, 2, h), _ => { });
            Host.SetMembers(new ulong[] { 2 }, 0);
            Client.SetMembers(new ulong[] { 1 }, 0);
        }

        private void Send(ulong to, ulong from, Hello hello) { Sent++; Queue.Enqueue((to, from, hello)); }

        public void Deliver()
        {
            for (var guard = 0; Queue.Count > 0; guard++)
            {
                Check.True(guard < 50, "endless Hello ping-pong");
                var (to, from, hello) = Queue.Dequeue();
                (to == 1 ? Host : Client).Receive(from, Envelope.ProtocolVersion, hello, Now);
            }
        }

        public void Tick() { Host.Tick(Now); Client.Tick(Now); }
    }

    public static void EnvelopeRoundTrip()
    {
        var data = Envelope.Encode(MessageType.Hello, new byte[] { 7, 8 });
        Check.True(Envelope.TryDecode(data, out var protocol, out var type, out var payload), "decode");
        Check.Equal(Envelope.ProtocolVersion, protocol);
        Check.Equal(MessageType.Hello, type);
        Check.Equal("7,8", string.Join(",", payload));
    }

    public static void GarbageIsRejected()
    {
        foreach (var data in new[] { Array.Empty<byte>(), new byte[] { 71 }, new byte[] { 1, 2, 3, 4, 5 }, new byte[Envelope.MaxSize + 1] })
            Check.True(!Envelope.TryDecode(data, out _, out _, out _), "envelope accepted garbage");
        foreach (var data in new[] { Array.Empty<byte>(), new byte[] { 0, 0, 0, 5, 65 }, new byte[] { 0, 0, 0, 255 } })
            Check.True(!Hello.TryDecode(data, out _), "hello accepted garbage");
    }

    public static void HelloRoundTrip()
    {
        var hello = new Hello("0.1.0", (ModuleId)0x8011, true);
        Check.True(Hello.TryDecode(hello.Encode(), out var copy), "decode");
        Check.Equal(hello, copy);
    }

    public static void HandshakeCompletesThenGoesQuiet()
    {
        var wire = new Wire();
        wire.Tick();
        wire.Deliver();
        wire.Now = 3;
        wire.Tick();
        wire.Deliver();
        Check.Equal(PeerStatus.Ready, wire.Host.Get(2)!.Status);
        Check.Equal(PeerStatus.Ready, wire.Client.Get(1)!.Status);
        var sent = wire.Sent;
        wire.Now = 100;
        wire.Tick();
        Check.Equal(sent, wire.Sent);
    }

    public static void HandshakeSurvivesLostMessages()
    {
        var wire = new Wire();
        wire.Tick();
        wire.Queue.Clear();
        wire.Now = 2;
        wire.Tick();
        wire.Deliver();
        Check.Equal(PeerStatus.Ready, wire.Host.Get(2)!.Status);
        Check.Equal(PeerStatus.Ready, wire.Client.Get(1)!.Status);
    }

    public static void DifferentVersionsAreRefused()
    {
        var wire = new Wire(hostVersion: "1", clientVersion: "2");
        wire.Tick();
        wire.Deliver();
        Check.Equal(PeerStatus.VersionMismatch, wire.Client.Get(1)!.Status);
        Check.Equal(ModuleId.None, SessionPolicy.AllowedModules(SessionRole.Client, All, wire.Client.Get(1)));
    }

    public static void MissingModIsReportedAndLateAnswerRecovers()
    {
        var wire = new Wire { Now = PeerTracker.SilentAfterSeconds };
        wire.Host.Tick(wire.Now);
        wire.Queue.Clear();
        Check.Equal(PeerStatus.Silent, wire.Host.Get(2)!.Status);
        wire.Client.Tick(wire.Now);
        wire.Deliver();
        Check.Equal(PeerStatus.Ready, wire.Host.Get(2)!.Status);
    }

    public static void StrangersAreIgnoredAndRejoinStartsOver()
    {
        var wire = new Wire();
        wire.Host.Receive(99, Envelope.ProtocolVersion, new Hello("1", All, true), 0);
        Check.True(wire.Host.Get(99) is null, "stranger accepted");
        wire.Tick();
        wire.Deliver();
        wire.Host.SetMembers(Array.Empty<ulong>(), 5);
        wire.Host.SetMembers(new ulong[] { 2 }, 6);
        Check.Equal(PeerStatus.Waiting, wire.Host.Get(2)!.Status);
    }

    public static void ClientFollowsHostModules()
    {
        var wire = new Wire(hostModules: ModuleId.Pets);
        Check.Equal(ModuleId.None, SessionPolicy.AllowedModules(SessionRole.Client, All, wire.Client.Get(1)));
        wire.Tick();
        wire.Deliver();
        Check.Equal(ModuleId.Pets, SessionPolicy.AllowedModules(SessionRole.Client, All, wire.Client.Get(1)));
        Check.Equal(All, SessionPolicy.AllowedModules(SessionRole.Host, All, null));
        Check.Equal(All, SessionPolicy.AllowedModules(SessionRole.SinglePlayer, All, null));
    }
}
