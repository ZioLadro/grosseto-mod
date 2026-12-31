using System.Numerics;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Police;

namespace GrossetoMod.Tests;

public static class CarTests
{
    private const float Axles = PoliceRoads.Wheelbase;
    private static readonly string[] Homes = { "flat, door", "grossetomod_workshop, door", "grossetomod_garage, door", "grossetomod_warehouse, door" };
    private static readonly Lazy<(MapMesh Town, PoliceRoads Roads, Obstacles Walls, Vector2 Flat)> World = new(() =>
    {
        var town = PoliceTests.Town.Value;
        var walls = new Obstacles(town.Solid);
        var door = town.Places.First(p => p.Name == "flat, door").At;
        return (town, new PoliceRoads(town.Roads!, town.Station!, walls), walls, new Vector2(door.X, door.Z));
    });

    /// <summary>Drives to the end and looks at every step.</summary>
    private static float Run(Drive drive, Action<Vector2, float>? look = null)
    {
        const float step = 0.05f;
        var seconds = 0f;
        for (; !drive.Arrived; seconds += step)
        {
            Check.True(seconds < 400f, "never arrives");
            var before = drive.Pose();
            drive.Advance(step);
            var now = drive.Pose();
            Check.True(Vector2.Distance(before.Middle, now.Middle) < 0.75f, $"jumps at {now.Middle}");
            Check.True(MathF.Abs(MathF.IEEERemainder(now.Degrees - before.Degrees, 360f)) < 9f, $"spins at {now.Middle}");
            look?.Invoke(now.Middle, now.Degrees);
        }
        return seconds;
    }

    /// <summary>The whole car except the bumpers and the mirrors: they may brush a wall.</summary>
    private static void StaysClear(Vector2 middle, float degrees)
    {
        var (sin, cos) = MathF.SinCos(degrees * MathF.PI / 180f);
        Vector2 ahead = new(sin, cos), right = new(cos, -sin);
        for (var z = -2f; z <= 2f; z += 0.5f)
        for (var x = -0.7f; x <= 0.71f; x += 0.35f)
            Check.True(World.Value.Walls.Free(middle + ahead * z + right * x), $"runs into something at {middle}");
    }

    public static void ATrackIsMeasuredInMetresAndClosesOnItself()
    {
        var square = new[] { new Vector2(0f, 0f), new Vector2(40f, 0f), new Vector2(40f, 40f), new Vector2(0f, 40f) };
        var ring = new Track(square, true);
        Check.True(ring.Length is > 145f and < 160f, $"{ring.Length} m");
        Check.True(Vector2.Distance(ring.PointAt(3f), ring.PointAt(3f + ring.Length)) < 0.01f, "does not close");
        Check.True(MathF.Abs(ring.Closest(ring.PointAt(70f)) - 70f) < 0.1f, "closest point");
        // Going anticlockwise the right side is outside.
        Check.True(new Track(square, true, 1f).PointAt(20f).Y < -0.6f, "wrong side of the road");
        var line = new Track(new[] { Vector2.Zero, new Vector2(0f, 10f) });
        Check.True(MathF.Abs(line.Length - 10f) < 0.01f && line.HeadingAt(0f) == Vector2.UnitY && line.PointAt(99f).Y == line.PointAt(10f).Y, "straight line");
    }

    public static void ACarSlowsDownForBendsAndPeople()
    {
        var track = new Track(new[] { Vector2.Zero, new Vector2(0f, 60f), new Vector2(60f, 60f) });
        var drive = new Drive(track, 10f, Axles);
        float top = 0f, bend = 99f;
        while (!drive.Arrived)
        {
            drive.Advance(0.05f);
            top = Math.Max(top, drive.Speed);
            if (Vector2.Distance(drive.Pose().Middle, new Vector2(1f, 59f)) < 3f) bend = Math.Min(bend, drive.Speed);
        }
        Check.True(top > 9f && bend < 6f, $"top {top}, bend {bend}");
        // Somebody 12 metres ahead: it stops before them and goes on when they leave.
        drive = new Drive(track, 10f, Axles);
        for (var i = 0; i < 60; i++) drive.Advance(0.05f);
        var stop = drive.At + 12f;
        for (var i = 0; i < 200; i++) drive.Advance(0.05f, Math.Max(0f, stop - drive.At));
        Check.True(drive.At <= stop + 0.3f && drive.Speed < 0.3f, $"{drive.At} of {stop}, speed {drive.Speed}");
        Check.True(Run(drive) > 1f, "does not go on");
    }

    public static void ACarOnTheRingStopsWhereItIsTold()
    {
        var ring = World.Value.Roads.Ring;
        var drive = new Drive(ring, 9f, Axles, ring.Length - 20f);
        Check.True(drive.Stop == null, "should go on for ever");
        drive.StopAt(30f);
        Run(drive);
        Check.True(MathF.Abs(drive.At - ring.Length - 30f) < 0.1f, $"stopped at {drive.At}");
    }

    public static void TheRingGoesRoundTheWallsOnFreeRoads()
    {
        var (town, roads, _, _) = World.Value;
        Check.True(roads.Ring.Length is > 1000f and < 1600f, $"{roads.Ring.Length} m");
        for (var d = 0f; d < roads.Ring.Length; d += 2f) Check.True(!Outline.Contains(town.Outer, roads.Ring.PointAt(d)), $"inside the walls after {d} m");
        // Round the whole town: it is seen from its middle in every direction.
        var sides = Enumerable.Range(0, (int)roads.Ring.Length).Select(d => roads.Ring.PointAt(d) - new Vector2(25f, 80f)).Select(p => (int)((MathF.Atan2(p.Y, p.X) + MathF.PI) / (MathF.PI / 6f))).Distinct().Count();
        Check.True(sides >= 12, $"only {sides} sides");
        var drive = new Drive(roads.Ring, 9f, Axles, roads.Joined(0));
        drive.StopAt(roads.Joined(0));
        var seconds = Run(drive, StaysClear);
        Check.True(seconds is > 100f and < 240f, $"{seconds} s");
    }

