namespace GrossetoMod.Core.Clients;

/// <summary>Who comes to the player's door: friends only, and only while they stay friends. Relations go from 0 to 5.</summary>
public sealed record HomeVisits(float OpenAt, float SuspendBelow)
{
    /// <summary>Follows the relation. True while the client is willing to come.</summary>
    public bool Update(ClientsState state, string clientId, float relation)
    {
        if (relation >= OpenAt)
        {
            if (!state.HomeVisits.Contains(clientId)) state.HomeVisits.Add(clientId);
            state.VisitsSuspended.Remove(clientId);
            return true;
        }
        if (!state.HomeVisits.Contains(clientId)) return false;
        if (relation < SuspendBelow && !state.VisitsSuspended.Contains(clientId)) state.VisitsSuspended.Add(clientId);
        return !state.VisitsSuspended.Contains(clientId);
    }

    /// <summary>The relation a client of the first version goes on with: they all started from 2, below the new limit.</summary>
    public float Carried(float relation) => relation >= OldStart ? Math.Max(relation, SuspendBelow) : relation;

    private const float OldStart = 2f;

    /// <summary>Saves of the first version: whoever was already a client keeps coming.</summary>
    /// <returns>True if there was something to convert.</returns>
    public static bool Migrate(ClientsState state, IEnumerable<string> unlocked)
    {
        if (state.Version >= ClientsState.Current) return false;
        foreach (var id in unlocked)
            if (!state.HomeVisits.Contains(id)) state.HomeVisits.Add(id);
        state.Version = ClientsState.Current;
        return true;
    }
}
