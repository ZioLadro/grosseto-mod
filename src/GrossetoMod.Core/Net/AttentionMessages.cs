using System.Text.Json;
using GrossetoMod.Core.Police;

namespace GrossetoMod.Core.Net;

public sealed class PlaceNews
{
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
    public int Level { get; set; }
    public List<Sign> Signs { get; set; } = new();
}

/// <summary>Host to the others: how much each place of theirs in Grosseto is talked about.</summary>
public sealed class AttentionNews
{
    public List<PlaceNews> Places { get; set; } = new();

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out AttentionNews news)
    {
        var read = Json.Read<AttentionNews>(data);
        news = read ?? new AttentionNews();
        return read is { Places: not null } && read.Places.All(p => p is { Code: not null, Name: not null, Signs: not null, Level: >= 0 and <= AttentionDesk.Most }
            && p.Signs.All(s => s != null && Enum.IsDefined(s.Cause)));
    }
}

/// <summary>A player to the host: how do things stand? And, with a position, that they have just fired a shot there: only their own PC knows.</summary>
public sealed class AttentionAsk
{
    public float[]? Shot { get; set; }

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out AttentionAsk ask)
    {
        var read = Json.Read<AttentionAsk>(data);
        ask = read ?? new AttentionAsk();
        return read != null && (read.Shot == null || read.Shot.Length == 3 && read.Shot.All(float.IsFinite));
    }
}
