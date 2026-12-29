namespace GrossetoMod.Core.Clients;

/// <summary>What the save keeps about the client who can become a dealer.</summary>
public sealed class PartnerState
{
    /// <summary>Units he has bought since the player met him.</summary>
    public int Sold { get; set; }

    /// <summary>He has offered to work for the player. For ever, whatever happens to the relation.</summary>
    public bool Offered { get; set; }

    /// <summary>He works for the player. What follows is also in the game's own files, but S1API does not always bring it back.</summary>
    public bool Hired { get; set; }

    public float Cash { get; set; }

    /// <summary>Ids of the game.</summary>
    public List<string> Customers { get; set; } = new();

    /// <summary>What he carries, one text of the game for each slot in use.</summary>
    public List<string> Goods { get; set; } = new();
}

/// <summary>Dude goes from client to dealer: what it takes, and how he works.</summary>
/// <param name="Units">To sell him first.</param>
/// <param name="Relation">From 0 to 5.</param>
/// <param name="Fee">Paid once, in cash.</param>
/// <param name="LateMinutes">Game minutes he lets go by, from the start of the time agreed with a customer.</param>
public sealed record Partnership(int Units, float Relation, int Fee, int LateMinutes)
{
    public const string Who = "dude";

    /// <summary>Never so late that a customer gives up: what is left of the time when he must go anyway.</summary>
    private const int Spare = 180;

    /// <summary>The highest relation is reached in small steps that do not add up exactly.</summary>
    private const float Almost = 0.001f;

    public bool Friendly(float relation) => relation >= Relation - Almost;

    private bool Ready(PartnerState state, float relation) => state.Sold >= Units && Friendly(relation);

    /// <summary>He has something to say, and has not said it yet.</summary>
    public bool WantsToOffer(PartnerState state, float relation) => !state.Offered && !state.Hired && Ready(state, relation);

    /// <summary>Reliable but slow: the game would send him off as soon as the time agreed begins.</summary>
    /// <param name="left">Minutes before the customer gives up.</param>
    /// <param name="window">Minutes from the start of the time agreed to its end.</param>
    public bool Leaves(int left, int window) => left <= window - LateMinutes || left <= Spare;

    /// <summary>Minutes between two times of the day written as the game does, 2330 for half past eleven.</summary>
    public static int Between(int from, int to)
    {
        static int Minutes(int time) => time / 100 * 60 + time % 100;
        return ((Minutes(to) - Minutes(from)) % 1440 + 1440) % 1440;
    }

    /// <summary>Dude only knows Grosseto, and nobody from Hyland Point can walk there.</summary>
    public static bool CanServe(bool dealerOfTown, bool customerOfTown) => dealerOfTown == customerOfTown;
}
