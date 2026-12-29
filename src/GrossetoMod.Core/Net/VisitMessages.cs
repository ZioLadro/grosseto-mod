using System.Text.Json;
using GrossetoMod.Core.Clients;

namespace GrossetoMod.Core.Net;

/// <summary>A client waiting at a door, as the other players see it.</summary>
public sealed class DoorVisit
{
    public string ClientId { get; set; } = "";
    /// <summary>Tells this visit from the client's other ones.</summary>
    public int Token { get; set; }
    public string ProductId { get; set; } = "";
    public string ProductName { get; set; } = "";
    public int Quantity { get; set; }
    public int MinQuality { get; set; }
    public int Price { get; set; }

    public static DoorVisit From(Visit visit) => new()
    {
        ClientId = visit.ClientId, Token = visit.DeadlineMinute, ProductId = visit.ProductId, ProductName = visit.ProductName,
        Quantity = visit.Quantity, MinQuality = visit.MinQuality, Price = visit.Price,
    };
}

/// <summary>Host to the others, whole every time: who is waiting at a door, and what the phone calls everybody.</summary>
public sealed class DoorState
{
    public List<DoorVisit> Doors { get; set; } = new();

    /// <summary>See <see cref="ClientsState.Saved"/>.</summary>
    public List<string> Saved { get; set; } = new();
    /// <summary>The digits of the spare numbers, in order.</summary>
    public List<string> Lines { get; set; } = new();
    /// <summary>See <see cref="PartnerState"/>.</summary>
    public int PartnerSold { get; set; }
    public bool PartnerOffered { get; set; }

    public DoorVisit? At(string clientId) => Doors.Find(d => d.ClientId == clientId);

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out DoorState state)
    {
        var read = Json.Read<DoorState>(data);
        state = read ?? new DoorState();
        return read is { Doors: not null, Saved: not null, Lines: not null, PartnerSold: >= 0 } && !read.Saved.Contains(null!) && !read.Lines.Contains(null!) && read.Doors.All(d =>
            d is { ClientId: not null, ProductId: not null, ProductName: not null, Quantity: > 0, Price: >= 0, MinQuality: >= 0 and <= 4 });
    }
}

public enum DealStep
{
    /// <summary>Player to host: may I hand over the goods?</summary>
    Ask = 1,
    /// <summary>Host to player.</summary>
    Granted, Refused,
    /// <summary>Player to host: goods given, money taken.</summary>
    Done,
    /// <summary>Player to host: the goods were no longer there.</summary>
    GivenUp,
    /// <summary>Player to host: the client was refused at the door.</summary>
    SendAway,
}

public sealed class DealMessage
{
    public DealStep Step { get; set; }
    public string ClientId { get; set; } = "";
    public int Token { get; set; }
    public int Quality { get; set; }

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out DealMessage message)
    {
        var read = Json.Read<DealMessage>(data);
        message = read ?? new DealMessage();
        return read is { ClientId: not null } && Enum.IsDefined(read.Step);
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
