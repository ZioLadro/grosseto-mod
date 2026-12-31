using System.Numerics;
using static GrossetoMod.Core.Map.Shapes;

namespace GrossetoMod.Core.Map;

/// <summary>What stands along the houses: bins, parked cars, notice boards. As often as in Hyland Point (see STYLE.md).</summary>
public static class StreetLife
{
    /// <summary>Around Piazza Dante every other wall has something; further away, one in seven.</summary>
    public const float Centre = 62f;

    private enum Thing { Dumpster, Bin, Bags, Crates, Car, Board }

    private static readonly Thing[] Turns = { Thing.Dumpster, Thing.Bin, Thing.Board, Thing.Bags, Thing.Bin, Thing.Crates, Thing.Bin, Thing.Board };

    /// <param name="mesh">With its known places already set: they stay free.</param>
    /// <param name="driven">Where the police pass: what would stand there is left out, and everything else stays where it was.</param>
    public static void Build(MapMesh mesh, MapLayout layout, Rampart rampart, Lots lots, Func<Vector2, bool> taken, Func<Vector2, bool> driven)
    {
        var random = new Random(1987);
        var placed = new List<(Vector2 at, float room)>();
        var stop = new Vector2(PiazzaDante.BusStop.X, PiazzaDante.BusStop.Z);
        var turn = 0;
        foreach (var lot in layout.Buildings)
            for (var i = 0; i < lot.Outline.Count; i++)
            {
                Vector2 a = lot.Outline[i], b = lot.Outline[(i + 1) % lot.Outline.Count], away = Outline.OutOf(lot.Outline, i);
                var length = (b - a).Length();
                if (length < 3f || lots.LooksOnto((a + b) / 2f + away * 0.5f) == Side.Blind || random.Next(((a + b) / 2f).Length() > Centre ? 7 : 3) is var luck && (((a + b) / 2f).Length() > Centre ? luck != 0 : luck == 0)) continue;
                var along = (b - a) / length;
                // Every wall gets its turn: cars where there is room, smaller things elsewhere.
                foreach (var thing in new[] { Thing.Car, Turns[turn % Turns.Length], Thing.Bin })
                {
                    var (half, depth, street) = thing switch
                    {
                        Thing.Car => (2.6f, 1.2f, 4.3f), Thing.Dumpster => (1.2f, 0.75f, 3.6f), Thing.Board => (1.75f, 0.2f, 2.6f), Thing.Bags => (0.7f, 0.45f, 2.6f), Thing.Crates => (0.8f, 0.5f, 2.6f), _ => (0.4f, 0.45f, 2.4f),
                    };
                    if (length < half * 2f + 0.4f) continue;
                    // Near a corner, away from most doors.
                    var x = thing == Thing.Car || random.Next(2) == 0 ? half + 0.2f : length - half - 0.2f;
                    var at = a + along * x + away * depth;
                    bool Clear(Vector2 p) => !lots.Occupied(p) && !rampart.Covers(p) && !taken(p);
                    if (!Enumerable.Range(-2, 5).All(k => Clear(at + along * half * k / 2f) && Clear(at + along * half * k / 2f + away * (street - depth) / 2f) && Clear(at + along * half * k / 2f + away * (street - depth)))) continue;
                    if (Vector2.Distance(at, stop) < half + 4f || placed.Any(p => Vector2.Distance(p.at, at) < p.room + half + 1.8f) || mesh.Places.Any(p => Vector2.Distance(new(p.At.X, p.At.Z), at) < half + 2f)) continue;
                    placed.Add((at, half));
                    var passes = Enumerable.Range(-2, 5).Any(k => driven(at + along * half * k / 2f));
                    // On the steps of a church they would sink in.
                    var raised = Enumerable.Range(-2, 5).Any(k => new[] { -0.4f, 0f, 0.4f }.Any(d => Raised(mesh, at + along * half * k / 2f + away * d)));
                    Put(passes || raised ? new MapMesh() : mesh, thing, at, MathF.Atan2(away.X, away.Y) * 180f / MathF.PI, along, random);
                    turn++;
                    break;
                }
            }
    }

