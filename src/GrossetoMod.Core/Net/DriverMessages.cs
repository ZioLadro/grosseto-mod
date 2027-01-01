using System.Text.Json;

namespace GrossetoMod.Core.Net;

/// <summary>Host to the others: which van it is, and what can be asked of the driver. The question has no content.</summary>
public sealed class DriverNews
{
    /// <summary>The van among the objects of the network. -1 when there is none.</summary>
    public int Van { get; set; } = -1;
    /// <summary>It is somewhere in the world, not only on its way.</summary>
    public bool Seen { get; set; }
    /// <summary>It stands at a dock: its doors are open and anybody can use it.</summary>
    public bool Open { get; set; }
    public bool CanCall { get; set; }
    public bool CanSend { get; set; }
    public bool CanDismiss { get; set; }
    public bool CanTell { get; set; }

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out DriverNews news)
    {
        var read = Json.Read<DriverNews>(data);
        news = read ?? new DriverNews();
        return read != null && read.Van is >= -1 and <= ushort.MaxValue;
    }
}
