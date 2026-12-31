namespace GrossetoMod.Core.Police;

public enum RadioNews { None, Starts, Through, Cut }

/// <summary>
/// One player on the run: whoever has been after them for a while asks for help by radio. It takes a moment, and who
/// stops the officer meanwhile stops the call. Once for every chase.
/// </summary>
public sealed class RadioCall
{
    /// <summary>As long as people of the game take to call the police.</summary>
    public const float Lasts = 4f;

    private float? _chasedSince, _callingSince;
    private bool _done;

    public bool Calling => _callingSince != null;

    /// <param name="now">Real seconds.</param>
    /// <param name="chased">Whether the police are after the player at all.</param>
    /// <param name="officer">Whether an officer is on their feet and at their heels. During a call: the one who calls.</param>
    /// <param name="after">Seconds of chase before the call.</param>
    public RadioNews Tick(float now, bool chased, bool officer, float after)
    {
        if (!chased)
        {
            var cut = Calling;
            (_chasedSince, _callingSince, _done) = (null, null, false);
            return cut ? RadioNews.Cut : RadioNews.None;
        }
        if (_done) return RadioNews.None;
        if (_callingSince is { } since)
        {
            if (!officer)
            {
                // Another one has to begin again.
                (_callingSince, _chasedSince) = (null, now);
                return RadioNews.Cut;
            }
            if (now - since < Lasts) return RadioNews.None;
            (_callingSince, _done) = (null, true);
            return RadioNews.Through;
        }
        _chasedSince ??= now;
        if (!officer || now - _chasedSince < after) return RadioNews.None;
        _callingSince = now;
        return RadioNews.Starts;
    }
}
