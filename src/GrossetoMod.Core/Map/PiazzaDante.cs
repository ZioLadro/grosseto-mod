using System.Numerics;
using static GrossetoMod.Core.Map.Shapes;

namespace GrossetoMod.Core.Map;

/// <summary>Piazza Dante and the buildings around it. The Canapone monument is the origin.</summary>
public static class PiazzaDante
{
    private const float Scale = OldTown.Scale;

    /// <summary>How far from the monument the square's own paving goes.</summary>
    public const float Reach = 88f * Scale;

    /// <summary>Where the bus stops, and where it leaves people.</summary>
    public static readonly Vector3 BusStop = Ground(new Vector2(23.5f, -11.5f) * Scale);
    public static readonly Vector3 Arrival = Ground(new Vector2(20f, -9f) * Scale, 0.1f);

    /// <summary>Whoever arrives faces the monument.</summary>
    public static readonly float ArrivalDegrees = MathF.Atan2(-Arrival.X, -Arrival.Z) * 180f / MathF.PI;

    /// <summary>The board of the curfew: past the bus stop, turned like its sign.</summary>
    public const float BoardDegrees = 290f;
    public static readonly Vector3 Board = Frame.Standing(BusStop, BoardDegrees).Moved(3.6f, 0f, -0.4f).Origin;

    /// <summary>The cash machine, with its back to the palace, between the first window and the door. Its middle is as high above the ground as in the game.</summary>
    public const float AtmDegrees = 250f;
    public static readonly Vector3 Atm = new(17.26f, 0.4f, 0.65f);

    private static readonly Vector2 PlatformCenter = new Vector2(3f, 0f) * Scale;
    private static readonly Vector2 PlatformSize = new Vector2(18.5f, 22.5f) * Scale;
    private const float Curb = 0.09f;

    private static readonly HouseStyle Rusticated = new() { Arcade = true, Rusticated = true, Base = Paint.DarkStone, UpperFloors = 3, Shutter = Paint.BrownShutter, FloorHeight = 2.7f, BayWidth = 2.7f };

    /// <summary>Real buildings that need their own look: how to cut the lot, and the styles from left to right seen from the square.</summary>
    private static readonly Dictionary<long, (float[] cuts, HouseStyle[] styles)> Styles = new()
    {
        // West side.
        [485237101] = (new[] { 0.62f }, new[] { Rusticated with { Wall = Paint.Peach }, Rusticated with { Wall = Paint.Ochre } }),
        [485241663] = (new[] { 0.3f, 0.6f }, new[]
        {
            new HouseStyle { Arcade = true, Wall = Paint.PaleYellow, UpperFloors = 2 },
            new HouseStyle { Arcade = true, Wall = Paint.Rose, Base = Paint.White, UpperFloors = 2, FloorHeight = 2.6f },
            new HouseStyle { Arcade = true, Wall = Paint.Peach, UpperFloors = 2, FloorHeight = 3.1f, Shutter = Paint.BrownShutter, Buttresses = true },
        }),
        [485241666] = (Array.Empty<float>(), new[] { new HouseStyle { Arcade = true, Wall = Paint.Cream, Base = Paint.Stone, UpperFloors = 2, Balcony = 2, FloorHeight = 2.8f } }),
        // South side.
        [485241657] = (new[] { 0.36f, 0.7f }, new[]
        {
            new HouseStyle { Arcade = true, Wall = Paint.Brick, UpperFloors = 2, FloorHeight = 3.1f, Window = Arch.Pointed, Shutter = 0, Balcony = 2, Crown = Crown.Battlements, Trim = Paint.WarmStone, Buttresses = true, BayWidth = 2.5f },
            new HouseStyle { Arcade = true, Wall = Paint.RedPlaster, UpperFloors = 2, FloorHeight = 2.9f, Window = Arch.Round, Shutter = Paint.BrownShutter, Crown = Crown.Battlements, BayWidth = 2.5f },
            new HouseStyle { Arcade = true, Wall = Paint.OrangePlaster, Base = Paint.Stone, UpperFloors = 2, FloorHeight = 2.6f, Shutter = Paint.BrownShutter, BayWidth = 2.5f },
        }),
        [485241656] = (Array.Empty<float>(), new[] { new HouseStyle { Arcade = true, Wall = Paint.Pink, UpperFloors = 3, Buttresses = true } }),
        // Seen at the end of the streets.
        [485241630] = (Array.Empty<float>(), new[] { new HouseStyle { Wall = Paint.PaleYellow, UpperFloors = 2 } }),
        [429891343] = (Array.Empty<float>(), new[] { new HouseStyle { Wall = Paint.Peach, Base = Paint.WarmStone, Trim = Paint.Stone, UpperFloors = 2, FloorHeight = 3f, Window = Arch.Round, Shutter = 0 } }),
    };

