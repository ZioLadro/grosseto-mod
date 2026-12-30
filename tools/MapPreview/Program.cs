using System.Diagnostics;
using System.IO.Compression;
using System.Numerics;
using System.Text;
using GrossetoMod.Core.Map;

// Draws the map without the game, to judge shapes and colours in seconds.
//   dotnet run -c Release --project tools/MapPreview -- <output folder> [view ...]
// Back faces are left out exactly as Unity does, so a face turned the wrong way shows up as a hole.
var folder = args.Length > 0 ? args[0] : ".";
Directory.CreateDirectory(folder);
var clock = Stopwatch.StartNew();
// The map on the phone, without the names.
if (args.Contains("chart"))
{
    var chart = TownChart.Draw(File.ReadAllText(Path.Combine(FindRoot(), "src/GrossetoMod/Data/map.json")));
    Console.WriteLine($"chart: {clock.ElapsedMilliseconds} ms");
    File.WriteAllBytes(Path.Combine(folder, "chart.png"), Renderer.Png(TownChart.Size, TownChart.Size, (x, y) =>
    {
        var c = chart.Pixels[(TownChart.Size - 1 - y) * TownChart.Size + x];
        return new Vector3((c >> 16) / 255f, ((c >> 8) & 255) / 255f, (c & 255) / 255f);
    }));
    return;
}
var mesh = OldTown.Build(File.ReadAllText(Path.Combine(FindRoot(), "src/GrossetoMod/Data/map.json")));
// The picture of the small map, whole and a few pieces as the screen shows them.
if (args.Contains("aerial"))
{
    var built = clock.ElapsedMilliseconds;
    var view = AerialView.Take(mesh, 4);
    var taken = clock.ElapsedMilliseconds;
    AerialView.Pack(view, AerialView.Size, 4);
    Console.WriteLine($"aerial: built {built} ms, taken {taken - built} ms, packed {clock.ElapsedMilliseconds - taken} ms");
    void Piece(string name, int x0, int y0, int side, int step) => File.WriteAllBytes(Path.Combine(folder, name + ".png"), Renderer.Png(side / step, side / step, (x, y) =>
    {
        var c = view[(y0 + side - 1 - y * step) * AerialView.Size + x0 + x * step];
        return new Vector3((c >> 16) / 255f, ((c >> 8) & 255) / 255f, (c & 255) / 255f);
    }));
    Piece("aerial", 0, 0, AerialView.Size, 4);
    foreach (var (name, at) in new[] { ("dante", new Vector2(0f, 5f)), ("duomo", new Vector2(20f, 40f)), ("fortezza", new Vector2(140f, 120f)), ("mura", new Vector2(-80f, 0f)), ("meadow", new Vector2(-160f, 130f)) })
    {
        var p = (TownChart.Place(at) + new Vector2(0.5f)) * AerialView.Size;
        Piece("aerial-" + name, Math.Clamp((int)p.X - 400, 0, AerialView.Size - 800), Math.Clamp((int)p.Y - 400, 0, AerialView.Size - 800), 800, 1);
    }
    return;
}
foreach (var g in mesh.Triangles.GroupBy(t => t.Detail)) Console.WriteLine($"  {g.Key}: {g.Count()}");
Console.WriteLine($"{mesh.Triangles.Count} triangles, {mesh.Colors.Count} colours, {mesh.Solid.Count / 3} solid, {mesh.Lights.Count} lights, {clock.ElapsedMilliseconds} ms");

Console.WriteLine($"{mesh.Pictures.Count} pictures, {mesh.Props.Count} props: " + string.Join(", ", mesh.Props.GroupBy(p => p.Kind).Select(g => $"{g.Key} {g.Count()}")));
// Pictures and the game's things are not here: plain shapes stand in for them.
foreach (var p in mesh.Pictures) mesh.At(Detail.Near, () => mesh.Face(p.Out, p.Name.StartsWith(Ads.GameMark) ? 0x5A5248u : 0xC08030u, p.A, p.B, p.C, p.D));
foreach (var (kind, at, degrees) in mesh.Props)
{
    var size = MapMesh.SizeOf(kind);
    mesh.Box(Frame.Standing(at, degrees), -size.X / 2f, 0f, -size.Z / 2f, size.X / 2f, size.Y, size.Z / 2f, 0x3060A0);
}

