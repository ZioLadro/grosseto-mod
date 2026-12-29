using System.Numerics;

namespace GrossetoMod.Core.Police;

/// <summary>A car on a <see cref="Track"/>: slows down for bends, for whoever is in the way and for the end.</summary>
public sealed class Drive
{
    private const float Push = 2.6f, Brake = 5f, Grip = 4.5f, Slowest = 1.8f, Look = 24f;
    private readonly Track _track;
    private readonly float _top;
    private readonly float _wheelbase;

    /// <param name="top">Metres in a second on a straight road.</param>
    /// <param name="wheelbase">Metres between the axles.</param>
    /// <param name="from">Where on the track the rear axle starts.</param>
    /// <param name="stop">Where it has to stop. Null: never, on a closed track.</param>
    /// <param name="backwards">In reverse, from <paramref name="from"/> down to <paramref name="stop"/>, still facing the way the track goes.</param>
    public Drive(Track track, float top, float wheelbase, float from = 0f, float? stop = null, bool backwards = false, float speed = 0f)
    {
        (_track, _top, _wheelbase, At, Stop, Backwards, Speed) = (track, top, wheelbase, from, stop, backwards, speed);
        if (stop == null && !track.Closed) Stop = track.Length - wheelbase;
    }

    /// <summary>Metres of the rear axle from the start of the track. Keeps growing on a closed one.</summary>
    public float At { get; private set; }
    public float? Stop { get; private set; }
    public bool Backwards { get; }
    public float Speed { get; private set; }
    public bool Arrived => Stop is { } stop && (Backwards ? At <= stop + 0.02f : At >= stop - 0.02f);

    /// <summary>On a closed track: stop at the next passage by a spot.</summary>
    public void StopAt(float distance)
    {
        while (distance < At + 0.5f) distance += _track.Length;
        Stop = distance;
    }

    /// <summary>Seconds to the end with nobody in the way.</summary>
    public static float Lasting(Track track, float top, float wheelbase)
    {
        const float step = 0.1f;
        var drive = new Drive(track, top, wheelbase);
        var seconds = 0f;
        for (; !drive.Arrived && seconds < 600f; seconds += step) drive.Advance(step);
        return seconds;
    }

    /// <summary>Where the middle of the car will be some metres further on, or further back in reverse.</summary>
    public Vector2 Ahead(float metres) => _track.PointAt(At + _wheelbase / 2f + (Backwards ? -metres : metres));

    /// <param name="clear">Metres of free road ahead of the bumper.</param>
    public void Advance(float seconds, float clear = float.MaxValue)
    {
        if (Arrived) { Speed = 0f; return; }
        var left = Stop is { } stop ? MathF.Abs(stop - At) : float.MaxValue;
        var wanted = Math.Min(Limit(), MathF.Sqrt(2f * Brake * 0.7f * Math.Max(0f, Math.Min(left, clear))));
        // The last centimetres are not worth an endless approach.
        if (left < clear) wanted = Math.Max(wanted, 0.3f);
        Speed = wanted > Speed ? Math.Min(wanted, Speed + Push * seconds) : Math.Max(wanted, Speed - Brake * 1.6f * seconds);
        var step = Math.Min(left, Speed * seconds);
        At += Backwards ? -step : step;
    }

    /// <summary>Middle of the car and the way it faces, in degrees clockwise from the second axis.</summary>
    public (Vector2 Middle, float Degrees) Pose()
    {
        var rear = _track.PointAt(At);
        // The front wheels follow the line, the rear ones follow the front.
        var front = !_track.Closed && At + _wheelbase > _track.Length ? rear + _track.HeadingAt(_track.Length) * _wheelbase : _track.PointAt(At + _wheelbase);
        var way = Vector2.Distance(front, rear) < 0.01f ? _track.HeadingAt(At) : Vector2.Normalize(front - rear);
        return (rear + way * _wheelbase / 2f, MathF.Atan2(way.X, way.Y) * 180f / MathF.PI);
    }

    /// <summary>How far the front wheels are turned, in degrees to the right.</summary>
    public float Steer()
    {
        Vector2 a = _track.HeadingAt(At + _wheelbase * 0.5f), b = _track.HeadingAt(At + _wheelbase * 1.5f);
        return MathF.Atan2(a.Y * b.X - a.X * b.Y, Vector2.Dot(a, b)) * 180f / MathF.PI;
    }

    private float Limit()
    {
        if (Backwards) return Slowest;
        var limit = _top;
        for (var d = 0f; d < Look; d += 2f)
        {
            Vector2 a = _track.HeadingAt(At + d), b = _track.HeadingAt(At + d + 4f);
            var turn = MathF.Acos(Math.Clamp(Vector2.Dot(a, b), -1f, 1f));
            var bend = Math.Max(Slowest, MathF.Sqrt(Grip * 4f / Math.Max(0.02f, turn)));
            limit = Math.Min(limit, MathF.Sqrt(bend * bend + 2f * Brake * 0.5f * Math.Max(0f, d - 2f)));
        }
        return limit;
    }
}