    /// <summary>Whether something to stand on is higher than the street here.</summary>
    private static bool Raised(MapMesh mesh, Vector2 p)
    {
        for (var i = 0; i + 2 < mesh.Solid.Count; i += 3)
        {
            Vector3 a = mesh.Solid[i], b = mesh.Solid[i + 1], c = mesh.Solid[i + 2];
            if (MathF.Abs(a.X - p.X) > 60f || MathF.Abs(a.Z - p.Y) > 60f) continue;
            float Side(Vector3 u, Vector3 v) => (v.X - u.X) * (p.Y - u.Z) - (v.Z - u.Z) * (p.X - u.X);
            float ab = Side(a, b), bc = Side(b, c), ca = Side(c, a), all = ab + bc + ca;
            if (MathF.Abs(all) < 1e-5f || !(ab >= 0f && bc >= 0f && ca >= 0f || ab <= 0f && bc <= 0f && ca <= 0f)) continue;
            if ((a.Y * bc + b.Y * ca + c.Y * ab) / all is > 0.06f and < 2f) return true;
        }
        return false;
    }

    /// <summary>Large adverts for who arrives by road, before each gate.</summary>
    public static void Hoardings(MapMesh mesh, MapLayout layout, Rampart rampart, Lots lots)
    {
        var next = 2;
        foreach (var gate in rampart.Passages)
        foreach (var side in new[] { -1f, 1f })
        {
            const float half = 2.9f;
            bool Free(Vector2 p) => !lots.Near(p, 0.6f) && !rampart.Covers(p) && !layout.Streets.Any(s => Streets.Distance(p, s.Line) < s.Width / 2f + 0.4f) && !mesh.Places.Any(q => Vector2.Distance(new(q.At.X, q.At.Z), p) < 2.5f);
            // The first free spot, going away from the gate.
            var spot = (from back in new[] { 6f, 8f, 10f, 12f } from off in new[] { 7f, 9f, 11f, 13f } select gate.Middle(-back) + gate.Along * side * off)
                .Where(p => Enumerable.Range(-2, 5).All(k => Free(p + gate.Along * half * k / 2f))).Select(p => (Vector2?)p).FirstOrDefault();
            if (spot is not { } at) continue;
            var away = -gate.Inwards;
            var f = Frame.Standing(Ground(at, -0.05f), MathF.Atan2(away.X, away.Y) * 180f / MathF.PI);
            foreach (var x in new[] { -2.2f, 0f, 2.2f }) mesh.Box(f, x - 0.07f, 0f, -0.2f, x + 0.07f, 4.4f, -0.06f, Paint.Iron, true);
            mesh.Box(f, -half, 1.3f, -0.06f, half, 4.35f, 0.02f, 0x6E7478, true);
            foreach (var (y0, y1) in new[] { (1.22f, 1.32f), (4.33f, 4.43f) }) mesh.Box(f, -half - 0.05f, y0, -0.08f, half + 0.05f, y1, 0.08f, Paint.Iron);
            for (var i = 0; i < 3; i++)
            {
                var x = -1.92f + i * 1.92f;
                const float wide = 0.92f;
                mesh.Print(Ads.Posters[next % Ads.Posters.Count], f, x + wide, 1.42f, x - wide, 1.42f + wide * 2f / Ads.PosterShape, 0.03f);
                next += 3;
            }
        }
    }

    private static void Put(MapMesh mesh, Thing thing, Vector2 at, float degrees, Vector2 along, Random random)
    {
        var ground = Ground(at, 0.02f);
        Vector3 Beside(float x, float y = 0f) => ground + Ground(along * x, y);
        switch (thing)
        {
            case Thing.Car: mesh.Place(random.Next(2) == 0 ? Prop.Sedan : Prop.Suv, ground, degrees + 90f + random.Next(-2, 3)); break;
            case Thing.Dumpster: mesh.Place(Prop.Dumpster, ground, degrees + random.Next(-3, 4)); break;
            case Thing.Board: Board(mesh, Frame.Standing(ground, degrees), random); break;
            case Thing.Bags:
                mesh.Place(Prop.GarbageBag, Beside(-0.44f), random.Next(360), true);
                mesh.Place(Prop.GarbageBag, Beside(0.44f), random.Next(360), true);
                break;
            case Thing.Crates:
                mesh.Place(Prop.Crate, Beside(-0.4f), degrees + 4f, true);
                mesh.Place(Prop.Crate, Beside(0.4f), degrees - 9f, true);
                mesh.Place(Prop.Crate, Beside(-0.3f, 0.7f), degrees + 20f, true);
                break;
            default: mesh.Place(Prop.TrashCan, ground, degrees, true); break;
        }
    }