Console.WriteLine($"{mesh.Plants.Count} plants: {string.Join(", ", mesh.Plants.GroupBy(p => (p.Kind, p.Detail)).Select(g => $"{g.Key.Kind} {g.Key.Detail} {g.Count()}"))}; {mesh.Tufts.Count} tufts");
foreach (var p in mesh.Plants)
{
    Vector3 Turned(Vector3 v) => Vector3.Transform(v, p.Turn);
    var frame = new Frame(p.At, Turned(Vector3.UnitX), Turned(Vector3.UnitY), Turned(Vector3.UnitZ));
    var (r, h) = (p.Size / 2f, p.Size.Y);
    mesh.At(p.Detail, () => mesh.Turned(frame, p.Kind == Plant.Leaves ? Paint.Leaf : Paint.DarkLeaf, 7, false, p.Kind == Plant.Leaves
        ? new[] { new Shapes.Ring(0f, r.X * 0.5f, r.Z * 0.5f), new Shapes.Ring(h * 0.4f, r.X, r.Z), new Shapes.Ring(h * 0.75f, r.X * 0.75f, r.Z * 0.75f), new Shapes.Ring(h, r.X * 0.2f, r.Z * 0.2f) }
        : new[] { new Shapes.Ring(h * 0.08f, r.X * 0.8f, r.Z * 0.8f), new Shapes.Ring(h * 0.5f, r.X * 0.7f, r.Z * 0.7f), new Shapes.Ring(h, 0.05f, 0.05f) }));
}
foreach (var t in mesh.Tufts.Where((_, i) => args.Contains("tufts") && i % 2 == 0)) mesh.At(Detail.Near, () => mesh.Turned(Frame.Standing(t), Paint.Leaf, 3, false, new Shapes.Ring(0f, 0.12f, 0.12f), new Shapes.Ring(0.4f, 0.02f, 0.02f)));

var views = new Dictionary<string, (Vector3 eye, Vector3 at, float fov, bool night)>
{
    ["south"] = (new(4f, 1.7f, 15f), new(0f, 3.6f, -12f), 65f, false),
    ["west"] = (new(13f, 1.7f, 1f), new(-12f, 3.8f, 0f), 70f, false),
    ["north"] = (new(0f, 1.7f, -13f), new(3f, 5f, 18f), 70f, false),
    ["east"] = (new(-9f, 1.7f, 5f), new(18f, 4.6f, 3f), 70f, false),
    ["statue"] = (new(2.8f, 1.7f, 5.2f), new(0f, 2.9f, 0f), 50f, false),
    ["arcade"] = (new(-14.6f, 1.7f, 16f), new(-14.9f, 1.7f, -10f), 70f, false),
    ["front"] = (new(-19f, 1.7f, 24f), new(4f, 5.2f, 28f), 70f, false),
    ["above"] = (new(26f, 42f, -40f), new(0f, 0f, 2f), 55f, false),
    ["town"] = (new(60f, 260f, -330f), new(20f, 0f, 60f), 55f, false),
    ["plan"] = (new(20f, 520f, 79.9f), new(20f, 0f, 80f), 52f, false),
    ["night"] = (new(4f, 1.7f, 15f), new(0f, 3.6f, -12f), 65f, true),
};
var plan = Rampart.Plan(OldTown.Plan(File.ReadAllText(Path.Combine(FindRoot(), "src/GrossetoMod/Data/map.json"))));
foreach (var g in plan.Passages)
{
    var name = g.Name.Replace("Porta ", "").Replace("alla ", "").ToLowerInvariant();
    Vector2 outside = g.Middle(-13f) + g.Along * 4f, inside = g.Middle(g.Length + 9f);
    views[name + "-out"] = (new(outside.X, 1.7f, outside.Y), new(g.Middle(0f).X, 2.6f, g.Middle(0f).Y), 70f, false);
    views[name + "-in"] = (new(inside.X, 1.7f, inside.Y), new(g.Middle(0f).X, 2.4f, g.Middle(0f).Y), 70f, false);
    Console.WriteLine($"{g.Name}: {g.Middle(0f)} length {g.Length:0.0}");
}
for (var i = 0; i < plan.Ramps.Count; i++)
{
    var r = plan.Ramps[i];
    Vector2 eye = r.At - r.Along * 5f + r.Out * 4f, top = r.At + r.Along * (Rampart.RampLength + 1f) - r.Out * 1f, on = top + r.Along * 12f - r.Out * 4f;
    views[$"ramp{i}"] = (new(eye.X, 1.7f, eye.Y), new(top.X, 3f, top.Y), 70f, false);
    views[$"walk{i}"] = (new(top.X, Rampart.Height + 1.7f, top.Y), new(on.X, Rampart.Height + 1.4f, on.Y), 75f, false);
    Console.WriteLine($"ramp {i}: {r.At}");
}
foreach (var (name, at, _) in mesh.Places.Where(p => p.At.Y > 1f && !plan.IsOnTop(new Vector2(p.At.X, p.At.Z)))) Console.WriteLine($"not on the walls: {name} {at}");
foreach (var s in plan.Stretches) Console.WriteLine($"stretch top {Outline.Area(s.Top):0} m2, {s.Top.Count} corners");
// What is drawn around each known place, with the distance used by the game.
if (args.Contains("load"))
    foreach (var (name, at, _) in mesh.Places)
    {
        var near = mesh.Triangles.Where(t => t.Detail == Detail.Near && Vector3.Distance(new(t.A.X, 0f, t.A.Z), new(at.X, 0f, at.Z)) < 36f).ToList();
        Console.WriteLine($"{name}: {near.Count} small triangles; " + string.Join(", ", near.GroupBy(t => t.Color).OrderByDescending(g => g.Count()).Take(5).Select(g => $"{mesh.Colors[g.Key]:X6} {g.Count()}")));
    }
