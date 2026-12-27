using System.Text.Json;
using GrossetoMod.Core.Homes;

namespace GrossetoMod.Core.Net;

/// <summary>Host to the others: who owns the flat and what it costs.</summary>
public sealed class FlatNews
{
    public bool Owned { get; set; }
    public float Price { get; set; }
    /// <summary>The answer to a player who wanted to buy.</summary>
    public SaleAnswer? Answer { get; set; }

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out FlatNews news)
    {
        var read = Json.Read<FlatNews>(data);
        news = read ?? new FlatNews();
        return read != null && float.IsFinite(read.Price) && read.Price >= 0f && (read.Answer is not { } answer || Enum.IsDefined(answer));
    }
}

/// <summary>Player to host.</summary>
public sealed class FlatRequest
{
    /// <summary>False only asks for the news.</summary>
    public bool Buy { get; set; }
    /// <summary>The estate agent already took the money.</summary>
    public bool Paid { get; set; }

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out FlatRequest request)
    {
        var read = Json.Read<FlatRequest>(data);
        request = read ?? new FlatRequest();
        return read != null;
    }
}