    /// <summary>The town's own board for posters: three on a metal frame.</summary>
    private static void Board(MapMesh mesh, Frame f, Random random)
    {
        var first = random.Next(Ads.Posters.Count);
        mesh.At(Detail.Near, () =>
        {
            foreach (var x in new[] { -1.62f, 1.56f }) mesh.Box(f, x, 0f, -0.03f, x + 0.06f, 2.35f, 0.03f, Paint.Iron);
            mesh.Box(f, -1.6f, 0.75f, -0.02f, 1.6f, 2.3f, 0.02f, 0x6E7478);
            mesh.Box(f, -1.62f, 2.3f, -0.05f, 1.62f, 2.38f, 0.05f, Paint.Iron);
            for (var i = 0; i < 3; i++)
            {
                var x = -1.05f + i * 1.05f;
                // The frame looks at the reader: its right is the reader's left.
                mesh.Print(Ads.Posters[(first + i * 4) % Ads.Posters.Count], f, x + 0.49f, 0.83f, x - 0.49f, 0.83f + 0.98f / Ads.PosterShape, 0.03f);
            }
        });
        mesh.Block(f.At(-1.62f, 0f), f.At(1.62f, 0f), f.At(1.62f, 2.3f));
        mesh.Block(f.At(-1.62f, 0f), f.At(1.62f, 2.3f), f.At(-1.62f, 2.3f));
        mesh.Block(f.At(1.62f, 2.3f), f.At(1.62f, 0f), f.At(-1.62f, 0f));
        mesh.Block(f.At(-1.62f, 2.3f), f.At(1.62f, 2.3f), f.At(-1.62f, 0f));
    }

    private const uint Metal = 0x54758C;

    /// <summary>A bus shelter like those of Hyland Point, with a lit advert on both sides of one end.</summary>
    public static void Shelter(MapMesh mesh, Frame f)
    {
        const float half = 1.7f, deep = 1.3f, high = 2.45f;
        foreach (var x in new[] { -half, half - 0.08f })
        foreach (var z in new[] { 0f, deep - 0.08f })
            mesh.Box(f, x, 0f, z, x + 0.08f, high, z + 0.08f, Metal, true);
        mesh.Box(f, -half - 0.15f, high, -0.15f, half + 0.15f, high + 0.1f, deep + 0.25f, Metal);
        mesh.Box(f, -half + 0.08f, 0.35f, 0.02f, half - 0.08f, 2.2f, 0.05f, Paint.Glass, true);
        mesh.Box(f, -half - 0.02f, 0.25f, 0.1f, -half + 0.1f, 2.3f, deep, Metal, true);
        var side = new Frame(f.At(-half - 0.02f, 0f), f.Out, f.Up, -f.Right);
        var inside = new Frame(f.At(-half + 0.1f, 0f), f.Out, f.Up, f.Right);
        // Seen from outside the reader's right is the way out or the way in.
        mesh.Print(Ads.FromTheGame[0], side, 1.23f, 0.35f, 0.17f, 2.2f, 0.006f, true);
        mesh.Print("teatro", inside, 0.17f, 0.45f, 1.23f, 0.45f + 1.06f / Ads.PosterShape, 0.006f, true);
        mesh.Light(f.At(-half + 0.5f, 1.9f, 0.7f));
        mesh.Place(Prop.Bench, f.At(0.35f, 0f, 0.5f), MathF.Atan2(f.Out.X, f.Out.Z) * 180f / MathF.PI);
    }
}