// A street by name: ~Corso Carducci
foreach (var name in args.Where(a => a.StartsWith('~')).Select(a => a[1..]))
{
    var line = OldTown.Plan(File.ReadAllText(Path.Combine(FindRoot(), "src/GrossetoMod/Data/map.json"))).Streets.Where(s => s.Name == name).OrderByDescending(s => s.Line.Zip(s.Line.Skip(1), Vector2.Distance).Sum()).First().Line;
    var i = (line.Count - 1) / 2;
    Vector2 a = line[i], b = line[i + 1];
    views[name] = (new(a.X, 1.7f, a.Y), new(a.X + (b - a).X * 3f, 2.6f, a.Y + (b - a).Y * 3f), 72f, false);
    Console.WriteLine($"{name}: {a}");
}
// Any other place: @name:x,y,z:x,y,z
foreach (var a in args.Where(a => a.StartsWith('@')))
{
    var part = a[1..].Split(':');
    Vector3 P(string s) => s.Split(',').Select(v => float.Parse(v, System.Globalization.CultureInfo.InvariantCulture)).ToArray() is var v ? new(v[0], v[1], v[2]) : default;
    views[part[0]] = (P(part[1]), P(part[2]), 72f, part.Length > 3);
}
var wanted = args.Length > 1 ? args.Skip(1).Select(a => a.TrimStart('@', '~').Split(':')[0]).ToHashSet() : views.Keys.ToHashSet();
Parallel.ForEach(views.Where(v => wanted.Contains(v.Key)), new ParallelOptions { MaxDegreeOfParallelism = 4 }, view =>
{
    var (eye, at, fov, night) = view.Value;
    File.WriteAllBytes(Path.Combine(folder, view.Key + ".png"), new Renderer(mesh, 1200, 750).Draw(eye, at, fov, night));
});
Console.WriteLine($"{clock.ElapsedMilliseconds} ms");

static string FindRoot()
{
    var folder = new DirectoryInfo(Directory.GetCurrentDirectory());
    while (folder != null && !Directory.Exists(Path.Combine(folder.FullName, "src", "GrossetoMod"))) folder = folder.Parent;
    return folder?.FullName ?? throw new DirectoryNotFoundException("Run this inside the project");
}

/// <summary>A small software renderer: sun, shadows, haze.</summary>
sealed class Renderer
{
    private const int Shadow = 2048;
    private const float ShadowSpan = 75f;
    private static readonly Vector3 Sun = Vector3.Normalize(new Vector3(0.55f, 0.75f, -0.42f));
    private readonly MapMesh _mesh;
    private readonly int _w, _h;

    public Renderer(MapMesh mesh, int width, int height)
    {
        _mesh = mesh;
        // Twice the size, then averaged.
        (_w, _h) = (width * 2, height * 2);
    }

