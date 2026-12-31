using System.Numerics;
using GrossetoMod.Core.Map;

/// <summary>What the eye would notice at once: walls that are not there and surfaces that flicker.</summary>
public static class GlitchTests
{
    private static readonly string Layout = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "map.json"));
    private static readonly MapMesh Town = PoliceTests.Town.Value;
    private static readonly MapLayout Plan = OldTown.Plan(Layout);
    private static readonly Rampart Walls = Rampart.Plan(Plan);

    public static void ALoopWalkedTwiceIsLeftOut()
    {
        Vector2[] loop = { new(5f, 0f), new(6f, 2f), new(4f, 2f), new(3f, 0f) };
        var line = new List<Vector2> { new(0f, 9f), new(0f, 0f) };
        line.AddRange(loop);
        line.AddRange(loop);
        line.Add(new(9f, 9f));
        Check.True(Outline.Untied(line).SequenceEqual(new Vector2[] { new(0f, 9f), new(0f, 0f), loop[0], loop[3], new(9f, 9f) }), "way in and way out");
        Check.Equal(2 + loop.Length + 1, Outline.Untied(line.Take(6).Append(line[^1]).ToList()).Count);
        Check.True(!Outline.IsTangled(Plan.OuterWall), "the outer wall crosses itself");
        Check.True(Outline.IsTangled(new Vector2[] { new(0f, 0f), new(2f, 2f), new(2f, 0f), new(0f, 2f) }), "a bow tie");
    }

    /// <summary>Faces are drawn from one side only: whoever sees the back of one is looking through a missing wall.</summary>
    public static void NoWallIsMissing()
    {
        var solid = new Rays(Town.Triangles.Where(t => t.Detail != Detail.Far && MathF.Max(MathF.Abs(t.A.X), MathF.Abs(t.A.Z)) < 420f).Select(t => (t.A, t.B, t.C)).ToArray());
        var eyes = Town.Places.Select(p => p.At + Vector3.UnitY * 1.6f).ToList();
        foreach (var s in Walls.Stretches)
            for (var i = 0; i + 1 < s.OuterFoot.Count; i++)
            {
                Vector2 a = s.OuterFoot[i], b = s.OuterFoot[i + 1], along = Vector2.Normalize(b - a), out_ = new(along.Y, -along.X);
                for (var t = 2f; t < (b - a).Length(); t += 12f)
                {
                    eyes.Add(Shapes.Ground(a + along * t + out_ * 5f, 1.6f));
                    if (a + along * t - out_ * 3f is var top && Walls.IsOnTop(top)) eyes.Add(Shapes.Ground(top, Rampart.Height + 1.6f));
                }
            }
        foreach (var g in Walls.Passages) eyes.Add(Shapes.Ground(g.Middle(g.Length / 2f), Rampart.Height + 1.6f));
        Check.True(eyes.Count > 200, $"{eyes.Count} eyes");
        const int directions = 700;
        var seen = new List<string>();
        var looked = 0;
        foreach (var eye in eyes)
        {
            var backs = new List<Vector3>();
            for (var i = 0; i < directions; i++)
            {
                var y = 0.5f - 1.2f * (i + 0.5f) / directions;
                var flat = MathF.Sqrt(1f - y * y);
                var towards = new Vector3(flat * MathF.Cos(i * 2.399963f), y, flat * MathF.Sin(i * 2.399963f));
                if (solid.Cast(eye, towards, 28f) is (var away, true)) backs.Add(eye + towards * away);
            }
            // Inside a tree or a house everything is a back.
            if (backs.Count > directions / 3) continue;
            looked++;
            // One ray alone slips between two edges.
            if (backs.Count > 4) seen.Add($"{backs.Count} from {eye}, one at {backs[0]}");
        }
        Check.True(looked > eyes.Count * 0.9f, $"only {looked} of {eyes.Count} eyes stand in the open");
        Check.True(seen.Count == 0, string.Join("; ", seen.Take(8)));
    }

    /// <summary>Two colours at the same depth flicker.</summary>
    public static void NoSurfacesShareTheirDepth()
    {
        const float cell = 3f, close = 0.001f;
        var faces = Town.Triangles.Where(t => MathF.Max(MathF.Abs(t.A.X), MathF.Abs(t.A.Z)) < 420f)
            .Select(t => (t.A, t.B, t.C, N: Vector3.Normalize(Vector3.Cross(t.B - t.A, t.C - t.A)), t.Color, t.Detail))
            .Where(t => Vector3.Cross(t.B - t.A, t.C - t.A).Length() > 0.05f && !(t.N.Y < -0.9f && t.A.Y < 0.3f)).ToArray();
        var cells = new Dictionary<(int, int, int, int, int, int), List<int>>();
        for (var i = 0; i < faces.Length; i++)
        {
            var t = faces[i];
            Vector3 low = Vector3.Min(t.A, Vector3.Min(t.B, t.C)) / cell, high = Vector3.Max(t.A, Vector3.Max(t.B, t.C)) / cell;
            var (nx, ny, nz) = ((int)MathF.Round(t.N.X * 20f), (int)MathF.Round(t.N.Y * 20f), (int)MathF.Round(t.N.Z * 20f));
            for (var x = (int)MathF.Floor(low.X); x <= high.X; x++)
            for (var y = (int)MathF.Floor(low.Y); y <= high.Y; y++)
            for (var z = (int)MathF.Floor(low.Z); z <= high.Z; z++)
            {
                if (!cells.TryGetValue((nx, ny, nz, x, y, z), out var list)) cells[(nx, ny, nz, x, y, z)] = list = new();
                list.Add(i);
            }
        }
        var found = new Dictionary<(int, int), float>();
        foreach (var list in cells.Values)
            for (var i = 0; i < list.Count; i++)
            for (var j = i + 1; j < list.Count; j++)
            {
                var (s, t) = (faces[list[i]], faces[list[j]]);
                if (s.Color == t.Color || (s.Detail != t.Detail && s.Detail != Detail.Always && t.Detail != Detail.Always) || Vector3.Dot(s.N, t.N) < 0.999998f
                    || MathF.Abs(Vector3.Dot(s.N, (t.A + t.B + t.C) / 3f - s.A)) > close) continue;
                var shared = Shared(s.A, s.B, s.C, s.N, t.A, t.B, t.C);
                if (shared > 0.05f) found[(list[i], list[j])] = shared;
            }
        // What is left lies inside the cathedral or is as large as a hand.
        Check.True(found.Values.Sum() < 12f, $"{found.Values.Sum():0.0} square metres: " + string.Join("; ", found.OrderByDescending(f => f.Value).Take(6).Select(f => $"{f.Value:0.00} at {faces[f.Key.Item1].A}")));
    }

    /// <summary>The area two triangles on the same plane have in common.</summary>
    private static float Shared(Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Vector3 d, Vector3 e, Vector3 f)
    {
        var right = Vector3.Normalize(b - a);
        var up = Vector3.Cross(normal, right);
        Vector2 Flat(Vector3 p) => new(Vector3.Dot(p - a, right), Vector3.Dot(p - a, up));
        IReadOnlyList<Vector2> shape = new[] { Flat(d), Flat(e), Flat(f) };
        Vector2[] frame = { Flat(a), Flat(b), Flat(c) };
        for (var i = 0; i < 3 && shape.Count > 2; i++) shape = Outline.KeepLeft(shape, frame[i], frame[(i + 1) % 3] - frame[i]);
        return shape.Count < 3 ? 0f : MathF.Abs(Outline.Area(shape));
    }

    /// <summary>Finds the first face along a line, with boxes inside boxes.</summary>
    private sealed class Rays
    {
        private readonly (Vector3 A, Vector3 B, Vector3 C)[] _faces;
        private readonly List<(Vector3 Low, Vector3 High, int From, int Count, int Right)> _boxes = new();

        public Rays((Vector3 A, Vector3 B, Vector3 C)[] faces)
        {
            _faces = faces;
            Split(0, faces.Length);
        }

        private int Split(int from, int count)
        {
            var index = _boxes.Count;
            Vector3 low = new(1e9f), high = new(-1e9f);
            for (var i = from; i < from + count; i++)
            {
                var f = _faces[i];
                low = Vector3.Min(low, Vector3.Min(f.A, Vector3.Min(f.B, f.C)));
                high = Vector3.Max(high, Vector3.Max(f.A, Vector3.Max(f.B, f.C)));
            }
            _boxes.Add((low, high, from, count, -1));
            if (count <= 8) return index;
            var size = high - low;
            var axis = size.X > size.Y && size.X > size.Z ? Vector3.UnitX : size.Y > size.Z ? Vector3.UnitY : Vector3.UnitZ;
            var keys = new float[count];
            for (var i = 0; i < count; i++) keys[i] = Vector3.Dot(_faces[from + i].A + _faces[from + i].B + _faces[from + i].C, axis);
            var part = _faces.AsSpan(from, count);
            keys.AsSpan().Sort(part);
            Split(from, count / 2);
            var right = Split(from + count / 2, count - count / 2);
            _boxes[index] = (low, high, from, 0, right);
            return index;
        }

        /// <summary>How far the first face is, and whether it is its back.</summary>
        public (float Away, bool Back)? Cast(Vector3 from, Vector3 towards, float most)
        {
            (float Away, bool Back)? best = null;
            var inverse = Vector3.One / towards;
            Span<int> open = stackalloc int[96];
            var count = 1;
            open[0] = 0;
            while (count > 0)
            {
                var index = open[--count];
                var box = _boxes[index];
                Vector3 t0 = (box.Low - from) * inverse, t1 = (box.High - from) * inverse, near = Vector3.Min(t0, t1), far = Vector3.Max(t0, t1);
                if (MathF.Max(MathF.Max(near.X, near.Y), MathF.Max(near.Z, 0f)) > MathF.Min(MathF.Min(far.X, far.Y), MathF.Min(far.Z, most)) + 1e-4f) continue;
                if (box.Right >= 0)
                {
                    open[count++] = index + 1;
                    open[count++] = box.Right;
                    continue;
                }
                for (var i = box.From; i < box.From + box.Count; i++)
                {
                    var (a, b, c) = _faces[i];
                    Vector3 ab = b - a, ac = c - a, p = Vector3.Cross(towards, ac), o = from - a, q = Vector3.Cross(o, ab);
                    var det = Vector3.Dot(ab, p);
                    if (MathF.Abs(det) < 1e-9f) continue;
                    float u = Vector3.Dot(o, p) / det, v = Vector3.Dot(towards, q) / det, away = Vector3.Dot(ac, q) / det;
                    if (u < -1e-5f || v < -1e-5f || u + v > 1.00001f || away < 0.02f) continue;
                    var back = Vector3.Dot(Vector3.Cross(ab, ac), towards) > 0f;
                    // Of two faces back to back the front one counts.
                    if (away < most - 0.003f || away < most + 0.003f && (best == null || best.Value.Back && !back))
                    {
                        most = MathF.Min(most, away);
                        best = (away, back);
                    }
                }
            }
            return best;
        }
    }
}
