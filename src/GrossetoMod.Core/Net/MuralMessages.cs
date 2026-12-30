using System.Text.Json;
using GrossetoMod.Core.Graffiti;

namespace GrossetoMod.Core.Net;

/// <summary>Host to the others: the wall that somebody has asked to paint. The question has no content.</summary>
public sealed class MuralNews
{
    /// <summary>One of <see cref="PaintWalls.All"/>, by key. Null when there is no order.</summary>
    public string? Wall { get; set; }
    public int Color { get; set; }

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out MuralNews news)
    {
        var read = Json.Read<MuralNews>(data);
        news = read ?? new MuralNews();
        return read != null && (read.Wall == null || PaintWalls.All.Any(w => w.Key == read.Wall) && read.Color is >= 1 and <= MuralDesk.Colors);
    }
}
