namespace GrossetoMod.Core.Net;

public enum MessageType : byte
{
    Hello = 1,
    /// <summary>Player to host: send me what my phone must show. Repeated, so it also says "still here".</summary>
    AskPhone = 2,
    Phone = 3,
    // 4 was a sale at the player's door, up to 0.43.0.
    Raid = 5,
    Pets = 6,
    PetAct = 7,
    PetWarning = 8,
    FlatAsk = 9,
    FlatNews = 10,
    HashAsk = 11,
    HashNews = 12,
    PressAct = 13,
    Presses = 14,
    MarketAsk = 15,
    Market = 16,
    GangAsk = 17,
    Gang = 18,
    MuralAsk = 19,
    Mural = 20,
    AttentionAsk = 21,
    Attention = 22,
    StrangerAsk = 23,
    Stranger = 24,
    PillAsk = 25,
    PillNews = 26,
    TutorialAsk = 27,
    TutorialNews = 28,
    StreetAsk = 29,
    StreetNews = 30,
    ExportAsk = 31,
    Export = 32,
    DriverAsk = 33,
    Driver = 34,
    BatteryAsk = 35,
    Battery = 36,
}

/// <summary>Outer frame of every mod message: "GR", protocol version, type, payload.</summary>
public static class Envelope
{
    public const byte ProtocolVersion = 1;
    public const int MaxSize = 64 * 1024;
    private const int HeaderSize = 4;

    public static byte[] Encode(MessageType type, byte[] payload)
    {
        if (payload.Length + HeaderSize > MaxSize)
            throw new ArgumentException("Payload too large", nameof(payload));
        var data = new byte[HeaderSize + payload.Length];
        data[0] = (byte)'G';
        data[1] = (byte)'R';
        data[2] = ProtocolVersion;
        data[3] = (byte)type;
        payload.CopyTo(data, HeaderSize);
        return data;
    }

    /// <summary>Data comes from other machines: false for anything that is not ours.</summary>
    public static bool TryDecode(byte[] data, out byte protocol, out MessageType type, out byte[] payload)
    {
        protocol = 0;
        type = 0;
        payload = Array.Empty<byte>();
        if (data.Length < HeaderSize || data.Length > MaxSize || data[0] != 'G' || data[1] != 'R')
            return false;
        protocol = data[2];
        type = (MessageType)data[3];
        payload = data[HeaderSize..];
        return true;
    }
}
