using System.Text.Json;
using GrossetoMod.Core.Damage;

namespace GrossetoMod.Core.Net;

/// <summary>A player to the host: I broke this. Without anything: what is broken, and what is not in its place?</summary>
public sealed class StreetAsk
{
    public Break? Broke { get; set; }

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out StreetAsk ask)
    {
        var read = Json.Read<StreetAsk>(data);
        ask = read ?? new StreetAsk();
        return read != null && (read.Broke is not { } broke || Enum.IsDefined(broke.Kind));
    }
}

/// <summary>Position in the town, and a quaternion.</summary>
public readonly record struct Moved(int Index, float X, float Y, float Z, float Qx, float Qy, float Qz, float Qw)
{
    public bool Sane => Index >= 0 && new[] { X, Y, Z }.All(v => float.IsFinite(v) && MathF.Abs(v) < 1000f) && MathF.Abs(Qx * Qx + Qy * Qy + Qz * Qz + Qw * Qw - 1f) < 0.05f;
}

/// <summary>Host to the others: everything that is broken now. What is not in the list is whole.</summary>
public sealed class StreetNews
{
    public List<Break> Broken { get; set; } = new();
    /// <summary>Only in the answer to who has just arrived: afterwards the game tells everybody what is dragged.</summary>
    public List<Moved> Moved { get; set; } = new();

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out StreetNews news)
    {
        var read = Json.Read<StreetNews>(data);
        news = read ?? new StreetNews();
        return read is { Broken: not null, Moved: not null } && read.Broken.All(b => Enum.IsDefined(b.Kind)) && read.Moved.All(m => m.Sane);
    }
}
