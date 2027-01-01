using System.Text.Json;

namespace GrossetoMod.Core.Net;

/// <summary>
/// A player to the host: how much is left in my phone, which only the host can save. Without a charge: how much did I have?
/// Host to that player: the answer.
/// </summary>
public sealed class BatteryNews
{
    /// <summary>0 to 1.</summary>
    public double? Charge { get; set; }

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out BatteryNews news)
    {
        var read = Json.Read<BatteryNews>(data);
        news = read ?? new BatteryNews();
        return read != null && read.Charge is null or >= 0 and <= 1;
    }
}
