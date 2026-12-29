namespace GrossetoMod.Core.Map;

/// <summary>Where the clients of the town meet the player.</summary>
/// <param name="Id">Written into save files: never change it.</param>
/// <param name="Place">One of <see cref="MapMesh.Places"/>.</param>
public sealed record Meeting(string Id, string Place)
{
    public static readonly IReadOnlyList<Meeting> All = new Meeting[]
    {
        new("6f1b1a52-7c1e-4d0b-9a35-000000000001", "Corso Carducci"),
        new("6f1b1a52-7c1e-4d0b-9a35-000000000002", "Via Mazzini"),
        new("6f1b1a52-7c1e-4d0b-9a35-000000000003", "Via Garibaldi"),
        new("6f1b1a52-7c1e-4d0b-9a35-000000000004", "San Francesco"),
        new("6f1b1a52-7c1e-4d0b-9a35-000000000005", "Porta Vecchia, outside"),
        new("6f1b1a52-7c1e-4d0b-9a35-000000000006", "Porta Corsica, outside"),
        new("6f1b1a52-7c1e-4d0b-9a35-000000000007", "Porta Nuova"),
        new("6f1b1a52-7c1e-4d0b-9a35-000000000008", "Misericordia"),
        new("6f1b1a52-7c1e-4d0b-9a35-000000000009", "Pozzo dello Spedale"),
        new("6f1b1a52-7c1e-4d0b-9a35-000000000010", "San Pietro"),
        new("6f1b1a52-7c1e-4d0b-9a35-000000000011", "Bastione Rimembranza"),
        new("6f1b1a52-7c1e-4d0b-9a35-000000000012", "Monumento a Giuseppe Mazzini"),
        new("6f1b1a52-7c1e-4d0b-9a35-000000000013", "Cassero Senese"),
        new("6f1b1a52-7c1e-4d0b-9a35-000000000014", "ramp 0, top"),
    };

    /// <summary>For the texts: the part of the key after "meeting.".</summary>
    public string Key => Id[^2..];
}
