using System.Text.Json;
using GrossetoMod.Core.Clients;

namespace GrossetoMod.Core.Net;

/// <summary>Host to the others, whole every time: what the phone calls everybody, and how far things are with Dude.</summary>
public sealed class PhoneState
{
    /// <summary>See <see cref="ClientsState.Saved"/>.</summary>
    public List<string> Saved { get; set; } = new();
    /// <summary>The digits of the spare numbers, in order.</summary>
    public List<string> Lines { get; set; } = new();
    /// <summary>See <see cref="PartnerState"/>.</summary>
    public int PartnerSold { get; set; }
    public bool PartnerOffered { get; set; }

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out PhoneState state)
    {
        var read = Json.Read<PhoneState>(data);
        state = read ?? new PhoneState();
        return read is { Saved: not null, Lines: not null, PartnerSold: >= 0 } && !read.Saved.Contains(null!) && !read.Lines.Contains(null!);
    }
}

internal static class Json
{
    /// <summary>Null for anything unreadable: the data comes from other machines.</summary>
    public static T? Read<T>(byte[] data) where T : class
    {
        try { return JsonSerializer.Deserialize<T>(data); }
        catch (JsonException) { return null; }
    }
}
