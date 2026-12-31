using System.Text.Json;
using GrossetoMod.Core.Homes;
using GrossetoMod.Core.Shops;

namespace GrossetoMod.Core.Net;

/// <summary>Host to the others: who owns a place for sale and what it costs.</summary>
public sealed class FlatNews
{
    /// <summary>See <see cref="Map.Deed"/>.</summary>
    public string Code { get; set; } = "";
    public bool Owned { get; set; }
    public float Price { get; set; }
    /// <summary>Of a business: how much it launders at a time.</summary>
    public float Capacity { get; set; }
    /// <summary>What it is laundering.</summary>
    public List<Wash> Washes { get; set; } = new();
    /// <summary>Cash that found no place and goes back to who sent it.</summary>
    public float Refund { get; set; }
    /// <summary>The answer to a player who wanted to buy.</summary>
    public SaleAnswer? Answer { get; set; }
    /// <summary>Which of its light switches are on, one bit each.</summary>
    public int Lights { get; set; }
    /// <summary>How its rooms look, see <see cref="RoomLooks"/>.</summary>
    public Dictionary<string, string> Looks { get; set; } = new();
    /// <summary>Price of the works, out of 100.</summary>
    public int WorkPercent { get; set; } = 100;
    /// <summary>The answer to a player who wanted a room done again, and what it would have cost.</summary>
    public WorkAnswer? Work { get; set; }
    public int WorkPrice { get; set; }

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out FlatNews news)
    {
        var read = Json.Read<FlatNews>(data);
        news = read ?? new FlatNews();
        static bool Money(float amount) => float.IsFinite(amount) && amount >= 0f;
        return read != null && Money(read.Price) && Money(read.Capacity) && Money(read.Refund) && read.Washes != null && read.Washes.All(w => w != null && Money(w.Amount) && w.Minutes >= 0) && (read.Answer is not { } answer || Enum.IsDefined(answer))
            && read.Looks != null && read.Looks.Count <= 64 && read.Looks.Values.All(v => v != null) && read.WorkPercent is >= 0 and <= Rooms.MostPercent && read.WorkPrice >= 0 && (read.Work is not { } work || Enum.IsDefined(work));
    }
}

/// <summary>Player to host.</summary>
public sealed class FlatRequest
{
    public string Code { get; set; } = "";
    /// <summary>False only asks for the news.</summary>
    public bool Buy { get; set; }
    /// <summary>The estate agent already took the money.</summary>
    public bool Paid { get; set; }
    /// <summary>Send an employee of this kind, already paid. The number is the game's own.</summary>
    public int? Hire { get; set; }
    /// <summary>Launder this much cash, already taken from the player.</summary>
    public float? Launder { get; set; }
    /// <summary>Press this light switch, see <see cref="Map.IEstate.Switches"/>.</summary>
    public int? Switch { get; set; }
    /// <summary>Do this room again, see <see cref="Rooms"/>, with this finish.</summary>
    public string? Room { get; set; }
    public string? Finish { get; set; }

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out FlatRequest request)
    {
        var read = Json.Read<FlatRequest>(data);
        request = read ?? new FlatRequest();
        return read != null && (read.Launder is not { } amount || float.IsFinite(amount));
    }
}
