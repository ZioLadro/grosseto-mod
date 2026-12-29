namespace GrossetoMod.Core.Clients;

/// <summary>What a change of the relation makes a client write. The names, in lower case, are text keys.</summary>
public enum RelationNews { Visits, Suspended, Back, Introduce }

/// <summary>
/// Who comes to the player's door: friends only, and only while they stay friends. And who has given the player a name
/// to save with the number. Relations go from 0 to 5.
/// </summary>
public sealed record HomeVisits(float OpenAt, float SuspendBelow, float SavedAt = 5f)
{
    /// <summary>Follows the relation. Each piece of news comes out once: whoever calls this must write it.</summary>
    public List<RelationNews> Follow(ClientsState state, string clientId, float relation)
    {
        var news = new List<RelationNews>();
        if (relation >= OpenAt)
        {
            if (!state.HomeVisits.Contains(clientId))
            {
                state.HomeVisits.Add(clientId);
                news.Add(RelationNews.Visits);
            }
            else if (state.VisitsSuspended.Remove(clientId)) news.Add(RelationNews.Back);
        }
        else if (relation < SuspendBelow && state.HomeVisits.Contains(clientId) && !state.VisitsSuspended.Contains(clientId))
        {
            state.VisitsSuspended.Add(clientId);
            news.Add(RelationNews.Suspended);
        }
        if (relation >= SavedAt - 0.001f && !state.Saved.Contains(clientId))
        {
            state.Saved.Add(clientId);
            news.Add(RelationNews.Introduce);
        }
        return news;
    }

    /// <summary>Clients who come to the player's door at present.</summary>
    public static bool Comes(ClientsState state, string clientId) => state.HomeVisits.Contains(clientId) && !state.VisitsSuspended.Contains(clientId);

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
