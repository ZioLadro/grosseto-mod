using System.Text.Json;
using GrossetoMod.Core.Export;

namespace GrossetoMod.Core.Net;

/// <summary>Host to the others: what the journal shows. The question has no content.</summary>
public sealed class ExportNews
{
    /// <summary>To put in the crate. Null when nothing is wanted.</summary>
    public string? Product { get; set; }
    public int Units { get; set; }
    /// <summary>Absolute game minute.</summary>
    public int By { get; set; }
    /// <summary>A load is at sea.</summary>
    public bool AtSea { get; set; }
    /// <summary>There is money in the crate.</summary>
    public bool Money { get; set; }

    public static ExportNews Of(ExportState state) => new()
    {
        Product = state.Order is { Accepted: true } order ? order.ProductName : null, Units = state.Order is { Accepted: true } wanted ? wanted.Units : 0,
        By = state.Order is { Accepted: true } due ? due.By : 0, AtSea = state.Load != null, Money = state.PaidThere || state.Owed > 0,
    };

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out ExportNews news)
    {
        var read = Json.Read<ExportNews>(data);
        news = read ?? new ExportNews();
        return read != null && (read.Product == null || read.Product.Length is > 0 and < 200 && read.Units is > 0 and <= ExportRules.UnitsMost && read.By >= 0);
    }
}
