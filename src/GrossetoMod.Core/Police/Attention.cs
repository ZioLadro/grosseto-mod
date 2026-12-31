using GrossetoMod.Core.Clients;

namespace GrossetoMod.Core.Police;

/// <summary>What makes people talk about a place. The names are part of the save, and text keys.</summary>
public enum Cause { Visit, Evening, Seen, Shots, Chase, Heroin }

/// <summary>What the police do about it.</summary>
public enum Band { Quiet, Watched, Raid }

public sealed class Sign
{
    public Cause Cause { get; set; }
    public int Minute { get; set; }
}

public sealed class PlaceAttention
{
    /// <summary>From 0 to 100.</summary>
    public double Level { get; set; }
    /// <summary>The latest first.</summary>
    public List<Sign> Signs { get; set; } = new();
}

/// <summary>Saved with the game: only add members.</summary>
public sealed class AttentionState
{
    public int Version { get; set; } = 1;
    /// <summary>By property code.</summary>
    public Dictionary<string, PlaceAttention> Places { get; set; } = new();
    public int LastMinute { get; set; }
    /// <summary>The last day on which the police thought about a raid.</summary>
    public int DecidedDay { get; set; } = -1;
}

/// <summary>
/// How much each place of the player in Grosseto is talked about. It grows with clients at the door, more in the evening,
/// with shots, chases, and officers who see a sale; it goes down by itself. From <see cref="WatchedFrom"/> somebody stands
/// in front of it by day; from <see cref="RaidFrom"/> there may be a raid. Clients spread over several places are hardly noticed.
/// </summary>
public sealed class AttentionDesk
{
    public const int Most = 100, WatchedFrom = 40, RaidFrom = 70, AfterRaid = 20;
    /// <summary>Between two raids of any kind, traps included.</summary>
    public const int DaysBetweenRaids = 7;
    public const int DropPerDay = 5, SignsKept = 4;
    /// <summary>When somebody stands in front of a place. The curfew has other plans for them.</summary>
    public const int WatchFrom = 8 * 60, WatchUntil = 20 * 60 + 30;
    /// <summary>Minutes in front of the door, and then away: a client who waits can be served in between.</summary>
    public const int OnDuty = 120, OffDuty = 90;

    private const int DecideAt = 8 * 60, EveningFrom = 19 * 60, EveningUntil = 6 * 60;
    /// <summary>A raid decided in the morning is between ten and nine in the evening.</summary>
    private const int EarliestRaid = 10 * 60, RaidHours = 11;

    private readonly AttentionState _state;
    private readonly double _pace;
    private readonly Func<int, int> _random;

    /// <param name="percent">How fast attention grows, 100 being normal.</param>
    /// <param name="randomBelow">Returns 0..n-1.</param>
    public AttentionDesk(AttentionState state, int percent, Func<int, int> randomBelow) => (_state, _pace, _random) = (state, Math.Max(0, percent) / 100.0, randomBelow);

    /// <summary>Asked before a raid is decided: none is planned, and the last one was long enough ago.</summary>
    public Func<int, bool> RaidAllowed { get; set; } = _ => true;

    /// <summary>A raid on this place, at this minute, for these reasons.</summary>
    public Action<string, int, IReadOnlyList<Cause>> Raid { get; set; } = (_, _, _) => { };

    public static Band BandOf(double level) => level >= RaidFrom ? Band.Raid : level >= WatchedFrom ? Band.Watched : Band.Quiet;

    public static double PointsOf(Cause cause) => cause switch { Cause.Visit => 4, Cause.Evening => 7, Cause.Seen => 10, Cause.Shots => 15, Cause.Heroin => 8, _ => 12 };

    /// <summary>Game minutes in which the same thing counts once.</summary>
    private static int OnceIn(Cause cause) => cause switch { Cause.Shots => 60, Cause.Chase => 6 * 60, _ => 0 };

    /// <summary>In percent, on each morning.</summary>
    public static int ChanceOfRaid(double level) => level < RaidFrom ? 0 : 20 + (int)((Math.Min(level, Most) - RaidFrom) * 4 / 3);

