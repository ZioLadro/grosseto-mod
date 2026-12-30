using System.Text.Json;
using GrossetoMod.Core.Pets;

namespace GrossetoMod.Core.Net;

public enum PetPose { Stand, Sit, Sleep, Eat, Petted, Weak }

public sealed class PetView
{
    public Pet Pet { get; set; } = new();
    public float X { get; set; }
    public float Y { get; set; }
    public float Z { get; set; }
    public float Yaw { get; set; }
    public PetPose Pose { get; set; }
    /// <summary>Goes up at each meow.</summary>
    public int Meows { get; set; }
}

/// <summary>Host to the others, a few times per second.</summary>
public sealed class PetNews
{
    public List<PetView> Pets { get; set; } = new();
    public Dictionary<string, int> Bowls { get; set; } = new();
    /// <summary>How much more every sale is worth now, out of 100. The host's number, or nobody would agree on it.</summary>
    public int Luck { get; set; }

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out PetNews news)
    {
        var read = Json.Read<PetNews>(data);
        news = read ?? new PetNews();
        return read is { Pets: not null, Bowls: not null } && read.Pets.Count <= 2 && read.Luck is >= 0 and <= Core.Pets.Luck.Most
            && read.Pets.All(v => v is { Pet: { Name: not null, PlaceCode: not null, FollowId: not null, Spot: not null } }
                && Enum.IsDefined(v.Pose) && Enum.IsDefined(v.Pet.Kind) && Enum.IsDefined(v.Pet.Phase));
    }
}

public enum PetAct { Adopt = 1, Settle, Pet, Follow, Stay, Feed, Lure, Fill }

/// <summary>Player to host. The answer is the same message with <see cref="Ok"/> set.</summary>
public sealed class PetRequest
{
    public PetAct Act { get; set; }
    public PetKind Kind { get; set; }
    public string Name { get; set; } = "";
    /// <summary>A property code, or the bowl for <see cref="PetAct.Fill"/>.</summary>
    public string Target { get; set; } = "";
    public bool? Ok { get; set; }

    /// <summary>The player pays with a can of food, and gets it back if the host says no.</summary>
    public bool UsesFood => Act is PetAct.Feed or PetAct.Lure or PetAct.Fill;

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out PetRequest request)
    {
        var read = Json.Read<PetRequest>(data);
        request = read ?? new PetRequest();
        return read is { Name: not null, Target: not null } && Enum.IsDefined(read.Act) && Enum.IsDefined(read.Kind);
    }
}

/// <summary>Host to the others: something the owner must know.</summary>
public sealed class PetWarning
{
    public PetNotice Notice { get; set; }
    /// <summary>Time left to act, for the notices that have one: hours for a weak cat, days for a runaway.</summary>
    public int Limit { get; set; }
    public Pet Pet { get; set; } = new();

    public byte[] Encode() => JsonSerializer.SerializeToUtf8Bytes(this);

    public static bool TryDecode(byte[] data, out PetWarning warning)
    {
        var read = Json.Read<PetWarning>(data);
        warning = read ?? new PetWarning();
        return read is { Pet: { Name: not null, Spot: not null, PlaceCode: not null, FollowId: not null } } && Enum.IsDefined(read.Notice) && Enum.IsDefined(read.Pet.Kind);
    }
}
