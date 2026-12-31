using System.Text.Json;
using GrossetoMod.Core.Sting;

namespace GrossetoMod.Core.Net;

public enum RaidStep { Warning = 1, Seizing, Report }

/// <summary>Host to the others: they hear the sirens and read the report, but change nothing.</summary>
public sealed class RaidNews
{
    public RaidStep Step { get; set; }
    public string PlaceCode { get; set; } = "";
    public string PlaceName { get; set; } = "";
    /// <summary>From the sirens to the seizure.</summary>
    public int Seconds { get; set; }
    /// <summary>The officers come by car from the station of Grosseto: everybody sees its lights.</summary>
    public bool ByCar { get; set; }
    public RaidReport? Report { get; set; }

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out RaidNews news)
    {
        var read = Json.Read<RaidNews>(data);
        news = read ?? new RaidNews();
        return read is { PlaceCode: not null, PlaceName: not null } && Enum.IsDefined(read.Step)
            && (read.Step != RaidStep.Report
                || read.Report is { PlaceName: not null, Goods: not null, Clues: not null, Messages: not null, Causes: not null } && read.Report.Goods.All(g => g is { Name: not null }));
    }
}
