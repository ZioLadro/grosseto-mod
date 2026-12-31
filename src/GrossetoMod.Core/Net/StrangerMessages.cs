using System.Text.Json;
using GrossetoMod.Core.Sting;

namespace GrossetoMod.Core.Net;

/// <summary>Host to the others: who is there and what they want. Quantity 0: nobody.</summary>
public sealed class StrangerNews
{
    public int Who { get; set; }
    public bool Police { get; set; }
    public string ProductId { get; set; } = "";
    public int Quantity { get; set; }
    public int Price { get; set; }

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out StrangerNews news)
    {
        var read = Json.Read<StrangerNews>(data);
        news = read ?? new StrangerNews();
        return read is { ProductId: not null, Who: >= 0 and < StrangerPlan.Strangers, Quantity: >= 0 and <= 20, Price: >= 0 and <= 100_000 };
    }
}

/// <summary>A player to the host: who is there? Or: I have just sold to them.</summary>
public sealed class StrangerAsk
{
    /// <summary>The seller's code in the game. Null for a mere question.</summary>
    public string? Seller { get; set; }

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out StrangerAsk ask)
    {
        var read = Json.Read<StrangerAsk>(data);
        ask = read ?? new StrangerAsk();
        return read != null && (read.Seller == null || read.Seller.Length is > 0 and < 64);
    }
}
