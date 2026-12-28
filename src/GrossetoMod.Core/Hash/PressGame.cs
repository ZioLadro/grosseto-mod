namespace GrossetoMod.Core.Hash;

/// <summary>
/// The manual press: heat follows the dial slowly and wanders a little, pressure grows while the lever is down and
/// leaks away. Both are abstract gauges from 0 to 1. The result depends on how long both stay in their green zones.
/// </summary>
public sealed class PressGame
{
    public const float HeatLow = 0.56f, HeatHigh = 0.8f, PressureLow = 0.54f, PressureHigh = 0.82f;
    /// <summary>The time to find the green zones, before the clock starts anyway.</summary>
    public const float WarmUpSeconds = 10f;
    public const float PerfectShare = 0.85f, NormalShare = 0.4f;
    private const float HeatDelay = 1.4f, Wander = 0.06f, WanderSpeed = 0.9f, Pump = 0.7f, Leak = 0.1f;

    private readonly float _seconds, _phase;
    private float _time, _counted, _green;
    private bool _counting;

    /// <param name="seconds">How long the gauges must be held.</param>
    /// <param name="phase">Any number: makes the heat wander differently each time.</param>
    public PressGame(float seconds, float phase)
    {
        _seconds = Math.Max(1f, seconds);
        _phase = phase;
    }

    public float Heat { get; private set; }
    public float Pressure { get; private set; }
    public bool HeatIsGreen => Heat is >= HeatLow and <= HeatHigh;
    public bool PressureIsGreen => Pressure is >= PressureLow and <= PressureHigh;
    public float Progress => Math.Min(1f, _counted / _seconds);
    public bool Finished => _counted >= _seconds;

    public PressResult Result => (_green / _seconds) switch
    {
        >= PerfectShare => PressResult.Perfect,
        >= NormalShare => PressResult.Normal,
        _ => PressResult.Poor,
    };

    /// <param name="dial">From 0 (off) to 1.</param>
    /// <param name="lever">From 0 (up) to 1 (down).</param>
    public void Step(float seconds, float dial, float lever)
    {
        // A slow frame must not jump over a zone.
        while (seconds > 0f && !Finished)
        {
            var step = Math.Min(seconds, 0.05f);
            seconds -= step;
            Advance(step, Math.Clamp(dial, 0f, 1f), Math.Clamp(lever, 0f, 1f));
        }
    }

    private void Advance(float step, float dial, float lever)
    {
        _time += step;
        var target = dial + (dial > 0f ? Wander * MathF.Sin(_time * WanderSpeed + _phase) : 0f);
        Heat = Math.Clamp(Heat + (target - Heat) * (1f - MathF.Exp(-step / HeatDelay)), 0f, 1f);
        Pressure = Math.Clamp(Pressure + (lever * Pump - Leak) * step, 0f, 1f);
        var green = HeatIsGreen && PressureIsGreen;
        _counting |= green || _time >= WarmUpSeconds;
        if (!_counting) return;
        _counted += step;
        if (green) _green += step;
    }
}