    public static void EveryCarLeavesTheYardAndComesBack()
    {
        var (town, roads, _, _) = World.Value;
        Check.Equal(CarPlan.Most, roads.Places);
        for (var i = 0; i < roads.Places; i++)
        {
            var leave = roads.Leave(i);
            var start = new Drive(leave, 9f, Axles).Pose().Middle;
            Check.True(Vector2.Distance(start, new(town.Station!.Parking[i].X, town.Station.Parking[i].Z)) < 0.1f, "not in its place");
            var drive = new Drive(leave, 9f, Axles);
            Run(drive, StaysClear);
            // From one line to the next without a jump.
            var ring = new Drive(roads.Ring, 9f, Axles, roads.Joined(i)).Pose();
            Check.True(Vector2.Distance(ring.Middle, drive.Pose().Middle) < 0.7f, $"car {i} jumps onto the ring");
            var back = new Drive(leave, 9f, Axles, leave.Length - Axles, 0f, true);
            Run(back, StaysClear);
            Check.True(Vector2.Distance(back.Pose().Middle, start) < 0.1f, "does not come back");
        }
    }

    public static void TheRaidCarReachesEveryHomeAndGetsOutAgain()
    {
        foreach (var name in Homes)
            try { Raid(World.Value.Town.Places.First(p => p.Name == name).At); }
            catch (Exception e) { throw new Exception($"{name}: {e.Message}"); }
    }

    public static void NoCheckpointStandsInTheWayOfThePolice()
    {
        var (town, roads, _, _) = World.Value;
        var ways = new List<Track> { roads.Ring };
        foreach (var home in Homes.Select(h => town.Places.First(p => p.Name == h).At).Select(at => new Vector2(at.X, at.Z)))
        {
            ways.Add(roads.Into(CarPlan.RaidCar, home));
            if (roads.Outwards(CarPlan.RaidCar, home) is { } way) ways.Add(way.Track);
        }
        foreach (var point in town.Checkpoints)
            foreach (var (kind, at, degrees) in point.Things.Where(t => t.Kind == Prop.PoliceBarrier))
            {
                var yaw = degrees * MathF.PI / 180f;
                var along = new Vector2(MathF.Cos(yaw), -MathF.Sin(yaw));
                var near = ways.Min(way => Enumerable.Range(-3, 7).Min(i => Streets.Distance(new Vector2(at.X, at.Z) + along * i * 0.58f, way.Cut(0f, way.Length))));
                Check.True(near > 1.2f, $"{point.Gate}: the cars pass {near:0.0} m from a barrier");
            }
    }

    private static void Raid(Vector3 door)
    {
        var (roads, flat) = (World.Value.Roads, new Vector2(door.X, door.Z));
        var into = new Drive(roads.Into(CarPlan.RaidCar, flat), 11f, Axles);
        var seconds = Run(into, StaysClear);
        Check.True(MathF.Abs(seconds - Drive.Lasting(roads.Into(CarPlan.RaidCar, flat), 11f, Axles)) < 1f, "the estimate is wrong");
        Check.True(Vector2.Distance(into.Pose().Middle, flat) < 20f, $"{Vector2.Distance(into.Pose().Middle, flat)} m from the door");
        var way = roads.Outwards(CarPlan.RaidCar, flat) ?? throw new Exception("no way out");
        var outwards = new Drive(way.Track, 9f, Axles);
        Check.True(Vector2.Distance(outwards.Pose().Middle, into.Pose().Middle) < 0.7f, "jumps when it leaves");
        Run(outwards, StaysClear);
        Check.True(Vector2.Distance(new Drive(roads.Ring, 9f, Axles, way.Joined).Pose().Middle, outwards.Pose().Middle) < 0.7f, "jumps onto the ring");
    }

    public static void MoreCarsAtNightAndTheRaidCarAtHomeByDay()
    {
        int Hours(int from, int to) => Enumerable.Range(0, CarPlan.Most).Sum(c => Enumerable.Range(from, to - from).Count(m => CarPlan.IsOut(c, 5 * 24 * 60 + m)));
        Check.True(Hours(20 * 60, 24 * 60) + Hours(0, 5 * 60) > 2 * Hours(5 * 60, 20 * 60), "not busier at night");
        Check.True(Enumerable.Range(6 * 60, 14 * 60).All(m => !CarPlan.IsOut(CarPlan.RaidCar, m)), "the raid car is away by day");
        Check.True(!CarPlan.IsOut(CarPlan.Most, 23 * 60), "a car too many");
    }

    public static void TheSeizureWaitsForTheOfficersButNotForEver()
    {
        var hyland = new RaidClock(100f, 30f);
        Check.True(!hyland.Due(129f, true) && hyland.Due(130f, false) && hyland.Expected(80f) == 30, "Hyland Point has changed");
        var town = new RaidClock(100f, 30f, 120f);
        Check.True(!town.Due(120f, true) && town.Due(131f, true) && !town.Due(200f, false) && town.Due(220f, false), "Grosseto");
        Check.True(town.Expected(46f) == 46 && town.Expected(5f) == 30 && town.Expected(500f) == 120, "what the player is told");
        Check.True(new RaidClock(0f, 60f, 20f).Due(60f, false), "a limit below the minimum");
    }
}
