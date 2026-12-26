using GrossetoMod.Core.Net;

namespace GrossetoMod.Core.Clients;

/// <summary>
/// Host side of a sale. Two players can stand in front of the same client: the first who asks gets the
/// deal for a few seconds, swaps goods and money on their own PC and reports back.
/// </summary>
public sealed class SaleDesk
{
    /// <summary>The host's own player.</summary>
    public const ulong Host = 0;

    /// <summary>A player who vanishes must not block the client for long.</summary>
    public const double HoldSeconds = 10;

    /// <summary>Shorter than the hold, so a late permission is never used.</summary>
    public const double AnswerSeconds = 5;

    private readonly VisitDesk _visits;
    private readonly Dictionary<string, (ulong player, int token, double until)> _held = new();

    public SaleDesk(VisitDesk visits) => _visits = visits;

    /// <summary>A sale is going on: the client does not lose patience now.</summary>
    public bool IsHeld(string clientId, double now) => _held.TryGetValue(clientId, out var hold) && now < hold.until;

    /// <returns>The answer for the player, or null if none is needed.</returns>
    public DealStep? Handle(ulong player, DealMessage message, double now)
    {
        var (id, token) = (message.ClientId, message.Token);
        var waiting = _visits.VisitOf(id) is { Stage: VisitStage.Waiting } visit && visit.DeadlineMinute == token ? visit : null;
        var held = IsHeld(id, now);
        var mine = held && _held[id].player == player && _held[id].token == token;
        switch (message.Step)
        {
            case DealStep.Ask:
                if (waiting == null || (held && !mine)) return DealStep.Refused;
                _held[id] = (player, token, now + HoldSeconds);
                return DealStep.Granted;
            case DealStep.Done when mine:
                _held.Remove(id);
                if (waiting != null) _visits.Sold(id, Math.Clamp(message.Quality, waiting.MinQuality, 4));
                return null;
            case DealStep.GivenUp when mine:
                _held.Remove(id);
                return null;
            case DealStep.SendAway when waiting != null && !held:
                _visits.SentAway(id);
                return null;
            default:
                return null;
        }
    }
}
