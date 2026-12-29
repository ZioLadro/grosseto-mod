using System.Text.Json;
using GrossetoMod.Core.Shops;

namespace GrossetoMod.Core.Net;

/// <summary>Host to the others: what is on the table of the black market and when it is open.</summary>
public sealed class MarketNews
{
    private const int MostGoods = 60, LongestId = 100, MostStock = 10000;

    public MarketState State { get; set; } = new();

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out MarketNews news)
    {
        var read = Json.Read<MarketNews>(data);
        news = read ?? new MarketNews();
        return read is { State.Goods: not null } && read.State.Goods.Count <= MostGoods && read.State.ShutUntil >= 0 && read.State.ForcedUntil >= 0
            && read.State.Goods.All(g => g is { Id.Length: > 0 and <= LongestId, Stock: >= 0 and <= MostStock })
            && read.State.Goods.Select(g => g.Id).Distinct().Count() == read.State.Goods.Count;
    }
}

/// <summary>Player to host: what is on the table? Repeated until the answer comes.</summary>
public sealed class MarketAsk
{
    /// <summary>I have just found the place.</summary>
    public bool Found { get; set; }

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out MarketAsk ask)
    {
        var read = Json.Read<MarketAsk>(data);
        ask = read ?? new MarketAsk();
        return read != null;
    }
}