    public byte[] Draw(Vector3 eye, Vector3 at, float fov, bool night)
    {
        var right = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, Sun));
        var up = Vector3.Cross(Sun, right);
        var shadow = new float[Shadow * Shadow];
        Array.Fill(shadow, float.MinValue);
        Vector3 ToShadow(Vector3 p) => new((Vector3.Dot(p, right) / ShadowSpan / 2f + 0.5f) * Shadow, (Vector3.Dot(p, up) / ShadowSpan / 2f + 0.5f) * Shadow, Vector3.Dot(p, Sun));
        // The same switch as in the game: small things only around the eye.
        bool Drawn(MapMesh.Triangle t) => t.Detail == Detail.Always || t.Detail == Detail.Near == new Vector2(t.A.X - eye.X, t.A.Z - eye.Z).Length() < 50f;
        foreach (var t in _mesh.Triangles.Where(Drawn))
            Fill(ToShadow(t.A), ToShadow(t.B), ToShadow(t.C), Shadow, Shadow, (i, z) => { if (z > shadow[i]) shadow[i] = z; });

        var forward = Vector3.Normalize(at - eye);
        var side = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, forward));
        var above = Vector3.Cross(forward, side);
        var zoom = _h / 2f / MathF.Tan(fov * MathF.PI / 360f);
        var depth = new float[_w * _h];
        var color = new Vector3[_w * _h];
        for (var y = 0; y < _h; y++)
            Array.Fill(color, night ? Vector3.Lerp(new(0.1f, 0.12f, 0.2f), new(0.03f, 0.04f, 0.09f), 1f - y / (float)_h) : Vector3.Lerp(new(0.78f, 0.87f, 0.93f), new(0.35f, 0.6f, 0.86f), 1f - y / (float)_h), y * _w, _w);

        foreach (var t in _mesh.Triangles.Where(Drawn))
        {
            var normal = Vector3.Normalize(Vector3.Cross(t.B - t.A, t.C - t.A));
            if (Vector3.Dot(normal, eye - t.A) <= 0f) continue;
            var raw = Paint.Toned(_mesh.Colors[t.Color]);
            var paint = new Vector3((raw >> 16) & 255, (raw >> 8) & 255, raw & 255) / 255f;
            var glow = night && t.Surface != Surface.Plain;
            if (glow) paint = t.Surface == Surface.Lamp ? new(1f, 0.92f, 0.7f) : new(1f, 0.78f, 0.42f);
            var facing = Math.Max(0f, Vector3.Dot(normal, Sun));
            var sky = 0.42f + 0.16f * normal.Y;

            foreach (var (a, b, c) in Clip(t.A, t.B, t.C, eye, forward))
            {
                Vector3 Screen(Vector3 p)
                {
                    var d = p - eye;
                    var z = Vector3.Dot(d, forward);
                    return new(_w / 2f + Vector3.Dot(d, side) / z * zoom, _h / 2f - Vector3.Dot(d, above) / z * zoom, 1f / z);
                }
                Fill(Screen(a), Screen(b), Screen(c), _w, _h, (i, z) =>
                {
                    if (z <= depth[i]) return;
                    depth[i] = z;
                    if (glow) { color[i] = paint; return; }
                    var ray = forward + side * ((i % _w - _w / 2f) / zoom) - above * ((i / _w - _h / 2f) / zoom);
                    var world = eye + ray / z;
                    var s = ToShadow(world + normal * 0.06f);
                    int sx = (int)s.X, sy = (int)s.Y;
                    var lit = sx < 0 || sy < 0 || sx >= Shadow || sy >= Shadow || shadow[sy * Shadow + sx] <= s.Z + 0.08f;
                    var light = night ? new Vector3(0.16f, 0.18f, 0.28f) : new Vector3(sky) * new Vector3(0.95f, 1f, 1.08f) + (lit ? new Vector3(0.72f, 0.68f, 0.6f) * facing : Vector3.Zero);
                    if (night)
                        foreach (var lamp in _mesh.Lights)
                        {
                            var to = lamp - world;
                            var r = to.Length();
                            if (r < 9f) light += new Vector3(1f, 0.75f, 0.45f) * Math.Max(0f, Vector3.Dot(normal, to / r)) * MathF.Pow(1f - r / 9f, 2f) * 1.4f;
                        }
                    color[i] = Vector3.Lerp(paint * light, night ? new(0.06f, 0.07f, 0.13f) : new(0.75f, 0.85f, 0.92f), Math.Clamp((1f / z - 30f) / 160f, 0f, 0.6f));
                });
            }
        }
        return Png(color);
    }

    /// <summary>Cuts away what is behind the eye.</summary>
    private static IEnumerable<(Vector3, Vector3, Vector3)> Clip(Vector3 a, Vector3 b, Vector3 c, Vector3 eye, Vector3 forward)
    {
        const float near = 0.1f;
        var all = new[] { a, b, c };
        var kept = new List<Vector3>();
        for (var i = 0; i < 3; i++)
        {
            Vector3 p = all[i], q = all[(i + 1) % 3];
            float dp = Vector3.Dot(p - eye, forward) - near, dq = Vector3.Dot(q - eye, forward) - near;
            if (dp >= 0f) kept.Add(p);
            if (dp >= 0f != dq >= 0f) kept.Add(p + (q - p) * (dp / (dp - dq)));
        }
        for (var i = 1; i + 1 < kept.Count; i++) yield return (kept[0], kept[i], kept[i + 1]);
    }

    private static void Fill(Vector3 a, Vector3 b, Vector3 c, int width, int height, Action<int, float> plot)
    {
        var area = (b.X - a.X) * (c.Y - a.Y) - (b.Y - a.Y) * (c.X - a.X);
        if (MathF.Abs(area) < 1e-6f) return;
        int x0 = Math.Max(0, (int)Math.Min(a.X, Math.Min(b.X, c.X))), x1 = Math.Min(width - 1, (int)Math.Max(a.X, Math.Max(b.X, c.X)) + 1);
        int y0 = Math.Max(0, (int)Math.Min(a.Y, Math.Min(b.Y, c.Y))), y1 = Math.Min(height - 1, (int)Math.Max(a.Y, Math.Max(b.Y, c.Y)) + 1);
        for (var y = y0; y <= y1; y++)
        for (var x = x0; x <= x1; x++)
        {
            float px = x + 0.5f, py = y + 0.5f;
            var u = ((b.X - px) * (c.Y - py) - (b.Y - py) * (c.X - px)) / area;
            var v = ((c.X - px) * (a.Y - py) - (c.Y - py) * (a.X - px)) / area;
            var w = 1f - u - v;
            if (u >= 0f && v >= 0f && w >= 0f) plot(y * width + x, a.Z * u + b.Z * v + c.Z * w);
        }
    }

    private byte[] Png(Vector3[] color) => Png(_w / 2, _h / 2, (x, y) =>
    {
        var i = y * 2 * _w + x * 2;
        return (color[i] + color[i + 1] + color[i + _w] + color[i + _w + 1]) / 4f;
    });

    public static byte[] Png(int width, int height, Func<int, int, Vector3> color)
    {
        var raw = new byte[(width * 3 + 1) * height];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var c = color(x, y);
            var o = y * (width * 3 + 1) + 1 + x * 3;
            raw[o] = Byte(c.X);
            raw[o + 1] = Byte(c.Y);
            raw[o + 2] = Byte(c.Z);
        }
        using var packed = new MemoryStream();
        using (var z = new ZLibStream(packed, CompressionLevel.Fastest, true)) z.Write(raw);
        using var file = new MemoryStream();
        file.Write(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 });
        var header = new byte[13];
        Big(header, 0, width);
        Big(header, 4, height);
        header[8] = 8;
        header[9] = 2;
        Chunk(file, "IHDR", header);
        Chunk(file, "IDAT", packed.ToArray());
        Chunk(file, "IEND", Array.Empty<byte>());
        return file.ToArray();
    }

    private static byte Byte(float v) => (byte)Math.Clamp((int)(v * 255f), 0, 255);

    private static void Big(byte[] to, int at, int value)
    {
        for (var i = 0; i < 4; i++) to[at + i] = (byte)(value >> (24 - i * 8));
    }

    private static void Chunk(Stream file, string type, byte[] data)
    {
        var body = Encoding.ASCII.GetBytes(type).Concat(data).ToArray();
        var number = new byte[4];
        Big(number, 0, data.Length);
        file.Write(number);
        file.Write(body);
        var crc = 0xFFFFFFFFu;
        foreach (var b in body)
        {
            crc ^= b;
            for (var k = 0; k < 8; k++) crc = (crc & 1) != 0 ? 0xEDB88320u ^ (crc >> 1) : crc >> 1;
        }
        Big(number, 0, (int)~crc);
        file.Write(number);
    }
}
