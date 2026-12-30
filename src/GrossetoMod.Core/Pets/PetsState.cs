namespace GrossetoMod.Core.Pets;

/// <summary>Written into save files: never renumber.</summary>
public enum PetKind { Sphinx = 0, Siamese = 1 }

/// <summary>Written into save files: never renumber.</summary>
public enum PetPhase
{
    Stray = 0, Home = 1, RunAway = 2,
    /// <summary>Only in saves of 0.33.0 and before, when a cat could be lost for good.</summary>
    Gone = 3,
}

public enum PetNotice { Adopted, Hungry, Weak, RanAway, Found }

public sealed class Pet
{
    public PetKind Kind { get; set; }
    public PetPhase Phase { get; set; }
    public string Name { get; set; } = "";
    public string PlaceCode { get; set; } = "";
    /// <summary>Where a stray or a runaway waits, chosen by the game side.</summary>
    public string Spot { get; set; } = "";
    /// <summary>100 is full, 0 is empty.</summary>
    public double Food { get; set; } = 100;
    public int EmptyMinutes { get; set; }
    /// <summary>The player it follows, or empty.</summary>
    public string FollowId { get; set; } = "";
}

public sealed class PetsState
{
    public int Version { get; set; } = 1;
    public List<Pet> Pets { get; set; } = new();
    /// <summary>Portions left, by the id of the placed bowl.</summary>
    public Dictionary<string, int> Bowls { get; set; } = new();
}
