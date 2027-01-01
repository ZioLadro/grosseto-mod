using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Police;

namespace GrossetoMod.Core.Sting;

/// <summary>When the police may raid a place of the player. It only decides and remembers: the caller carries the raid out.</summary>
public sealed class StingDesk
{
    /// <summary>A raid this late belongs to a time when the module was off.</summary>
    private const int ForgetMinutes = 2 * GameClock.Day;

    private readonly StingState _state;
    private readonly int _daysBetweenRaids;

    public StingDesk(StingState state, int daysBetweenRaids)
    {
        (_state, _daysBetweenRaids) = (state, daysBetweenRaids);
        // Until 0.54 a message from the police could bring one: nothing had drawn them there.
        if (_state.Raid is { Causes.Count: 0 }) _state.Raid = null;
    }

    public void Tick(int minute)
    {
        if (_state.Raid is { } raid && minute > raid.Minute + ForgetMinutes) _state.Raid = null;
    }

    /// <summary>Between two raids, if more than the rules say.</summary>
    public int LeastDays { get; set; }

    public bool RaidAllowed(int minute) => _state.Raid == null
        && (_state.LastRaidMinute is not { } last || minute >= last + Math.Max(_daysBetweenRaids, LeastDays) * GameClock.Day);

    /// <summary>The place has been noticed.</summary>
    public void PlanRaid(Place place, int minute, IEnumerable<Cause> causes) =>
        _state.Raid = new Raid { PlaceCode = place.Code, PlaceName = place.Name, Minute = minute, Causes = causes.ToList() };

    /// <summary>Debug: the planned raid, or one at this place, starts now.</summary>
    public void ForceRaid(Place place, int minute)
    {
        _state.Raid ??= new Raid { PlaceCode = place.Code, PlaceName = place.Name, Causes = { Cause.Visit } };
        _state.Raid.Minute = minute;
    }

    public bool RaidDue(int minute) => _state.Raid is { } raid && minute >= raid.Minute;

    /// <summary>Call it in the same frame that removes the goods, so that no save can hold one without the other.</summary>
    public RaidReport RaidDone(int cash, IEnumerable<LostGoods> goods, int minute)
    {
        var raid = _state.Raid ?? throw new InvalidOperationException("no raid is going on");
        _state.Raid = null;
        _state.LastRaidMinute = minute;
        return _state.Report = new RaidReport
        {
            PlaceName = raid.PlaceName,
            Cash = cash,
            Goods = goods.GroupBy(g => g.Name).Select(g => new LostGoods { Name = g.Key, Units = g.Sum(x => x.Units) })
                .OrderByDescending(g => g.Units).ToList(),
            Causes = raid.Causes,
        };
    }

    public void CancelRaid() => _state.Raid = null;

    public void ReportRead() => _state.Report = null;
}
