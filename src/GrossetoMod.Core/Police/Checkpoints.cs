using System.Numerics;
using GrossetoMod.Core.Clients;
using GrossetoMod.Core.Map;

namespace GrossetoMod.Core.Police;

/// <summary>Barriers and cones at a gate, with a way through in the middle, and two officers behind them.</summary>
/// <param name="Start">Where the ground begins on which people are stopped. It goes on for <see cref="Deep"/> metres.</param>
public sealed record Checkpoint(string Gate, IReadOnlyList<(Prop Kind, Vector3 At, float Degrees)> Things, Vector2 Start, Vector2 Ahead, float Deep, float Half)
{
    /// <summary>Metres between the two barriers: a car passes, and so do people side by side.</summary>
    public const float Lane = 3.4f;
    public const float BarrierLong = 3.5f;
    private const float Tall = 3f;

    public bool Stops(Vector3 at)
    {
        var from = new Vector2(at.X, at.Z) - Start;
        var along = Vector2.Dot(from, Ahead);
        return at.Y < Tall && along >= 0f && along <= Deep && MathF.Abs(Vector2.Dot(from, new Vector2(Ahead.Y, -Ahead.X))) <= Half;
    }
}

/// <summary>By day one gate of the town has a checkpoint, never the same as the day before: the other two are free.</summary>
public static class CheckpointPlan
{
    public const int Officers = 2;

    /// <summary>The hours of the checkpoints of Hyland Point.</summary>
    public const int From = 8 * 60, Until = 20 * 60;

    private static readonly float[] Angles = { 0f, 30f, 60f, 75f };

    /// <param name="minute">Absolute, see <see cref="GameClock"/>.</param>
    public static string? GateAt(int minute)
    {
        var (day, time) = (GameClock.DayOf(minute), minute % GameClock.Day);
        var gates = CurfewPlan.Posts;
        return time is >= From and < Until ? gates[(day + day / gates.Count) % gates.Count].Gate : null;
    }

    public static CurfewPlan.Post PostOf(string gate, int officer) => new($"{gate}, check {officer + 1}", new[] { $"{gate}, check {officer + 1}" });

    /// <summary>At the end of the town, when everything stands in its place.</summary>
    internal static void Build(MapMesh mesh)
    {
        foreach (var gate in CurfewPlan.Posts.Select(p => p.Gate))
        {
            // The place outside a vaulted gate looks into the town; at Porta Nuova there is no vault.
            var vault = mesh.Places.FirstOrDefault(p => p.Name == gate + ", outside");
            var place = vault.Name != null ? vault : mesh.Places.First(p => p.Name == gate);
            var angle = place.Degrees * MathF.PI / 180f;
            var ahead = new Vector2(MathF.Sin(angle), MathF.Cos(angle));
            var right = new Vector2(ahead.Y, -ahead.X);
            var middle = new Vector2(place.At.X, place.At.Z);
            var taken = Around(mesh, place.At);
            // Square across the way where there is room, otherwise like a funnel. As near as possible to the known place.
            var (line, left, back) = (from d in Enumerable.Range(-12, 25).Select(i => i * 0.5f)
                                      where vault.Name == null || d <= 2f
                                      let at = middle + ahead * d
                                      where Clear(at)
                                      from l in Angles
                                      from r in Angles
                                      where Fits(at, -1f, l) && Fits(at, 1f, r)
                                      orderby l + r, MathF.Abs(d)
                                      select (at, l, r)).Cast<(Vector2, float, float)?>().FirstOrDefault() ?? throw new InvalidOperationException($"no room for a checkpoint at {gate}");
            var things = new List<(Prop, Vector3, float)>();
            foreach (var (side, turn) in new[] { (-1f, left), (1f, back) })
            {
                things.Add((Prop.PoliceBarrier, Shapes.Ground(On(line, side, turn, Checkpoint.BarrierLong / 2f)), place.Degrees + side * turn));
                foreach (var before in new[] { -1.4f, -2.8f }) things.Add((Prop.Cone, Shapes.Ground(line + right * side * Checkpoint.Lane / 2f + ahead * before), 0f));
            }
            for (var i = 0; i < Officers; i++)
            {
                // One looks at who comes in, the other at who goes out.
                var at = line + right * (i == 0 ? 1f : -1f) * 2.5f + ahead * 1.3f;
                mesh.Places.Add((PostOf(gate, i).Gate, Shapes.Ground(at, 0.1f), place.Degrees + (i == 0 ? 0f : 180f)));
            }
            var inside = mesh.Places.FirstOrDefault(p => p.Name == gate + ", inside");
            mesh.Checkpoints.Add(vault.Name != null
                ? new Checkpoint(gate, things, middle + ahead * 4f, ahead, Vector2.Distance(middle, new Vector2(inside.At.X, inside.At.Z)) - 5.5f, 3.2f)
                : new Checkpoint(gate, things, line - ahead * 2f, ahead, 4f, Checkpoint.Lane / 2f + Checkpoint.BarrierLong));

            // Along a barrier, from its end at the lane.
            Vector2 On(Vector2 at, float side, float turn, float far)
            {
                var angle = turn * MathF.PI / 180f;
                return at + right * side * (Checkpoint.Lane / 2f + far * MathF.Cos(angle)) - ahead * far * MathF.Sin(angle);
            }

            bool Free(Vector2 spot) => taken.Free(spot) && mesh.Props.All(p => Vector2.Distance(new Vector2(p.At.X, p.At.Z), spot) > 0.8f);

            // Close together: walls are only lines for whoever looks at the ground, and it must not step over one.
            bool Fits(Vector2 at, float side, float turn) => Enumerable.Range(0, 36).All(i => new[] { -0.2f, 0f, 0.2f }.All(d => Free(On(at, side, turn, i * 0.1f) + ahead * d)));

            // For the cones before the barriers and the officers behind them.
            bool Clear(Vector2 at) => Enumerable.Range(-12, 25).All(i => Enumerable.Range(-6, 11).All(k => Free(at + right * i * 0.25f + ahead * k * 0.5f)));
        }
    }

    private static Obstacles Around(MapMesh mesh, Vector3 middle)
    {
        var near = new List<Vector3>();
        for (var i = 0; i + 2 < mesh.Solid.Count; i += 3)
            if (Enumerable.Range(0, 3).Any(k => Vector3.Distance(mesh.Solid[i + k], middle) < 45f)) near.AddRange(new[] { mesh.Solid[i], mesh.Solid[i + 1], mesh.Solid[i + 2] });
        return new Obstacles(near);
    }
}
