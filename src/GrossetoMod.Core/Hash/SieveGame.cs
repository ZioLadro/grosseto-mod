namespace GrossetoMod.Core.Hash;

/// <summary>Shaking the sieve: each full swing to the other side counts.</summary>
public sealed class SieveGame
{
    public const int MaxPerRun = 20;
    private const float Swing = 0.5f;

    private readonly int _swings;
    private int _done;
    private int _side;

    public SieveGame(int swings) => _swings = Math.Max(1, swings);

    public float Progress => (float)_done / _swings;
    public bool Finished => _done >= _swings;

    /// <param name="position">Of the frame, from -1 (left) to 1 (right).</param>
    /// <returns>True when a swing was completed.</returns>
    public bool Move(float position)
    {
        var side = position >= Swing ? 1 : position <= -Swing ? -1 : 0;
        if (Finished || side == 0 || side == _side) return false;
        // The first side reached is only the start.
        var counts = _side != 0;
        _side = side;
        if (counts) _done++;
        return counts;
    }
}
