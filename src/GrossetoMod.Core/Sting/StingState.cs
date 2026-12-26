using GrossetoMod.Core.Clients;

namespace GrossetoMod.Core.Sting;

/// <summary>What can sound wrong in a message. Names are saved and used as text keys.</summary>
public enum Clue { Style, Price, Quantity, Questions, Bureaucratic, Hurry, WrongDetail, Answer }

/// <summary>A conversation with the unknown number. Saved with the game: only add members.</summary>
public sealed class Contact
{
    /// <summary>What is asked for. Its ClientId is who the number claims to be, or who sent it.</summary>
    public Visit Order { get; set; } = new();
    public bool Police { get; set; }
    /// <summary>A friend of the client, not the client with a new number.</summary>
    public bool Stranger { get; set; }
    public bool Checked { get; set; }
    public bool ChoosingPlace { get; set; }
    public List<Clue> Clues { get; set; } = new();
    /// <summary>What was written, for the report.</summary>
    public List<string> Messages { get; set; } = new();
}

public sealed class Raid
{
    public string PlaceCode { get; set; } = "";
    public string PlaceName { get; set; } = "";
    public int Minute { get; set; }
    public List<Clue> Clues { get; set; } = new();
    public List<string> Messages { get; set; } = new();
}

public sealed class LostGoods
{
    public string Name { get; set; } = "";
    /// <summary>Single doses, whatever the packaging.</summary>
    public int Units { get; set; }
}

/// <summary>Kept until the player has read it.</summary>
public sealed class RaidReport
{
    public string PlaceName { get; set; } = "";
    public int Cash { get; set; }
    public List<LostGoods> Goods { get; set; } = new();
    public List<Clue> Clues { get; set; } = new();
    public List<string> Messages { get; set; } = new();
}

/// <summary>Everything the police module saves.</summary>
public sealed class StingState
{
    public int Version { get; set; } = 1;
    /// <summary>When the mod was first used in this save.</summary>
    public int? FirstMinute { get; set; }
    public int? LastRaidMinute { get; set; }
    public Contact? Contact { get; set; }
    public Raid? Raid { get; set; }
    public RaidReport? Report { get; set; }
}