    /// <summary>Buildings with a look of their own, drawn here.</summary>
    public static bool Owns(long id) => id is Cathedral.OsmId or Cathedral.TowerOsmId or ProvincePalace.OsmId || Styles.ContainsKey(id);

    public static void Build(MapMesh mesh, MapLayout layout, Lots lots)
    {
        var square = layout.Squares.First(s => s.Name == "Piazza Dante").Outline;

        lots.Square = square;

        foreach (var lot in layout.Buildings.Where(b => Owns(b.Id)))
        {
            // The tower and the sacristy are part of the cathedral.
            if (lot.Id is Cathedral.OsmId) continue;
            if (lot.Id is Cathedral.TowerOsmId) Cathedral.Tower(mesh, lot.Outline);
            else if (lot.Id is ProvincePalace.OsmId) ProvincePalace.Build(mesh, lot.Outline, lots.LooksOnto);
            else if (Styles.TryGetValue(lot.Id, out var known)) BuildRow(mesh, lot, known.cuts, known.styles, square, lots.LooksOnto);
        }
        var cathedral = layout.Buildings.First(b => b.Id == Cathedral.OsmId).Outline;
        // Its front runs from the corner nearest to the square to the one behind it.
        var corner = cathedral.OrderBy(p => p.X + p.Y * 0.2f).First();
        var frontEnd = cathedral.OrderBy(p => p.X - p.Y * 0.6f).First();
        var front = Vector2.Normalize(frontEnd - corner);
        Cathedral.Build(mesh, corner, new Vector2(front.Y, -front.X), Scale);

        Pavement(mesh, lots);
        Canapone.Build(mesh, new Vector3(0f, Curb, 0f), 20f);
        Column(mesh, Ground(layout.Points["Colonna dei bandi"]));
        mesh.At(Detail.Near, () => Furnish(mesh, layout, lots.LooksOnto));
    }

    /// <summary>One lot of the plan is often several houses in a row: cuts it across its side on the square.</summary>
    private static void BuildRow(MapMesh mesh, MapLayout.Lot lot, float[] cuts, HouseStyle[] styles, List<Vector2> square, Func<Vector2, Side> looksOnto)
    {
        // The side on the square may be made of several stretches: use its two ends.
        var ends = lot.Outline.Where(p => Enumerable.Range(0, square.Count).Any(i => Distance(p, square[i], square[(i + 1) % square.Count]) < 0.35f)).ToList();
        if (cuts.Length == 0 || ends.Count < 2)
        {
            TownHouse.Build(mesh, lot.Outline, styles[0], lot.Id, looksOnto);
            return;
        }
        var (a, b) = ends.SelectMany(p => ends.Select(q => (p, q))).OrderByDescending(e => (e.p - e.q).Length()).First();
        // Left to right as seen from the square.
        if (Outline.Cross(b - a, Outline.Center(square) - a) > 0f) (a, b) = (b, a);
        var into = new Vector2(-(b - a).Y, (b - a).X);
        for (var i = 0; i < styles.Length; i++)
        {
            IReadOnlyList<Vector2> part = lot.Outline;
            if (i > 0) part = Outline.KeepLeft(part, Vector2.Lerp(a, b, cuts[i - 1]), -into);
            if (i < cuts.Length) part = Outline.KeepLeft(part, Vector2.Lerp(a, b, cuts[i]), into);
            if (part.Count >= 3) TownHouse.Build(mesh, part, styles[i], lot.Id + i, looksOnto);
        }
    }

    private static float Distance(Vector2 p, Vector2 a, Vector2 b)
    {
        var t = Math.Clamp(Vector2.Dot(p - a, b - a) / (b - a).LengthSquared(), 0f, 1f);
        return (a + (b - a) * t - p).Length();
    }

    private static Vector2 OnPlatform(float degrees, float size = 1f)
    {
        var angle = degrees * MathF.PI / 180f;
        return PlatformCenter + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * PlatformSize * size;
    }