    public double LevelOf(string code) => _state.Places.TryGetValue(code, out var place) ? place.Level : 0;

    public IReadOnlyList<Sign> SignsOf(string code) => _state.Places.TryGetValue(code, out var place) ? place.Signs : Array.Empty<Sign>();

    /// <summary>A sale at the door.</summary>
    /// <param name="seen">An officer was looking.</param>
    /// <param name="heroin">Whoever comes for that is noticed by the whole street.</param>
    public void Sold(string code, int minute, bool seen, bool heroin = false)
    {
        if (heroin) Notice(code, Cause.Heroin, minute);
        Notice(code, minute % GameClock.Day is >= EveningFrom or < EveningUntil ? Cause.Evening : Cause.Visit, minute);
        if (seen) Notice(code, Cause.Seen, minute);
    }

    /// <returns>False if it is the same thing as a moment ago.</returns>
    public bool Notice(string code, Cause cause, int minute)
    {
        if (_pace <= 0) return false;
        if (!_state.Places.TryGetValue(code, out var place)) _state.Places[code] = place = new PlaceAttention();
        if (place.Signs.Any(s => s.Cause == cause && minute < s.Minute + OnceIn(cause))) return false;
        place.Level = Math.Min(Most, place.Level + PointsOf(cause) * _pace);
        place.Signs.Insert(0, new Sign { Cause = cause, Minute = minute });
        // Whatever counts once in a while must be remembered that long, whatever comes after it.
        for (var i = place.Signs.Count - 1; i >= SignsKept; i--)
            if (minute >= place.Signs[i].Minute + OnceIn(place.Signs[i].Cause)) place.Signs.RemoveAt(i);
        return true;
    }

    /// <param name="owned">Codes of the player's places in Grosseto.</param>
    public void Tick(int minute, IReadOnlyCollection<string> owned)
    {
        // A clock that goes back, as with a debug key, takes nothing away.
        var passed = _state.LastMinute == 0 ? 0 : Math.Max(0, minute - _state.LastMinute);
        _state.LastMinute = minute;
        foreach (var place in _state.Places.Values) place.Level = Math.Max(0, place.Level - DropPerDay * passed / (double)GameClock.Day);
        var day = GameClock.DayOf(minute);
        if (day == _state.DecidedDay || minute % GameClock.Day < DecideAt) return;
        _state.DecidedDay = day;
        if (!RaidAllowed(minute)) return;
        foreach (var (code, place) in _state.Places.Where(p => owned.Contains(p.Key)).OrderByDescending(p => p.Value.Level).ToList())
        {
            if (_random(100) >= ChanceOfRaid(place.Level)) continue;
            var at = Math.Max(minute + 60, day * GameClock.Day + EarliestRaid + _random(RaidHours * 60));
            Raid(code, at, place.Signs.Select(s => s.Cause).Distinct().ToList());
            return;
        }
    }

    /// <summary>After any raid the police leave a place alone for a while.</summary>
    public void Raided(string code)
    {
        if (_state.Places.TryGetValue(code, out var place)) place.Level = Math.Min(place.Level, AfterRaid);
    }

    /// <summary>Whether it is time to stand in front of a door. Every day the turns are at other hours.</summary>
    public static bool Watching(int minute)
    {
        var time = minute % GameClock.Day;
        return time is >= WatchFrom and < WatchUntil && (time - WatchFrom + GameClock.DayOf(minute) * 50) % (OnDuty + OffDuty) < OnDuty;
    }

    /// <summary>The places somebody should be standing in front of now, the most talked about first.</summary>
    public IReadOnlyList<string> Watched(int minute, IReadOnlyCollection<string> owned) =>
        !Watching(minute) ? Array.Empty<string>()
            : _state.Places.Where(p => p.Value.Level >= WatchedFrom && owned.Contains(p.Key)).OrderByDescending(p => p.Value.Level).Select(p => p.Key).ToList();
}
