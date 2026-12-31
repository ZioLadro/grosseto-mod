namespace GrossetoMod.Core.Pills;

/// <summary>Pods on a rack of the game, as the game itself writes them down.</summary>
public sealed class HungPods
{
    public int Quantity { get; set; }
    public int Quality { get; set; }
    /// <summary>Game minutes at this quality.</summary>
    public float Time { get; set; }
}

/// <summary>
/// Part of the save. The game writes what hangs on its racks and what boils in its cauldrons by itself, but without the mod it
/// stumbles over an item it does not know, and takes every pot for coca. So these two are ours.
/// </summary>
public sealed class PoppyState
{
    /// <summary>By the id of the rack.</summary>
    public Dictionary<string, List<HungPods>> Racks { get; set; } = new();
    /// <summary>The cauldrons at work on pods.</summary>
    public List<string> Cauldrons { get; set; } = new();

    /// <summary>What still fits on a rack. Without the mod something else may have been hung there meanwhile.</summary>
    /// <param name="free">Places left.</param>
    public static IEnumerable<HungPods> Fitting(IEnumerable<HungPods> hung, int free)
    {
        foreach (var pods in hung)
        {
            var quantity = Math.Min(pods.Quantity, free);
            if (quantity <= 0) continue;
            free -= quantity;
            yield return new HungPods { Quantity = quantity, Quality = Math.Clamp(pods.Quality, 0, 4), Time = Math.Max(0f, pods.Time) };
        }
    }
}

public enum PotContent { Coca, Poppy }

/// <summary>
/// One cauldron. The game knows one leaf: what goes in decides what comes out, and what is put in while it boils is for the next time.
/// </summary>
public sealed class Boiling
{
    public PotContent Loaded { get; private set; }
    public PotContent? AtWork { get; private set; }

    /// <summary>What the cauldron makes at this moment.</summary>
    public PotContent Makes => AtWork ?? Loaded;

    /// <param name="first">The first ingredient in the slots, null if they are empty: the kind of the last one stays, since the cauldron is emptied a moment before it starts.</param>
    public void Load(PotContent? first) => Loaded = first ?? Loaded;

    public void Start(PotContent? known = null) => AtWork = known ?? Loaded;

    public void Finish() => AtWork = null;
}