    private static void Pavement(MapMesh mesh, Lots lots)
    {
        // The platform in the middle: rings of stones in slightly different shades.
        const int sides = 40;
        var rings = new[] { 1f, 0.965f, 0.8f, 0.79f, 0.6f, 0.59f, 0.4f, 0.39f, 0.21f, 0.2f };
        for (var i = 0; i < sides; i++)
        {
            float a = 360f * i / sides, b = 360f * (i + 1) / sides;
            mesh.Face(Ground(OnPlatform(a) - PlatformCenter), Paint.Stone, true, Surface.Plain, Ground(OnPlatform(a)), Ground(OnPlatform(b)), Ground(OnPlatform(b), Curb), Ground(OnPlatform(a), Curb));
            for (var r = 0; r + 1 < rings.Length; r++)
                mesh.Face(Vector3.UnitY, r % 2 == 0 ? Paint.PaleStrip : Paint.Shade(Paint.Platform, 0.97f + (i * 7 + r * 3) % 4 * 0.02f), true, Surface.Plain,
                    Ground(OnPlatform(a, rings[r]), Curb), Ground(OnPlatform(b, rings[r]), Curb), Ground(OnPlatform(b, rings[r + 1]), Curb), Ground(OnPlatform(a, rings[r + 1]), Curb));
            mesh.Face(Vector3.UnitY, Paint.PaleStrip, true, Surface.Plain, Ground(OnPlatform(a, rings[^1]), Curb), Ground(OnPlatform(b, rings[^1]), Curb), Ground(PlatformCenter, Curb));
        }
    }

    /// <summary>The Roman column where the town's edicts were read.</summary>
    private static void Column(MapMesh mesh, Vector3 at)
    {
        // The plan puts it against the cathedral steps: one step towards the square.
        var f = Frame.Standing(at + new Vector3(-0.5f, 0f, -1.6f));
        mesh.Box(f, -0.65f, 0f, -0.65f, 0.65f, 0.35f, 0.65f, Paint.Stone, true);
        mesh.Box(f, -0.45f, 0.35f, -0.45f, 0.45f, 0.8f, 0.45f, Paint.Marble, true);
        mesh.Turned(f, Paint.WarmStone, 10, true, new Ring(0.8f, 0.36f, 0.36f), new Ring(0.95f, 0.29f, 0.29f), new Ring(2.6f, 0.28f, 0.28f), new Ring(4.3f, 0.25f, 0.25f));
        mesh.Turned(f, Paint.Marble, 10, false, new Ring(4.3f, 0.27f, 0.27f), new Ring(4.75f, 0.42f, 0.42f));
        mesh.Box(f, -0.42f, 4.75f, -0.42f, 0.42f, 4.9f, 0.42f, Paint.Marble);
    }

    private static void Furnish(MapMesh mesh, MapLayout layout, Func<Vector2, Side> looksOnto)
    {
        // Tables in front of the arcades, where the real cafes are.
        var cafes = new List<(Frame At, uint Canvas)>();
        foreach (var (id, along, color) in new[] { (485237101L, 0.35f, Paint.Canvas), (485237101L, 0.62f, Paint.Canvas), (485241663L, 0.25f, 0xC9D8DDu), (485241656L, 0.62f, Paint.Canvas) })
        {
            var outline = layout.Buildings.First(b => b.Id == id).Outline;
            var edge = Enumerable.Range(0, outline.Count).Where(i => looksOnto((outline[i] + outline[(i + 1) % outline.Count]) / 2f + Outline.OutOf(outline, i) * 0.5f) == Side.Square)
                .OrderByDescending(i => (outline[(i + 1) % outline.Count] - outline[i]).Length()).First();
            Vector2 a = outline[edge], b = outline[(edge + 1) % outline.Count], away = Outline.OutOf(outline, edge);
            cafes.Add((Frame.Standing(Ground(Vector2.Lerp(a, b, along) + away * 1.9f), MathF.Atan2(away.X, away.Y) * 180f / MathF.PI), color));
        }

        // Bollards around the platform; benches and chains take turns between them.
        const int bollards = 22;
        for (var i = 0; i < bollards; i++)
        {
            float step = 360f / bollards, angle = i * step;
            Vector2 a = OnPlatform(angle, 0.97f), b = OnPlatform(angle + step, 0.97f);
            var f = Frame.Standing(Ground(a, Curb));
            mesh.Turned(f, Paint.Stone, 10, true, new Ring(0f, 0.24f, 0.24f), new Ring(0.72f, 0.17f, 0.17f), new Ring(0.8f, 0.12f, 0.12f));
            if (i % 2 == 0)
            {
                var middle = (a + b) / 2f;
                // Whoever gets off the bus needs room, and so do the tables.
                if (Vector3.Distance(Ground(middle), Arrival) > 2.2f && cafes.All(k => Vector3.Distance(Ground(middle), k.At.Origin) > 2.9f)) mesh.Place(Prop.Bench, Ground(middle, Curb), MathF.Atan2((middle - PlatformCenter).X, (middle - PlatformCenter).Y) * 180f / MathF.PI + 180f, true);
            }
            // The two gaps on the way to the bus stop and to the cathedral stay open.
            else if (i is not (5 or 11 or 19 or 21)) Chain(mesh, Ground(a, Curb + 0.62f), Ground(b, Curb + 0.62f));
        }

        foreach (var (at, canvas) in cafes) Cafe(mesh, at, canvas);

        BusSign(mesh, Frame.Standing(BusStop, 290f));
        StreetLife.Shelter(mesh, Frame.Standing(BusStop, 290f).Moved(-2.9f, 0f, -0.75f));
        Wear(mesh);
    }

