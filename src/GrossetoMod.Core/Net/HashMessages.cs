using System.Text.Json;

namespace GrossetoMod.Core.Net;

/// <summary>
/// Player to host: I want to press this weed, does its hash exist? Host to the others: it exists, at this price.
/// Everybody builds the same product from the weed, so nothing else is needed.
/// </summary>
public sealed class HashNews
{
    private const int MaxId = 200;

    public string Weed { get; set; } = "";
    /// <summary>0 in a question.</summary>
    public int Price { get; set; }

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out HashNews news)
    {
        var read = Json.Read<HashNews>(data);
        news = read ?? new HashNews();
        return read is { Weed: { Length: > 0 and <= MaxId } } && read.Price is >= 0 and <= Hash.HashFormula.MaxPrice;
    }
}
