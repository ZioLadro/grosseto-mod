using System.Text.Json;
using GrossetoMod.Core.Tutorials;

namespace GrossetoMod.Core.Net;

/// <summary>A player to the host: which missions are there? And what they carry that a mission may be waiting for.</summary>
public sealed class TutorialAsk
{
    private const int Most = 40, Longest = 200;

    public List<string> Has { get; set; } = new();

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out TutorialAsk ask)
    {
        var read = Json.Read<TutorialAsk>(data);
        ask = read ?? new TutorialAsk();
        return read is { Has: { Count: <= Most } } && read.Has.All(id => id is { Length: <= Longest });
    }

    public static TutorialAsk Of(IEnumerable<string> has) => new() { Has = has.Where(id => id.Length <= Longest).Distinct().Take(Most).ToList() };
}

/// <summary>Host to the others: the missions begun, with the steps done.</summary>
public sealed class TutorialNews
{
    public Dictionary<string, int> Steps { get; set; } = new();

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out TutorialNews news)
    {
        var read = Json.Read<TutorialNews>(data);
        news = read ?? new TutorialNews();
        return read is { Steps: not null } && read.Steps.All(s => Tutorials.Tutorials.Find(s.Key) is { } tutorial && s.Value >= 0 && s.Value <= tutorial.Steps.Length);
    }
}
