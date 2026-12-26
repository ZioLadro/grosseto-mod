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
var mesh = PiazzaDante.Build(File.ReadAllText(Path.Combine(FindRoot(), "src/GrossetoMod/Data/map.json")));
Console.WriteLine($"{mesh.Triangles.Count} triangles, {mesh.Colors.Count} colours, {mesh.Solid.Count / 3} solid, {mesh.Lights.Count} lights, {clock.ElapsedMilliseconds} ms");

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
    ["night"] = (new(4f, 1.7f, 15f), new(0f, 3.6f, -12f), 65f, true),
};
var wanted = args.Length > 1 ? args.Skip(1).ToHashSet() : views.Keys.ToHashSet();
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
        foreach (var t in _mesh.Triangles)
            Fill(ToShadow(t.A), ToShadow(t.B), ToShadow(t.C), Shadow, Shadow, (i, z) => { if (z > shadow[i]) shadow[i] = z; });

        var forward = Vector3.Normalize(at - eye);
        var side = Vector3.Normalize(Vector3.Cross(Vector3.UnitY, forward));
        var above = Vector3.Cross(forward, side);
        var zoom = _h / 2f / MathF.Tan(fov * MathF.PI / 360f);
        var depth = new float[_w * _h];
        var color = new Vector3[_w * _h];
        for (var y = 0; y < _h; y++)
            Array.Fill(color, night ? Vector3.Lerp(new(0.1f, 0.12f, 0.2f), new(0.03f, 0.04f, 0.09f), 1f - y / (float)_h) : Vector3.Lerp(new(0.78f, 0.87f, 0.93f), new(0.35f, 0.6f, 0.86f), 1f - y / (float)_h), y * _w, _w);

        foreach (var t in _mesh.Triangles)
        {
            var normal = Vector3.Normalize(Vector3.Cross(t.B - t.A, t.C - t.A));
            if (Vector3.Dot(normal, eye - t.A) <= 0f) continue;
            var raw = _mesh.Colors[t.Color];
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

    private byte[] Png(Vector3[] color)
    {
        int width = _w / 2, height = _h / 2;
        var raw = new byte[(width * 3 + 1) * height];
        for (var y = 0; y < height; y++)
        for (var x = 0; x < width; x++)
        {
            var i = y * 2 * _w + x * 2;
            var c = (color[i] + color[i + 1] + color[i + _w] + color[i + _w + 1]) / 4f;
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
