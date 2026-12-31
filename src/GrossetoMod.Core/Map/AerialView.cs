using System.Numerics;
using System.Runtime.InteropServices;

namespace GrossetoMod.Core.Map;

/// <summary>
/// The town as a plane would see it, taken from the same shapes that stand in the game: roofs, steps, trees, benches
/// and their shadows. For the small map on the screen. Lies on the ground like <see cref="TownChart"/>.
/// </summary>
public static class AerialView
{
    /// <summary>Side of the picture in pixels: nine for each metre.</summary>
    public const int Size = 4096;

    private const int Finer = 2, Tile = 256, Tiles = Size / Tile;
    private const float PixelsPerMetre = Size / (TownChart.Half * 2f), Lowest = -3f;

    /// <summary>The light comes from the top left, as on every map: exactly along the diagonal of the pixels, so that shadows cost nothing.</summary>
    private const float Steepness = 1.6f;
    private static readonly Vector3 Sun = Vector3.Normalize(new Vector3(-1f, Steepness * 1.4142f, 1f));
    private const float Falls = Steepness * 1.4142f / PixelsPerMetre;

    /// <summary>What the faces look like from above, already lit but not yet in the shadow of the others.</summary>
    private readonly record struct Face(Vector3 A, Vector3 B, Vector3 C, Vector3 Color, Stuff Stuff, Vector2 Across);

