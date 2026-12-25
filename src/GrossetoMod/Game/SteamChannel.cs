using System.Runtime.InteropServices;
using Il2CppInterop.Runtime.InteropTypes.Arrays;
using Il2CppSteamworks;

namespace GrossetoMod.Game;

/// <summary>Raw bytes between Steam users, on a channel of our own so the game's traffic is untouched.</summary>
internal static class SteamChannel
{
    private const int Channel = 0x4752; // "GR"
    private const int SendReliable = 8; // k_nSteamNetworkingSend_Reliable
    private const int BatchSize = 16;

    public static ulong LocalId => SteamUser.GetSteamID().m_SteamID;

    public static ulong LobbyOwner(ulong lobbyId) =>
        SteamMatchmaking.GetLobbyOwner(new CSteamID { m_SteamID = lobbyId }).m_SteamID;

    public static string NameOf(ulong id) => SteamFriends.GetFriendPersonaName(new CSteamID { m_SteamID = id });

    public static bool Send(ulong to, byte[] data)
    {
        var identity = new SteamNetworkingIdentity();
        identity.SetSteamID64(to);
        var handle = GCHandle.Alloc(data, GCHandleType.Pinned);
        try
        {
            var result = SteamNetworkingMessages.SendMessageToUser(
                ref identity, handle.AddrOfPinnedObject(), (uint)data.Length, SendReliable, Channel);
            return result == EResult.k_EResultOK;
        }
        finally
        {
            handle.Free();
        }
    }

    public static unsafe List<(ulong sender, byte[] data)> Receive(int maxSize)
    {
        var received = new List<(ulong, byte[])>();
        var pointers = new Il2CppStructArray<IntPtr>(BatchSize);
        var count = SteamNetworkingMessages.ReceiveMessagesOnChannel(Channel, pointers, BatchSize);
        for (var i = 0; i < count; i++)
        {
            try
            {
                var message = *(SteamNetworkingMessage_t*)pointers[i];
                if (message.m_cbSize <= 0 || message.m_cbSize > maxSize) continue;
                var data = new byte[message.m_cbSize];
                Marshal.Copy(message.m_pData, data, 0, data.Length);
                received.Add((message.m_identityPeer.GetSteamID64(), data));
            }
            finally
            {
                SteamNetworkingMessage_t.Release(pointers[i]);
            }
        }
        return received;
    }
}
