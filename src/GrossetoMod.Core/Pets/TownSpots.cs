namespace GrossetoMod.Core.Pets;

/// <summary>Where strays and runaways wait in the old town. The ids are saved with the game.</summary>
public static class TownSpots
{
    private const string Prefix = "town:";

    /// <summary>Known places of the town, see <see cref="Map.MapMesh.Places"/>. The first two are where the strays live.</summary>
    public static readonly IReadOnlyList<string> Names = new[]
    {
        "San Francesco", "Corso Carducci", "Via Mazzini", "Via Garibaldi", "Via Amiata", "San Pietro", "Misericordia", "Chiesa dei Bigi", "Cassero Senese",
    };

    public static bool IsTown(string spot) => spot.StartsWith(Prefix, StringComparison.Ordinal);

    public static string IdOf(string name) => Prefix + name;

    /// <summary>The name of the place, or empty for a spot that is not in the town.</summary>
    public static string NameOf(string spot) => IsTown(spot) ? spot[Prefix.Length..] : "";

    /// <param name="randomBelow">Returns 0..n-1.</param>
    public static string Choose(PetKind kind, PetPhase phase, Func<int, int> randomBelow) =>
        IdOf(phase == PetPhase.Stray ? Names[(int)kind % 2] : Names[randomBelow(Names.Count)]);

    /// <summary>
    /// Whether the spot must be chosen again. A stray from a save older than the town moves there; a runaway stays
    /// where the player was told, unless that place is not in the world any more.
    /// </summary>
    public static bool IsStale(PetPhase phase, string spot, bool townOpen) =>
        spot.Length == 0 || (IsTown(spot) ? !townOpen : townOpen && phase == PetPhase.Stray);
}
