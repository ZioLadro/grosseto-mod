namespace GrossetoMod.Core.Gang;

/// <summary>How the gang and the players stand. Saved and sent by number: only add at the end.</summary>
public enum Standing { Unknown, Invited, Truce, War, Showdown, Beaten }

/// <summary>What the gang wants this week.</summary>
public sealed class Tribute
{
    public string ProductId { get; set; } = "";
    public string ProductName { get; set; } = "";
    /// <summary>Single doses, whatever the packaging.</summary>
    public int Units { get; set; }
    /// <summary>Absolute game minute.</summary>
    public int Due { get; set; }
    /// <summary>The first day after the deadline: the last chance.</summary>
    public bool Late { get; set; }
}

/// <summary>Everything the gang module saves: only add members.</summary>
public sealed class GangState
{
    public const int Most = 1000;

    public int Version { get; set; } = 1;
    public Standing Standing { get; set; }
    /// <summary>Units sold to clients of the town, by the players or their dealer.</summary>
    public int Sold { get; set; }
    /// <summary>What the gang still has of the town, out of <see cref="Most"/> as the game shows it.</summary>
    public int Influence { get; set; } = Most;
    /// <summary>When the boss stops waiting. Absolute game minutes, like all that follow.</summary>
    public int MeetBy { get; set; }
    public Tribute? Tribute { get; set; }
    public int NextTribute { get; set; }
    public int NextAmbush { get; set; }
    /// <summary>From here on something can be stolen. 0 in a war that began before there were thefts.</summary>
    public int NextTheft { get; set; }
    /// <summary>When one of them goes to write on a wall. 0 in a war that began before they did.</summary>
    public int NextWriting { get; set; }
    /// <summary>From here on there are men on the walls.</summary>
    public int NextPatrol { get; set; }
    /// <summary>When each of the patrols is back. Those that never fought are missing.</summary>
    public List<int> PatrolsBack { get; set; } = new();
    /// <summary>When their dealer is back on his feet.</summary>
    public int DealerBack { get; set; }
    public int NextSale { get; set; }
    /// <summary>The boss, beaten back or gone home, does not come before this minute.</summary>
    public int DuelFrom { get; set; }
    /// <summary>What the boss leaves behind is in the box.</summary>
    public bool Paid { get; set; }
    /// <summary>And nobody has taken it yet.</summary>
    public bool PrizeThere { get; set; }
    /// <summary>The last minute the module was at work: while it is off no deadline goes by.</summary>
    public int? Seen { get; set; }
}