    /// <summary>Cracks and old stains on the paving, as on the pavements of Hyland Point.</summary>
    private static void Wear(MapMesh mesh)
    {
        var random = new Random(1846);
        for (var i = 0; i < 26; i++)
        {
            float angle = i * 2.4f, away = 5f + 1.1f * (i % 14), size = 1.2f + (float)random.NextDouble() * 1.4f, turn = random.Next(4) * MathF.PI / 2f;
            var at = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * away;
            var inside = ((at - PlatformCenter) / PlatformSize).Length();
            // Not across the edge of the platform.
            if (MathF.Abs(inside - 1f) * PlatformSize.X < size) continue;
            var flat = new Frame(Ground(at, inside < 1f ? Curb + 0.006f : 0.03f), new Vector3(MathF.Cos(turn), 0f, MathF.Sin(turn)), new Vector3(-MathF.Sin(turn), 0f, MathF.Cos(turn)), Vector3.UnitY);
            mesh.Print(Ads.GameMark + (i % 3) switch { 0 => "Decals 0013 mat", 1 => "Decals 0001 mat", _ => "grime stain 7" }, flat, -size / 2f, -size / 2f, size / 2f, size / 2f, 0f);
        }
    }

    private static void Chain(MapMesh mesh, Vector3 a, Vector3 b)
    {
        const int links = 8;
        Vector3 At(int i)
        {
            var t = i / (float)links;
            return Vector3.Lerp(a, b, t) - Vector3.UnitY * (1f - (2f * t - 1f) * (2f * t - 1f)) * 0.34f;
        }
        for (var i = 0; i < links; i++) mesh.Rod(At(i), At(i + 1), 0.028f, Paint.Iron, 4);
    }

