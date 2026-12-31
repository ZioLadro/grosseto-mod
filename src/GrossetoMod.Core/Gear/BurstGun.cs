namespace GrossetoMod.Core.Gear;

/// <summary>The submachine gun: when it goes on firing by itself.</summary>
/// <param name="PerMinute">Rounds.</param>
public sealed record BurstGun(int PerMinute, float Damage)
{
    /// <summary>Written into save files: never change them.</summary>
    public const string Id = "grossetomod:smg", MagazineId = "grossetomod:smgmag";
    /// <summary>In save files too: a magazine is so many rounds.</summary>
    public const int Rounds = 25;
    /// <summary>Metres. The game's own shots are heard from 25.</summary>
    public const float HeardFrom = 45f;
    private const float NewBurst = 0.6f;

    /// <summary>Seconds between two rounds.</summary>
    public float Cooldown => 60f / PerMinute;

    /// <summary>The next round is waiting, as when the player clicks too early with the game's guns. An empty gun has to be clicked again.</summary>
    public static bool Goes(bool pulled, bool free, int rounds) => pulled && free && rounds > 0;

    /// <param name="since">Seconds since the round before.</param>
    public static bool Starts(float since) => since > NewBurst;
}
