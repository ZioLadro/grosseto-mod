using System.Text.Json;
using GrossetoMod.Core.Gang;

namespace GrossetoMod.Core.Net;

/// <summary>Host to the others: how things are with the gang.</summary>
public sealed class GangNews
{
    public Standing Standing { get; set; }
    public int Influence { get; set; }
    /// <summary>What it was, when it has just gone down.</summary>
    public int? Before { get; set; }
    /// <summary>The boss is at the meeting place.</summary>
    public bool Waiting { get; set; }
    /// <summary>There is something to put in the box.</summary>
    public bool Tribute { get; set; }
    /// <summary>The corner of their dealer, once a player has seen him: one of <see cref="GangPlan.Corners"/>.</summary>
    public int? Dealer { get; set; }
    /// <summary>The last fight is on.</summary>
    public bool Duel { get; set; }
    /// <summary>What the boss left is still in the box.</summary>
    public bool Prize { get; set; }

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out GangNews news)
    {
        var read = Json.Read<GangNews>(data);
        news = read ?? new GangNews();
        return read != null && Enum.IsDefined(read.Standing) && read.Influence is >= 0 and <= GangState.Most && read.Before is null or (>= 0 and <= GangState.Most)
            && (read.Dealer is not { } corner || corner >= 0 && corner < GangPlan.Corners.Count);
    }
}

/// <summary>Player to host: how are things? With an answer, also what I have just told the boss.</summary>
public sealed class GangAsk
{
    public bool? Pays { get; set; }
    /// <summary>Whoever says it is the first he goes for.</summary>
    public bool Fights { get; set; }

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out GangAsk ask)
    {
        var read = Json.Read<GangAsk>(data);
        ask = read ?? new GangAsk();
        return read != null;
    }
}
