using GrossetoMod.Core.Police;

namespace GrossetoMod.Core.Sting;

public sealed class Raid
{
    public string PlaceCode { get; set; } = "";
    public string PlaceName { get; set; } = "";
    public int Minute { get; set; }
    /// <summary>What was noticed about the place.</summary>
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
    public List<Cause> Causes { get; set; } = new();
}

/// <summary>Everything the police module saves. Older saves also have the messages from unknown numbers: nobody reads them any more.</summary>
public sealed class StingState
{
    public int Version { get; set; } = 1;
    public int? LastRaidMinute { get; set; }
    public Raid? Raid { get; set; }
    public RaidReport? Report { get; set; }
}
