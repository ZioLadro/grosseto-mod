using GrossetoMod.Core.Hash;

namespace GrossetoMod.Core.Pills;

public enum Stroke { None, Good, Bad }

/// <summary>
/// The pill press: pressure grows while the lever is down, and letting it go ends the stroke. A stroke is good if the
/// pressure was in the green zone at that moment. Each one is faster than the last, with the zone somewhere else.
/// </summary>
public sealed class PillGame
{
    public const int Strokes = 5, NormalFrom = 3;
    private const float Down = 0.6f, Up = 0.35f, FirstSpeed = 0.55f, Faster = 0.09f, FirstWidth = 0.22f, Narrower = 0.02f, Lowest = 0.45f, Highest = 0.93f, Fall = 3f;

    private readonly float[] _centers = new float[Strokes];
    private bool _pressing, _spent;

    /// <param name="next">From 0 to 1, a new one at each call.</param>
    public PillGame(Func<double> next)
    {
        for (var i = 0; i < Strokes; i++)
        {
            var half = WidthOf(i) / 2f;
            _centers[i] = Lowest + half + (float)next() * (Highest - Lowest - 2f * half);
        }
    }

    public int Done { get; private set; }
    public int Good { get; private set; }
    public float Pressure { get; private set; }
    public bool Finished => Done >= Strokes;

    /// <summary>The green zone of the stroke under way.</summary>
    public (float Low, float High) Zone
    {
        get
        {
            var i = Math.Min(Done, Strokes - 1);
            return (_centers[i] - WidthOf(i) / 2f, _centers[i] + WidthOf(i) / 2f);
        }
    }

    public PressResult Result => Good >= Strokes ? PressResult.Perfect : Good >= NormalFrom ? PressResult.Normal : PressResult.Poor;

    private static float WidthOf(int stroke) => FirstWidth - Narrower * stroke;

    /// <param name="lever">From 0 (up) to 1 (down).</param>
    /// <returns>How the stroke that has just ended went.</returns>
    public Stroke Step(float seconds, float lever)
    {
        if (Finished) return Stroke.None;
        // After too much pressure the lever has to come up before the next stroke.
        if (_spent) _spent = lever > Up;
        if (_spent || !_pressing && lever < Down)
        {
            Pressure = Math.Max(0f, Pressure - Fall * seconds);
            return Stroke.None;
        }
        if (!_pressing) (_pressing, Pressure) = (true, 0f);
        if (lever <= Up)
        {
            var (low, high) = Zone;
            return End(Pressure >= low && Pressure <= high);
        }
        Pressure += (FirstSpeed + Faster * Done) * seconds;
        if (Pressure < 1f) return Stroke.None;
        Pressure = 1f;
        _spent = true;
        return End(false);
    }

    private Stroke End(bool good)
    {
        _pressing = false;
        Done++;
        if (good) Good++;
        return good ? Stroke.Good : Stroke.Bad;
    }
}