    /// <param name="workers">How many processors may work on it.</param>
    /// <returns>From the bottom left, row by row, 0xRRGGBB.</returns>
    public static uint[] Take(MapMesh mesh, int workers)
    {
        var faces = Seen(mesh);
        var parallel = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, workers) };
        var bins = new List<int>[Tiles * Tiles];
        for (var i = 0; i < bins.Length; i++) bins[i] = new List<int>();
        for (var i = 0; i < faces.Count; i++)
        {
            var f = faces[i];
            int x0 = TileOf(MathF.Min(f.A.X, MathF.Min(f.B.X, f.C.X))), x1 = TileOf(MathF.Max(f.A.X, MathF.Max(f.B.X, f.C.X)));
            int y0 = TileOf(MathF.Min(f.A.Z, MathF.Min(f.B.Z, f.C.Z))), y1 = TileOf(MathF.Max(f.A.Z, MathF.Max(f.B.Z, f.C.Z)));
            for (var y = Math.Max(0, y0); y <= Math.Min(Tiles - 1, y1); y++)
            for (var x = Math.Max(0, x0); x <= Math.Min(Tiles - 1, x1); x++) bins[y * Tiles + x].Add(i);
        }

        var dark = Shadows(faces, bins, parallel);
        var pixels = new uint[Size * Size];
        Parallel.For(0, Tiles * Tiles, parallel, () => (Heights: new float[Tile * Tile * Finer * Finer], Top: new int[Tile * Tile * Finer * Finer]), (tile, _, room) =>
        {
            const int side = Tile * Finer;
            Array.Fill(room.Heights, float.MinValue);
            Array.Fill(room.Top, -1);
            var corner = new Vector2(tile % Tiles, tile / Tiles) * Tile;
            foreach (var i in bins[tile])
                Fill(faces[i], corner, Finer, side, room.Heights, room.Top, i);
            for (var y = 0; y < Tile; y++)
            for (var x = 0; x < Tile; x++)
            {
                var sum = Vector3.Zero;
                for (var n = 0; n < Finer * Finer; n++)
                {
                    int px = x * Finer + n % Finer, py = y * Finer + n / Finer;
                    if (room.Top[py * side + px] is var top && top >= 0) sum += Grained(faces[top], corner + new Vector2(px + 0.5f, py + 0.5f) / Finer);
                }
                int wx = (int)corner.X + x, wy = (int)corner.Y + y;
                sum *= (1f - 0.3f * dark[wy * Size + wx] / 255f) / (Finer * Finer);
                pixels[wy * Size + wx] = (uint)Byte(sum.X) << 16 | (uint)Byte(sum.Y) << 8 | Byte(sum.Z);
            }
            return room;
        }, _ => { });
        return pixels;
    }

    /// <summary>The compressed form that picture cards read as it is (BC1), with all the smaller copies: an eighth of the memory.</summary>
    public static byte[] Pack(uint[] pixels, int size, int workers)
    {
        var parallel = new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, workers) };
        var packed = new byte[PackedLength(size)];
        var start = 0;
        for (var side = size; ; side /= 2)
        {
            var (from, across, at) = (pixels, Math.Max(1, (side + 3) / 4), start);
            var width = side;
            Parallel.For(0, across, parallel, row =>
            {
                Span<uint> block = stackalloc uint[16];
                for (var column = 0; column < across; column++)
                {
                    for (var i = 0; i < 16; i++)
                        block[i] = from[Math.Min(width - 1, row * 4 + i / 4) * width + Math.Min(width - 1, column * 4 + i % 4)];
                    PackBlock(block, packed.AsSpan(at + (row * across + column) * 8, 8));
                }
            });
            start += across * across * 8;
            if (side == 1) return packed;
            pixels = Half(pixels, side);
        }
    }

    public static int PackedLength(int size)
    {
        var length = 0;
        for (var side = size; ; side /= 2)
        {
            var across = Math.Max(1, (side + 3) / 4);
            length += across * across * 8;
            if (side == 1) return length;
        }
    }

    private static uint[] Half(uint[] pixels, int side)
    {
        var half = side / 2;
        var smaller = new uint[half * half];
        for (var y = 0; y < half; y++)
        for (var x = 0; x < half; x++)
        {
            uint a = pixels[y * 2 * side + x * 2], b = pixels[y * 2 * side + x * 2 + 1], c = pixels[(y * 2 + 1) * side + x * 2], d = pixels[(y * 2 + 1) * side + x * 2 + 1];
            // Two of the three colours have room to be added up together.
            var rb = ((a & 0xFF00FF) + (b & 0xFF00FF) + (c & 0xFF00FF) + (d & 0xFF00FF) + 0x20002) >> 2 & 0xFF00FF;
            var g = ((a & 0xFF00) + (b & 0xFF00) + (c & 0xFF00) + (d & 0xFF00) + 0x200) >> 2 & 0xFF00;
            smaller[y * half + x] = rb | g;
        }
        return smaller;
    }

    /// <summary>Two colours for sixteen pixels, and for each pixel how far it is from one to the other.</summary>
    private static void PackBlock(ReadOnlySpan<uint> block, Span<byte> to)
    {
        Vector3 low = new(255f), high = Vector3.Zero, mean = Vector3.Zero;
        Span<Vector3> colors = stackalloc Vector3[16];
        for (var i = 0; i < 16; i++)
        {
            var c = colors[i] = new Vector3(block[i] >> 16 & 255, block[i] >> 8 & 255, block[i] & 255);
            low = Vector3.Min(low, c);
            high = Vector3.Max(high, c);
            mean += c / 16f;
        }
        // Along which diagonal of the box the colours lie.
        float red = 0f, blue = 0f;
        foreach (var c in colors)
        {
            red += (c.X - mean.X) * (c.Y - mean.Y);
            blue += (c.Z - mean.Z) * (c.Y - mean.Y);
        }
        if (red < 0f) (low.X, high.X) = (high.X, low.X);
        if (blue < 0f) (low.Z, high.Z) = (high.Z, low.Z);
        // The extremes are rare: a little further in, the others fit better.
        var inset = (high - low) / 16f;
        ushort first = Short(high - inset), second = Short(low + inset);
        if (first < second) (first, second) = (second, first);
        uint places = 0;
        if (first != second)
        {
            Vector3 a = Long(first), b = Long(second), along = b - a;
            var length = along.LengthSquared();
            for (var i = 0; i < 16; i++)
            {
                var step = Math.Clamp((int)MathF.Round(Vector3.Dot(colors[i] - a, along) / length * 3f), 0, 3);
                places |= (step switch { 0 => 0u, 1 => 2u, 2 => 3u, _ => 1u }) << i * 2;
            }
        }
        MemoryMarshal.Write(to, ref first);
        MemoryMarshal.Write(to[2..], ref second);
        MemoryMarshal.Write(to[4..], ref places);
    }

    private static ushort Short(Vector3 c) => (ushort)((int)MathF.Round(Math.Clamp(c.X, 0f, 255f) * 31f / 255f) << 11 | (int)MathF.Round(Math.Clamp(c.Y, 0f, 255f) * 63f / 255f) << 5 | (int)MathF.Round(Math.Clamp(c.Z, 0f, 255f) * 31f / 255f));

    /// <summary>The colour that a packed one stands for.</summary>
    public static Vector3 Long(ushort c) => new((c >> 11) * 255f / 31f, (c >> 5 & 63) * 255f / 63f, (c & 31) * 255f / 31f);

    private static List<Face> Seen(MapMesh mesh)
    {
        var faces = new List<Face>();
        var tones = mesh.Colors.Select(c => Rgb(Paint.Toned(c))).ToArray();
        foreach (var t in mesh.Triangles)
            if (t.Detail != Detail.Far) Add(t.A, t.B, t.C, tones[t.Color], Paint.StuffOf(mesh.Colors[t.Color]));

        // The things of the game are not shapes of ours: something of their size and colour stands in for them.
        var things = new MapMesh();
        foreach (var (kind, at, degrees) in mesh.Props) Thing(things, kind, Frame.Standing(at, degrees), MapMesh.SizeOf(kind));
        foreach (var p in mesh.Plants) Crown(things, p);
        foreach (var t in things.Triangles) Add(t.A, t.B, t.C, Rgb(things.Colors[t.Color]), Stuff.Flat);
        return faces;

        void Add(Vector3 a, Vector3 b, Vector3 c, Vector3 color, Stuff stuff)
        {
            var normal = Vector3.Normalize(Vector3.Cross(b - a, c - a));
            // Walls are only a line from up there, and nobody sees a ceiling.
            if (normal.Y < 0.02f) return;
            a = OnPicture(a);
            b = OnPicture(b);
            c = OnPicture(c);
            if (MathF.Max(a.X, MathF.Max(b.X, c.X)) < 0f || MathF.Min(a.X, MathF.Min(b.X, c.X)) > Size || MathF.Max(a.Z, MathF.Max(b.Z, c.Z)) < 0f || MathF.Min(a.Z, MathF.Min(b.Z, c.Z)) > Size) return;
            var light = 0.62f + 0.62f * MathF.Max(0f, Vector3.Dot(normal, Sun));
            var slope = new Vector2(normal.X, normal.Z);
            // Along the eaves: the rows of tiles run across it.
            var across = slope.Length() > 0.05f ? Vector2.Normalize(new Vector2(-slope.Y, slope.X)) : Vector2.UnitX;
            faces.Add(new Face(a, b, c, color * light, stuff, across));
        }
    }

    private static void Thing(MapMesh to, Prop kind, Frame f, Vector3 size)
    {
        var (x, y, z) = (size.X / 2f, size.Y, size.Z / 2f);
        switch (kind)
        {
            case Prop.Suv or Prop.Sedan or Prop.PoliceCar:
                var body = kind switch { Prop.Suv => 0x5C6B70u, Prop.Sedan => 0x8A5A4Au, _ => 0xC9CDD2u };
                to.Box(f, -x, 0f, -z, x, y * 0.6f, z, body);
                // Windscreen, roof, rear window.
                to.Box(f, -x * 0.86f, 0f, -z * 0.62f, x * 0.86f, y * 0.9f, z * 0.45f, 0x23282Cu);
                to.Box(f, -x * 0.82f, 0f, -z * 0.45f, x * 0.82f, y, z * 0.2f, body);
                if (kind == Prop.PoliceCar) to.Box(f, -x * 0.6f, 0f, -0.2f, x * 0.6f, y + 0.1f, 0.1f, 0x3B6FD0u);
                break;
            case Prop.Bench:
                for (var i = 0; i < 3; i++) to.Box(f, -x, 0f, -z + i * z * 0.67f + 0.04f, x, 0.5f, -z + (i + 1) * z * 0.67f - 0.04f, 0x8A6A48u);
                break;
            default:
                to.Box(f, -x, 0f, -z, x, y, z, kind switch { Prop.Dumpster => 0x4C6B52u, Prop.TrashCan => 0x3E4A44u, Prop.Crate => 0x8E7350u, Prop.Hydrant => 0xA8392Eu, _ => 0x2A2C2Eu });
                break;
        }
    }

    /// <summary>A round crown, lighter towards the sun by itself, in one of a few greens.</summary>
    private static void Crown(MapMesh to, MapMesh.Growth p)
    {
        Vector3 Turned(Vector3 v) => Vector3.Transform(v, p.Turn);
        var frame = new Frame(p.At, Turned(Vector3.UnitX), Turned(Vector3.UnitY), Turned(Vector3.UnitZ));
        var (r, h) = (p.Size / 2f, p.Size.Y);
        var spread = 0.88f + (MathF.Abs(p.At.X * 7.3f + p.At.Z * 3.1f) % 1f) * 0.26f;
        var color = Paint.Shade(Paint.Toned(p.Kind == Plant.Leaves ? Paint.Leaf : Paint.DarkLeaf), spread);
        to.Turned(frame, color, 9, false, p.Kind == Plant.Leaves
            ? new[] { new Shapes.Ring(0f, r.X * 0.5f, r.Z * 0.5f), new Shapes.Ring(h * 0.4f, r.X, r.Z), new Shapes.Ring(h * 0.75f, r.X * 0.75f, r.Z * 0.75f), new Shapes.Ring(h, r.X * 0.2f, r.Z * 0.2f) }
            : new[] { new Shapes.Ring(h * 0.08f, r.X * 0.8f, r.Z * 0.8f), new Shapes.Ring(h * 0.5f, r.X * 0.7f, r.Z * 0.7f), new Shapes.Ring(h, 0.05f, 0.05f) });
    }

    /// <summary>How much of the sun is taken away at each pixel, from 0 to 255.</summary>
    private static byte[] Shadows(List<Face> faces, List<int>[] bins, ParallelOptions parallel)
    {
        var heights = new float[Size * Size];
        Parallel.For(0, Tiles * Tiles, parallel, () => new float[Tile * Tile], (tile, _, room) =>
        {
            Array.Fill(room, Lowest);
            var corner = new Vector2(tile % Tiles, tile / Tiles) * Tile;
            foreach (var i in bins[tile]) Fill(faces[i], corner, 1, Tile, room, null, i);
            for (var y = 0; y < Tile; y++) Array.Copy(room, y * Tile, heights, ((int)corner.Y + y) * Size + (int)corner.X, Tile);
            return room;
        }, _ => { });

        // A shadow comes down by the same step from one pixel to the next: one walk over the picture is enough.
        var dark = new byte[Size * Size];
        var reach = new float[Size];
        var next = new float[Size];
        for (var y = Size - 1; y >= 0; y--)
        {
            for (var x = 0; x < Size; x++)
            {
                var from = x > 0 && y < Size - 1 ? reach[x - 1] - Falls : Lowest;
                var height = heights[y * Size + x];
                dark[y * Size + x] = (byte)(Math.Clamp((from - height) / 0.5f, 0f, 1f) * 255f);
                next[x] = MathF.Max(from, height);
            }
            (reach, next) = (next, reach);
        }
        return dark;
    }

    /// <summary>The highest face wins.</summary>
    private static void Fill(Face f, Vector2 corner, int finer, int side, float[] heights, int[]? top, int index)
    {
        float ax = (f.A.X - corner.X) * finer, ay = (f.A.Z - corner.Y) * finer, bx = (f.B.X - corner.X) * finer, by = (f.B.Z - corner.Y) * finer, cx = (f.C.X - corner.X) * finer, cy = (f.C.Z - corner.Y) * finer;
        var area = (bx - ax) * (cy - ay) - (by - ay) * (cx - ax);
        if (MathF.Abs(area) < 1e-6f) return;
        int first = Math.Max(0, (int)MathF.Ceiling(MathF.Min(ay, MathF.Min(by, cy)) - 0.5f)), last = Math.Min(side - 1, (int)MathF.Floor(MathF.Max(ay, MathF.Max(by, cy)) - 0.5f));
        // Beside a sliver the sums give any height at all, and one wrong dot throws a shadow across the town.
        float low = MathF.Min(f.A.Y, MathF.Min(f.B.Y, f.C.Y)), high = MathF.Max(f.A.Y, MathF.Max(f.B.Y, f.C.Y));
        for (var y = first; y <= last; y++)
        {
            var middle = y + 0.5f;
            float from = float.MaxValue, to = float.MinValue;
            Cut(ax, ay, bx, by);
            Cut(bx, by, cx, cy);
            Cut(cx, cy, ax, ay);
            // Only the tip touches this row.
            if (from > to) continue;
            int left = Math.Max(0, (int)MathF.Ceiling(from - 0.5f)), right = Math.Min(side - 1, (int)MathF.Ceiling(to - 0.5f) - 1);
            for (var x = left; x <= right; x++)
            {
                var px = x + 0.5f;
                var b = ((px - ax) * (cy - ay) - (middle - ay) * (cx - ax)) / area;
                var c = ((bx - ax) * (middle - ay) - (by - ay) * (px - ax)) / area;
                var height = Math.Clamp(f.A.Y + (f.B.Y - f.A.Y) * b + (f.C.Y - f.A.Y) * c, low, high);
                var at = y * side + x;
                if (height <= heights[at]) continue;
                heights[at] = height;
                if (top != null) top[at] = index;
            }

            void Cut(float x0, float y0, float x1, float y1)
            {
                if (y0 > middle == y1 > middle) return;
                var x = x0 + (x1 - x0) * (middle - y0) / (y1 - y0);
                from = MathF.Min(from, x);
                to = MathF.Max(to, x);
            }
        }
    }

    /// <summary>What the pictures of the game add to a flat colour from close by: rows of tiles, furrows, grass.</summary>
    private static Vector3 Grained(in Face f, Vector2 pixel)
    {
        var metres = pixel / PixelsPerMetre;
        var factor = f.Stuff switch
        {
            Stuff.Tiles => 1f + 0.10f * MathF.Sin(Vector2.Dot(metres, f.Across) * 2f * MathF.PI / 0.45f),
            Stuff.Crops => 1f + 0.10f * MathF.Sin((metres.X * 0.8f + metres.Y * 0.6f) * 2f * MathF.PI / 1.4f),
            Stuff.Grass => 0.9f + 0.2f * Noise(pixel / 2.5f),
            Stuff.Gravel or Stuff.Asphalt => 0.95f + 0.1f * Noise(pixel),
            _ => 1f,
        };
        return f.Color * factor;
    }

    private static float Noise(Vector2 p)
    {
        var n = (uint)((int)p.X * 374761393 + (int)p.Y * 668265263);
        n = (n ^ n >> 13) * 1274126177;
        return (n >> 16 & 255) / 255f;
    }

    private static Vector3 OnPicture(Vector3 p) => new((p.X - TownChart.Middle.X + TownChart.Half) * PixelsPerMetre, p.Y, (p.Z - TownChart.Middle.Y + TownChart.Half) * PixelsPerMetre);

    private static int TileOf(float pixel) => (int)MathF.Floor(Math.Clamp(pixel, -1f, Size + 1f) / Tile);

    /// <summary>The town of the game is dark: a map must be read at a glance.</summary>
    private static Vector3 Rgb(uint c) => new Vector3(c >> 16 & 255, c >> 8 & 255, c & 255) * 1.12f;

    private static byte Byte(float v) => (byte)Math.Clamp((int)(v + 0.5f), 0, 255);
}