    private static void Cafe(MapMesh mesh, Frame f, uint canvas)
    {
        mesh.Turned(f, Paint.DarkStone, 8, false, new Ring(0f, 0.28f, 0.28f), new Ring(0.08f, 0.28f, 0.28f));
        mesh.Rod(f.At(0f, 0f), f.At(0f, 2.75f), 0.035f, Paint.White);
        // A square umbrella.
        var top = f.At(0f, 2.85f);
        Vector3[] rim = { f.At(-1.5f, 2.25f, -1.3f), f.At(1.5f, 2.25f, -1.3f), f.At(1.5f, 2.25f, 1.3f), f.At(-1.5f, 2.25f, 1.3f) };
        for (var i = 0; i < 4; i++)
        {
            Vector3 a = rim[i], b = rim[(i + 1) % 4], down = Vector3.UnitY * -0.16f, side = (a + b) / 2f - f.At(0f, 2.25f);
            mesh.Face(Vector3.UnitY, i % 2 == 0 ? canvas : Paint.Shade(canvas, 0.95f), a, b, top);
            mesh.Face(-Vector3.UnitY, Paint.Shade(canvas, 0.85f), a, b, top);
            mesh.Face(side, Paint.Shade(canvas, 0.92f), a, b, b + down, a + down);
            mesh.Face(-side, Paint.Shade(canvas, 0.8f), a, b, b + down, a + down);
        }
        foreach (var x in new[] { -0.85f, 0.85f })
        {
            var table = f.Moved(x, 0f, 0.1f);
            mesh.Turned(table, Paint.DarkWood, 8, true, new Ring(0.68f, 0.36f, 0.36f), new Ring(0.72f, 0.36f, 0.36f));
            mesh.Rod(table.At(0f, 0f), table.At(0f, 0.68f), 0.03f, Paint.Iron);
            // The chairs of the game: whoever sits looks at the table.
            foreach (var z in new[] { -0.74f, 0.74f })
            {
                // Four feet on the platform or four on the street: on the edge there is no chair.
                var room = MapMesh.SizeOf(Prop.Chair) / 2f;
                var feet = (from sx in new[] { -1f, 0f, 1f } from sz in new[] { -1f, 0f, 1f } select table.At(sx * room.X, 0f, z + sz * room.Z)).Count(p => ((new Vector2(p.X, p.Z) - PlatformCenter) / PlatformSize).Length() < 1f);
                if (feet is not (0 or 9)) continue;
                mesh.Place(Prop.Chair, table.At(0f, feet == 0 ? 0f : Curb, z), MathF.Atan2(table.Out.X, table.Out.Z) * 180f / MathF.PI + (z > 0f ? 180f : 0f), true);
            }
        }
        // Pots with bushes at the two ends.
        foreach (var x in new[] { -1.75f, 1.75f }) Bush(mesh, f.Moved(x, 0f, 0.55f), x > 0f);
    }

    private static void Bush(MapMesh mesh, Frame f, bool tall)
    {
        mesh.Turned(f, Paint.Pot, 8, true, new Ring(0f, 0.2f, 0.2f), new Ring(0.36f, 0.29f, 0.29f), new Ring(0.42f, 0.29f, 0.29f));
        mesh.Turned(f, Paint.Leaf, 7, false, new Ring(0.4f, 0.22f, 0.22f), new Ring(0.65f, 0.38f, 0.38f), new Ring(0.95f, 0.32f, 0.32f), new Ring(1.15f, 0.1f, 0.1f));
        if (tall) mesh.Turned(f, Paint.DarkLeaf, 6, false, new Ring(0.9f, 0.24f, 0.24f, 0.08f), new Ring(1.2f, 0.28f, 0.28f, 0.05f), new Ring(1.55f, 0.06f, 0.06f));
    }

    private static void BusSign(MapMesh mesh, Frame f)
    {
        mesh.Turned(f, Paint.DarkStone, 8, false, new Ring(0f, 0.18f, 0.18f), new Ring(0.08f, 0.14f, 0.14f));
        mesh.Rod(f.At(0f, 0f), f.At(0f, 2.7f), 0.04f, 0x5B6468);
        mesh.Box(f, -0.32f, 2.05f, 0.04f, 0.32f, 2.7f, 0.08f, 0x2A62A8);
        mesh.Box(f, -0.24f, 2.14f, 0.08f, 0.24f, 2.62f, 0.085f, Paint.White);
        // A small bus.
        mesh.Box(f, -0.18f, 2.28f, 0.085f, 0.18f, 2.52f, 0.09f, 0x2A62A8);
        for (var i = 0; i < 3; i++) mesh.Box(f, -0.15f + i * 0.105f, 2.39f, 0.09f, -0.06f + i * 0.105f, 2.49f, 0.095f, Paint.White);
        foreach (var x in new[] { -0.1f, 0.1f }) mesh.Turned(new Frame(f.At(x, 2.27f, 0.085f), f.Right, f.Out, f.Up), 0x2A62A8, 8, false, new Ring(0f, 0.04f, 0.04f), new Ring(0.012f, 0.04f, 0.04f));
        mesh.Box(f, -0.2f, 1.2f, 0.04f, 0.2f, 1.75f, 0.06f, Paint.White);
        for (var i = 0; i < 5; i++) mesh.Box(f, -0.16f, 1.28f + i * 0.09f, 0.06f, 0.16f, 1.3f + i * 0.09f, 0.062f, 0x5B6468);
        mesh.Block(f.At(-0.12f, 0f, 0f), f.At(0.12f, 0f, 0f), f.At(0f, 2.5f, 0f));
    }
}
