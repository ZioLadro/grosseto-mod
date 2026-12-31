using System.Text.Json;
using GrossetoMod.Core.Hash;
using GrossetoMod.Core.Pills;

namespace GrossetoMod.Core.Net;

/// <summary>As <see cref="HashNews"/>, for a kind of pill. Player to host: does it exist? Host to the others: it does, at this price.</summary>
public sealed class PillNews
{
    private const int MaxId = 200;

    public string Color { get; set; } = "";
    public string Stamp { get; set; } = "";
    /// <summary>Empty for plain pills.</summary>
    public string Ingredient { get; set; } = "";
    /// <summary>0 in a question.</summary>
    public int Price { get; set; }

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out PillNews news)
    {
        var read = Json.Read<PillNews>(data);
        news = read ?? new PillNews();
        return read is { Color: not null, Stamp: not null, Ingredient: { Length: <= MaxId }, Price: >= 0 and <= HashFormula.MaxPrice } && new PillLook(read.Color, read.Stamp).Exists;
    }
}
