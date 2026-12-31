using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Police;

namespace GrossetoMod.Core.Sting;

/// <summary>What can sound wrong in a message. Names are saved and used as text keys.</summary>
public enum Clue { Style, Price, Quantity, Questions, Bureaucratic, Hurry, WrongDetail, Answer }

/// <summary>A conversation with a number never seen before. Saved with the game: only add members.</summary>
public sealed class Contact
{
    /// <summary>What is asked for. Its ClientId is who the number claims to be, or who sent it.</summary>
    public Visit Order { get; set; } = new();
    public bool Police { get; set; }
    /// <summary>Which of the spare numbers is writing, see <see cref="StingState.Lines"/>.</summary>
    public int Line { get; set; }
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
    /// <summary>What was noticed about the place, if nobody wrote.</summary>
    public List<Cause> Causes { get; set; } = new();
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
    public List<Cause> Causes { get; set; } = new();
}

/// <summary>A conversation of the phone lent to one new number after the other.</summary>
public sealed class SpareLine
{
    /// <summary>Last three digits. Empty until it is first used.</summary>
    public string Digits { get; set; } = "";
    public int LastUse { get; set; }
}

/// <summary>Everything the police module saves.</summary>
public sealed class StingState
{
    public int Version { get; set; } = 1;
    /// <summary>When the mod was first used in this save.</summary>
    public int? FirstMinute { get; set; }
    public int? LastRaidMinute { get; set; }
    public Contact? Contact { get; set; }
    public List<SpareLine> Lines { get; set; } = new();
    /// <summary>When each client last wrote from another number.</summary>
    public Dictionary<string, int> NewNumbers { get; set; } = new();
    public Raid? Raid { get; set; }
    public RaidReport? Report { get; set; }
}
