using System.Text.Json;
using GrossetoMod.Core.Hash;

namespace GrossetoMod.Core.Net;

public enum PressAct { Open = 1, Close, Load, Take }

/// <summary>Player to host. For <see cref="PressAct.Open"/> and <see cref="PressAct.Load"/> the host answers with the same message and <see cref="Ok"/> set.</summary>
public sealed class PressRequest
{
    private const int MaxId = 200, MaxCount = 100000;

    public PressAct Act { get; set; }
    public string Press { get; set; } = "";
    public string Weed { get; set; } = "";
    public int Quality { get; set; }
    /// <summary>Cycles to load or pieces to take.</summary>
    public int Count { get; set; }
    public bool? Ok { get; set; }

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out PressRequest request)
    {
        var read = Json.Read<PressRequest>(data);
        request = read ?? new PressRequest();
        return read is { Press: { Length: > 0 and <= MaxId }, Weed: { Length: <= MaxId }, Quality: >= 0 and <= 4, Count: >= 0 and <= MaxCount } && Enum.IsDefined(read.Act);
    }
}

/// <summary>Host to the others: every automatic press, at each change and once in a while.</summary>
public sealed class PressNews
{
    public Dictionary<string, AutoPress> Presses { get; set; } = new();
    public Dictionary<string, string> Users { get; set; } = new();
    public int CycleMinutes { get; set; }
    public int MaxQueue { get; set; }

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out PressNews news)
    {
        var read = Json.Read<PressNews>(data);
        news = read ?? new PressNews();
        return read is { Presses: not null, Users: not null, CycleMinutes: > 0, MaxQueue: > 0 } && read.Users.Values.All(u => u != null)
            && read.Presses.Values.All(p => p is { Weed: not null, Quality: >= 0 and <= 4, Queued: >= 0 } && p.Ready >= 0);
    }
}
