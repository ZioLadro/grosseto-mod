using System.Numerics;
using GrossetoMod.Core.Map;

namespace GrossetoMod.Core.Police;

/// <summary>Every line the cars of the station drive along. They start and end with the rear axle, as <see cref="Drive"/> does.</summary>
public sealed class PoliceRoads
{
    /// <summary>Between the axles of the police car of the game, in metres.</summary>
    public const float Wheelbase = 2.9f;
    /// <summary>From the middle of the road to the middle of the car.</summary>
    private const float Lane = 0.85f;
    /// <summary>From the yard to the point where the car is straight on the road.</summary>
    private const float Joining = 14f;

    private readonly RoadMap _roads;
    private readonly StationFront _station;
    private readonly Obstacles? _obstacles;
    private readonly Vector2 _out;

    /// <param name="obstacles">Null while the town is being built: the lines then follow the middle of the streets.</param>
    public PoliceRoads(RoadMap roads, StationFront station, Obstacles? obstacles = null)
    {
        (_roads, _station, _obstacles) = (roads, station, obstacles);
        _out = Vector2.Normalize(Flat(station.Door.Out));
        Ring = new Track(roads.Ring, true, Lane);
    }

    /// <summary>Around the walls, on the right side of the road.</summary>
    public Track Ring { get; }
    public int Places => _station.Parking.Count;

    /// <summary>From a parking place to the ring. In reverse it is the way back in.</summary>
    public Track Leave(int place)
    {
        var (rear, ahead) = Yard(place);
        var join = Ring.Closest(ahead);
        return new Track(new[] { rear, ahead, Ring.PointAt(join + Joining * 0.45f), Ring.PointAt(join + Joining) });
    }

    /// <summary>Where on the ring the rear axle is when <see cref="Leave"/> is over, and where it must be to come back in.</summary>
    public float Joined(int place)
    {
        var leave = Leave(place);
        return Ring.Closest(leave.PointAt(leave.Length - Wheelbase));
    }

    /// <summary>From a parking place into the town, as near to a spot as the streets go.</summary>
    public Track Into(int place, Vector2 spot)
    {
        var (rear, ahead) = Yard(place);
        var way = _roads.Way(ahead, spot);
        if (way.Count < 2) return new Track(new[] { rear, ahead });
        return Eased(new Track(new[] { rear, ahead }.Concat(Trimmed(Ways.Plain(way), spot)).ToList()));
    }

    /// <summary>From the end of <see cref="Into"/> onwards to the ring, without turning round in the street.</summary>
    /// <returns>Null if the only way out is the one it came from.</returns>
    public (Track Track, float Joined)? Outwards(int place, Vector2 spot)
    {
        var (_, ahead) = Yard(place);
        var inwards = _roads.Way(ahead, spot);
        if (inwards.Count < 2) return null;
        var into = Into(place, spot);
        var here = into.PointAt(into.Length - Wheelbase);
        var way = _roads.Way(inwards[^1], ahead, inwards[^2]);
        if (way.Count < 2) return null;
        // The last corners are on the ring: leave them to the curve that joins.
        way = Ways.Plain(way);
        while (way.Count > 2 && Vector2.Distance(Ring.PointAt(Ring.Closest(way[^1])), way[^1]) < 5f) way.RemoveAt(way.Count - 1);
        var join = Ring.Closest(way[^1]);
        var track = Eased(new Track(new[] { here, into.PointAt(into.Length) }.Concat(way).Append(Ring.PointAt(join + 5f)).Append(Ring.PointAt(join + Joining)).ToList()));
        return (track, Ring.Closest(track.PointAt(track.Length - Wheelbase)));
    }

    private (Vector2 Rear, Vector2 Ahead) Yard(int place)
    {
        var middle = Flat(_station.Parking[place]);
        return (middle - _out * Wheelbase / 2f, middle + _out * 5f);
    }

    private Track Eased(Track track) => Ways.Eased(track, _obstacles);

    /// <summary>The way ends beside the spot, not at the next corner.</summary>
    private static List<Vector2> Trimmed(List<Vector2> way, Vector2 spot)
    {
        var last = Streets.Nearest(spot, new[] { way[^2], way[^1] });
        return way.Take(way.Count - 1).Append(Vector2.Distance(last, way[^2]) < 1f ? way[^1] : last).ToList();
    }

    private static Vector2 Flat(Vector3 p) => new(p.X, p.Z);
}
