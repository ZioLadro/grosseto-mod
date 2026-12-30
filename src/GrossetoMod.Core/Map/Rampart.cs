using System.Numerics;
using static GrossetoMod.Core.Map.Shapes;

namespace GrossetoMod.Core.Map;

/// <summary>
/// The Medicean walls: a sloping brick face towards the country, a bank of grass towards the town, and a walk on top.
/// Gates cut them into stretches; vaulted gates keep the walk going, ramps lead up from the town.
/// </summary>
public sealed class Rampart
{
    public const float Height = 4.6f;
    /// <summary>Half the width of a vaulted passage, and how far each side of it goes into the bank.</summary>
    private const float PassageHalf = 2.1f, PassageOverlap = 0.8f;
    /// <summary>Room kept on top, parapet included, where the walls are thin: there the bank is almost upright.</summary>
    private const float Walk = 2.7f;
    private const float Lean = 0.9f, Bank = 1.4f, ParapetThick = 0.45f, ParapetHeight = 0.95f;
    /// <summary>Where the bank is deep, only its front is vaulted: the rest is an open cut.</summary>
    private const float LongestVault = 9f;
    public const float RampLength = 9.4f, RampWidth = 2.2f, RampLanding = 2.2f;
    private const float BetweenRamps = 42f;

    /// <summary>One piece of walls between two gates. The four lines have their ends on the gates; both foot lines go counter-clockwise.</summary>
    public sealed record Stretch(List<Vector2> OuterFoot, List<Vector2> OuterTop, List<Vector2> InnerTop, List<Vector2> InnerFoot)
    {
        public List<Vector2> Top { get; } = OuterTop.Concat(Enumerable.Reverse(InnerTop)).ToList();
        public List<Vector2> Foot { get; } = OuterFoot.Concat(Enumerable.Reverse(InnerFoot)).ToList();
    }

    /// <param name="Start">On the outside face, at the left of who looks at it from the country.</param>
    /// <param name="Along">To the right of who looks at it from the country.</param>
    public sealed record Passage(string Name, Vector2 Start, Vector2 Along, Vector2 Inwards, float Width, float Length)
    {
        public Vector2 Middle(float depth) => Start + Along * Width / 2f + Inwards * depth;
        public bool Contains(Vector2 p, float margin = 0f)
        {
            float x = Vector2.Dot(p - Start, Along), y = Vector2.Dot(p - Start, Inwards);
            return x > -margin && x < Width + margin && y > -margin && y < Length + margin;
        }
    }

    /// <param name="At">Bottom of the ramp, on the foot of the bank.</param>
    /// <param name="Along">The way up.</param>
    /// <param name="Out">Towards the town.</param>
    public sealed record Ramp(Vector2 At, Vector2 Along, Vector2 Out)
    {
        /// <summary>Where one stands before going up.</summary>
        public Vector2 Bottom => At - Along * 0.9f + Out * RampWidth / 2f;
        public bool Contains(Vector2 p, float margin = 0f)
        {
            float x = Vector2.Dot(p - At, Along), y = Vector2.Dot(p - At, Out);
            return x > -margin && x < RampLength + RampLanding + margin && y > -Bank - margin && y < RampWidth + margin;
        }
    }

    public List<Stretch> Stretches { get; } = new();
    public List<Passage> Passages { get; } = new();
    public List<Ramp> Ramps { get; } = new();

    public bool IsOnTop(Vector2 p) => Stretches.Any(s => Outline.Contains(s.Top, p)) || Passages.Any(g => g.Contains(p));
    public bool Covers(Vector2 p) => Stretches.Any(s => Outline.Contains(s.Foot, p)) || Ramps.Any(r => r.Contains(p));

    public static Rampart Plan(MapLayout layout)
    {
        var plan = new Rampart();
        var cuts = layout.Gates.Select(gate =>
        {
            var inwards = Vector2.Normalize(gate.To - gate.From);
            // With the town on the left, this is the way forward along the walls.
            var along = new Vector2(inwards.Y, -inwards.X);
            var half = gate.Gap > 0f ? gate.Gap / 2f : PassageHalf;
            float Cut(List<Vector2> ring, float side, Vector2 near) => Crossing(ring, gate.From + along * half * side, inwards, (gate.To - gate.From).Length(), near, gate.Name);
            return (gate, inwards, along,
                outerEnd: Cut(layout.OuterWall, -1f, gate.From), outerStart: Cut(layout.OuterWall, 1f, gate.From),
                innerEnd: Cut(layout.InnerWall, -1f, gate.To), innerStart: Cut(layout.InnerWall, 1f, gate.To));
        }).ToList();

        for (var i = 0; i < cuts.Count; i++)
        {
            var (a, b) = (cuts[i], cuts[(i + 1) % cuts.Count]);
            var outer = Part(layout.OuterWall, a.outerStart, b.outerEnd);
            var inner = Part(layout.InnerWall, a.innerStart, b.innerEnd);
            plan.Stretches.Add(new Stretch(outer, Slide(outer, -Lean, a.inwards, b.inwards), Slide(inner, i =>
            {
                var bank = BankFor(Streets.Distance(inner[i], outer));
                if (i > 0 && i < inner.Count - 1) return bank;
                // Beside a gate the two walls may run askew to it: what counts is the room along the way through.
                var (inwards, foot) = i == 0 ? (a.inwards, outer[0]) : (b.inwards, outer[^1]);
                var skew = MathF.Max(0.35f, Facing(inner, i == 0, inwards));
                var room = Vector2.Dot(inner[i] - foot, inwards) - Lean / MathF.Max(0.35f, Facing(outer, i == 0, inwards)) - Walk;
                return Math.Clamp(room * skew, 0.02f, bank);
            }, a.inwards, b.inwards), inner));
        }
        foreach (var c in cuts.Where(c => c.gate.Gap <= 0f))
        {
            var feet = new[] { At(layout.OuterWall, c.outerEnd), At(layout.OuterWall, c.outerStart), At(layout.InnerWall, c.innerEnd), At(layout.InnerWall, c.innerStart) }
                .Select(p => Vector2.Dot(p - c.gate.From, c.inwards)).ToArray();
            float first = feet.Min() - 0.35f, last = feet.Max() + 0.35f, half = PassageHalf + PassageOverlap;
            plan.Passages.Add(new Passage(c.gate.Name, c.gate.From + c.inwards * first - c.along * half, c.along, c.inwards, half * 2f, Math.Min(LongestVault, last - first)));
        }
        plan.PlaceRamps(layout);
        return plan;
    }

    /// <summary>Where the walls are thin the bank becomes a plain wall: the walk on top needs the room.</summary>
    private static float BankFor(float thickness) => Math.Clamp(thickness - Lean - Walk, 0.02f, Bank);

    /// <summary>How squarely the first or last edge of a line stands to a gate: 1 is a right angle.</summary>
    private static float Facing(List<Vector2> line, bool first, Vector2 inwards)
    {
        var edge = Vector2.Normalize(first ? line[1] - line[0] : line[^1] - line[^2]);
        return MathF.Abs(edge.Y * inwards.X - edge.X * inwards.Y);
    }

    /// <summary>Where a line cuts a ring, as edge number plus fraction: the cut nearest to a point.</summary>
    private static float Crossing(List<Vector2> ring, Vector2 from, Vector2 direction, float length, Vector2 near, string gate)
    {
        var (best, distance) = (-1f, float.PositiveInfinity);
        for (var i = 0; i < ring.Count; i++)
        {
            Vector2 a = ring[i], side = ring[(i + 1) % ring.Count] - a;
            var cross = Outline.Cross(direction, side);
            if (MathF.Abs(cross) < 1e-6f) continue;
            float along = Outline.Cross(a - from, side) / cross, t = Outline.Cross(a - from, direction) / cross;
            if (t < 0f || t >= 1f || along < -4f || along > length + 4f) continue;
            var away = (from + direction * along - near).Length();
            if (away < distance) (best, distance) = (i + t, away);
        }
        return best >= 0f ? best : throw new InvalidOperationException($"{gate} does not cross the walls");
    }

    private static Vector2 At(List<Vector2> ring, float position)
    {
        var i = (int)position % ring.Count;
        return Vector2.Lerp(ring[i], ring[(i + 1) % ring.Count], position - MathF.Floor(position));
    }

    private static List<Vector2> Part(List<Vector2> ring, float from, float to)
    {
        if (to < from) to += ring.Count;
        var part = new List<Vector2> { At(ring, from) };
        for (var i = (int)from + 1; i <= to; i++)
            if ((ring[i % ring.Count] - part[^1]).Length() > 0.15f) part.Add(ring[i % ring.Count]);
        var end = At(ring, to);
        if ((end - part[^1]).Length() > 0.15f) part.Add(end);
        else part[^1] = end;
        return part;
    }

    /// <summary>
    /// Moves a line sideways (to its right if positive), corner by corner. The two ends slide along the gates.
    /// Edges too short to survive shrink to a point.
    /// </summary>
    public static List<Vector2> Slide(IReadOnlyList<Vector2> line, float distance, Vector2 start, Vector2 end) => Slide(line, _ => distance, start, end);

    private static List<Vector2> Slide(IReadOnlyList<Vector2> line, Func<int, float> distance, Vector2 start, Vector2 end)
    {
        Vector2 Right(int i)
        {
            // Corners on top of each other have no direction: take the nearest one that has.
            for (var step = 0; step < line.Count; step++)
                foreach (var k in new[] { i + step, i - step })
                    if (k >= 0 && k + 1 < line.Count && line[k + 1] - line[k] is var d && d.LengthSquared() > 1e-6f) return Vector2.Normalize(new Vector2(d.Y, -d.X));
            return Vector2.UnitX;
        }
        var result = new List<Vector2>();
        for (var i = 0; i < line.Count; i++)
        {
            if (i == 0 || i == line.Count - 1)
            {
                var (normal, along) = i == 0 ? (Right(0), start) : (Right(i - 1), end);
                var facing = Vector2.Dot(normal, along);
                if (MathF.Abs(facing) < 0.35f) facing = facing < 0f ? -0.35f : 0.35f;
                result.Add(line[i] + along * (distance(i) / facing));
                continue;
            }
            var sum = Right(i - 1) + Right(i);
            // The sharper the corner, the longer the way; bounded, or spikes would fly off.
            var middle = sum.LengthSquared() < 0.01f ? Right(i) : Vector2.Normalize(sum);
            result.Add(line[i] + middle * (distance(i) / Math.Max(0.45f, Vector2.Dot(middle, Right(i)))));
        }
        for (var pass = 0; pass < 4; pass++)
        for (var i = 0; i + 1 < line.Count; i++)
        {
            if (Vector2.Dot(line[i + 1] - line[i], result[i + 1] - result[i]) >= 0f) continue;
            // The two ends stay on the gates.
            var point = i == 0 ? result[0] : i + 2 == line.Count ? result[^1] : (result[i] + result[i + 1]) / 2f;
            result[i] = result[i + 1] = point;
        }
        return result;
    }

    private void PlaceRamps(MapLayout layout)
    {
        const float length = RampLength + RampLanding;
        bool Free(Vector2 at, Vector2 along, Vector2 out_)
        {
            // Room for the ramp, for walking past it and for stepping onto it.
            for (var x = -2f; x <= length + 0.5f; x += 0.5f)
            for (var z = 0.3f; z <= RampWidth + 1.4f; z += 0.4f)
            {
                var p = at + along * x + out_ * z;
                if (layout.Buildings.Any(b => Outline.Contains(b.Outline, p)) || Covers(p) || Passages.Any(g => g.Contains(p, 1.5f))) return false;
            }
            // Behind the ramp there must be a full bank, not a corner of it.
            for (var x = 0f; x <= length; x += 1f)
                if (!Stretches.Any(s => Outline.Contains(s.Top, at + along * x - out_ * (Bank + 0.5f)))) return false;
            return !layout.Fences.Any(f => f.Any(p => Vector2.Distance(p, at + along * length / 2f) < length / 2f + 1f));
        }
        foreach (var stretch in Stretches)
        for (var i = 0; i + 1 < stretch.InnerFoot.Count; i++)
        {
            Vector2 a = stretch.InnerFoot[i], b = stretch.InnerFoot[i + 1];
            var room = (b - a).Length() - length;
            var along = Vector2.Normalize(b - a);
            var town = new Vector2(-along.Y, along.X);
            for (var t = 0.3f; t < room; t += 1f)
            {
                var at = a + along * t;
                if (Ramps.Any(r => Vector2.Distance(r.At, at) < BetweenRamps)) continue;
                if (Free(at, along, town)) Ramps.Add(new Ramp(at, along, town));
                else if (Free(at + along * length, -along, town)) Ramps.Add(new Ramp(at + along * length, -along, town));
            }
        }
    }

    /// <param name="isFree">Whether a tree may stand somewhere.</param>
    public void Build(MapMesh mesh, Func<Vector2, bool> isFree)
    {
        foreach (var stretch in Stretches) BuildStretch(mesh, stretch);
        foreach (var passage in Passages) BuildPassage(mesh, passage, RailTo(passage, true), RailTo(passage, false));
        foreach (var ramp in Ramps) BuildRamp(mesh, ramp);
        Furnish(mesh, isFree);
    }

    private void BuildStretch(MapMesh mesh, Stretch s)
    {
        var random = new Random(s.OuterFoot.Count * 7919);
        var parapet = Slide(s.OuterTop, -ParapetThick, s.OuterTop[0] - s.OuterFoot[0] is var d0 && d0.Length() > 0.01f ? Vector2.Normalize(d0) : Vector2.UnitX,
            s.OuterTop[^1] - s.OuterFoot[^1] is var d1 && d1.Length() > 0.01f ? Vector2.Normalize(d1) : Vector2.UnitX);
        const float rail = Height + ParapetHeight;
        for (var i = 0; i + 1 < s.OuterFoot.Count; i++)
        {
            Vector2 a = s.OuterFoot[i], b = s.OuterFoot[i + 1], c = s.OuterTop[i + 1], d = s.OuterTop[i];
            var out_ = Right(a, b);
            Vector3 towards = Ground(out_);
            // Long faces in panels of slightly different bricks.
            var panels = Math.Max(1, (int)((b - a).Length() / 3.2f));
            for (var k = 0; k < panels; k++)
            {
                float t0 = k / (float)panels, t1 = (k + 1f) / panels;
                Vector2 a0 = Vector2.Lerp(a, b, t0), b0 = Vector2.Lerp(a, b, t1), c0 = Vector2.Lerp(d, c, t1), d0_ = Vector2.Lerp(d, c, t0);
                Vector2 am = Vector2.Lerp(a0, d0_, 0.4f), bm = Vector2.Lerp(b0, c0, 0.4f);
                Brick(mesh, towards, random, Ground(a0), Ground(b0), Ground(bm, Height * 0.4f), Ground(am, Height * 0.4f), 0.9f);
                Brick(mesh, towards, random, Ground(am, Height * 0.4f), Ground(bm, Height * 0.4f), Ground(c0, Height), Ground(d0_, Height), 1f);
            }
            var width = (c - d).Length();
            if (width < 0.02f) continue;
            // The parapet, with the round stone moulding under it.
            Vector2 p = parapet[i], q = parapet[i + 1];
            mesh.Face(towards, Paint.OldBrick, true, Surface.Plain, Ground(d, Height), Ground(c, Height), Ground(c, rail), Ground(d, rail));
            mesh.Face(-towards, Paint.Shade(Paint.OldBrick, 0.94f), true, Surface.Plain, Ground(p, Height), Ground(q, Height), Ground(q, rail), Ground(p, rail));
            mesh.Face(Vector3.UnitY, Paint.WarmStone, true, Surface.Plain, Ground(d, rail), Ground(c, rail), Ground(q, rail), Ground(p, rail));
            // Its two ends, which the rails along the gates do not always reach.
            if (i == 0) mesh.Face(Ground(d - c), Paint.OldBrick, true, Surface.Plain, Ground(d, Height), Ground(p, Height), Ground(p, rail), Ground(d, rail));
            if (i + 2 == s.OuterFoot.Count) mesh.Face(Ground(c - d), Paint.OldBrick, true, Surface.Plain, Ground(c, Height), Ground(q, Height), Ground(q, rail), Ground(c, rail));
            Vector2 low = out_ * 0.05f, wide = out_ * 0.2f;
            mesh.Face(towards - Vector3.UnitY, Paint.Shade(Paint.WarmStone, 0.9f), Ground(d + low, Height - 0.3f), Ground(c + low, Height - 0.3f), Ground(c + wide, Height - 0.15f), Ground(d + wide, Height - 0.15f));
            mesh.Face(towards + Vector3.UnitY * 0.3f, Paint.WarmStone, Ground(d + wide, Height - 0.15f), Ground(c + wide, Height - 0.15f), Ground(c, Height + 0.06f), Ground(d, Height + 0.06f));
        }
        for (var i = 0; i + 1 < s.InnerFoot.Count; i++)
        {
            Vector2 a = s.InnerFoot[i], b = s.InnerFoot[i + 1], c = s.InnerTop[i + 1], d = s.InnerTop[i];
            var towards = -Ground(Right(a, b)) + Vector3.UnitY * 0.5f;
            var panels = Math.Max(1, (int)((b - a).Length() / 4f));
            for (var k = 0; k < panels; k++)
            {
                float t0 = k / (float)panels, t1 = (k + 1f) / panels;
                var color = Paint.Shade(Paint.Grass, 0.92f + random.Next(3) * 0.04f);
                mesh.Face(towards, color, true, Surface.Plain, Ground(Vector2.Lerp(a, b, t0)), Ground(Vector2.Lerp(a, b, t1)), Ground(Vector2.Lerp(d, c, t1), Height));
                mesh.Face(towards, color, true, Surface.Plain, Ground(Vector2.Lerp(a, b, t0)), Ground(Vector2.Lerp(d, c, t1), Height), Ground(Vector2.Lerp(d, c, t0), Height));
            }
        }
        TownHouse.Cap(mesh, s.Top, Height, Paint.Grass, true, true);
        // The cut ends, seen from the gates, with a rail where no vault covers them.
        foreach (var (end, inside) in new[] { (0, 1), (s.OuterFoot.Count - 1, s.OuterFoot.Count - 2) })
        {
            var inner = end == 0 ? 0 : s.InnerFoot.Count - 1;
            Vector2 a = s.OuterFoot[end], b = s.InnerFoot[inner];
            // Square to the cut and away from the wall: the last stretch may run askew to it.
            var square = Vector2.Normalize(new Vector2((b - a).Y, (a - b).X));
            var towards = Ground(Vector2.Dot(square, s.OuterFoot[end] - s.OuterFoot[inside] + s.InnerFoot[inner] - s.InnerFoot[end == 0 ? 1 : inner - 1]) < 0f ? -square : square);
            mesh.Face(towards, Paint.OldDarkBrick, true, Surface.Plain, Ground(a), Ground(b), Ground(s.InnerTop[inner], Height), Ground(s.OuterTop[end], Height));
            Vector2 from = s.OuterTop[end], to = s.InnerTop[inner];
            var deep = (to - from).Length();
            var into = Vector2.Normalize(to - from);
            var start = 0f;
            while (start < deep && Passages.Any(g => g.Contains(from + into * start, 0.05f))) start += 0.2f;
            if (deep - start < 0.5f) continue;
            var f = new Frame(Ground(from + into * start, Height), Ground(into), Vector3.UnitY, Vector3.Normalize(towards));
            mesh.Box(f, 0f, 0f, -0.3f, deep - start, ParapetHeight, 0f, Paint.OldBrick, true);
            mesh.Box(f, 0f, ParapetHeight, -0.35f, deep - start, ParapetHeight + 0.08f, 0.05f, Paint.WarmStone);
        }
    }

    private static void Brick(MapMesh mesh, Vector3 towards, Random random, Vector3 a, Vector3 b, Vector3 c, Vector3 d, float tone)
    {
        var color = Paint.Shade(Paint.OldBrick, tone * (0.94f + random.Next(4) * 0.03f));
        // Corners that lean differently bend the face: two triangles.
        mesh.Face(towards, color, true, Surface.Plain, a, b, c);
        mesh.Face(towards, color, true, Surface.Plain, a, c, d);
        var width = (b - a).Length();
        mesh.At(Detail.Near, () =>
        {
            for (var i = 0; i < width * 3f; i++)
            {
                float u = (float)random.NextDouble() * 0.9f, v = (float)random.NextDouble() * 0.94f, wide = Math.Min(0.09f, 0.34f / Math.Max(width, 0.1f));
                Vector3 At(float x, float y) => Vector3.Lerp(Vector3.Lerp(a, b, x), Vector3.Lerp(d, c, x), y) + Vector3.Normalize(towards) * 0.02f;
                mesh.Face(towards, Paint.Shade(Paint.OldBrick, random.Next(2) == 0 ? 0.8f : 1.08f), At(u, v), At(u + wide, v), At(u + wide, v + 0.055f), At(u, v + 0.055f));
            }
        });
    }

    private static Vector2 Right(Vector2 a, Vector2 b)
    {
        var d = b - a;
        return d.LengthSquared() < 1e-6f ? Vector2.UnitX : Vector2.Normalize(new Vector2(d.Y, -d.X));
    }

    /// <summary>How deep into a passage the walk on the walls begins on its town side, seen from the country. No further, or a rail would stand in it.</summary>
    private float RailTo(Passage g, bool left)
    {
        var side = g.Start + g.Along * (left ? 0f : g.Width) + g.Inwards * g.Length;
        var end = Stretches.Select(s => left ? s.InnerTop[^1] : s.InnerTop[0]).MinBy(p => Vector2.DistanceSquared(p, side));
        var usual = g.Length - BankFor(g.Length - 0.7f) - 0.45f;
        return Vector2.Distance(end, side) > 4f ? usual : Math.Clamp(Vector2.Dot(end - g.Start, g.Inwards) - 0.1f, usual, g.Length - 0.45f);
    }

    private static void BuildPassage(MapMesh mesh, Passage g, float leftRail, float rightRail)
    {
        const float springing = 1.75f, opening = 3.5f, rail = Height + ParapetHeight;
        var center = g.Width / 2f;
        // Porta Vecchia is older than the walls: still the stone of the medieval gate.
        var old = g.Name == "Porta Vecchia";
        foreach (var front in new[] { true, false })
        {
            var start = front ? g.Start : g.Start + g.Inwards * g.Length + g.Along * g.Width;
            var side = front ? 1f : -1f;
            var wall = new Facade(mesh, new Frame(Ground(start), Ground(g.Along * side), Vector3.UnitY, Ground(-g.Inwards * side)), g.Width);
            if (front) wall.Archway(Arch.Round, 0f, g.Width, Height, opening, springing, g.Length, old ? Paint.WarmStone : Paint.OldBrick, Paint.Shade(Paint.OldDarkBrick, 1.1f));
            if (old && front) mesh.At(Detail.Near, () => Blocks(wall, center, springing, opening));
            wall.Band(Arch.Round, center, 0f, springing, opening, 0.32f, 0.1f, Paint.WarmStone, Paint.Shade(Paint.WarmStone, 0.92f));
            wall.Slab(0f, Height - 0.3f, g.Width, Height - 0.05f, 0.16f, Paint.WarmStone);
            wall.Slab(0f, Height, g.Width, rail, ParapetThick, Paint.OldBrick, true, from: -ParapetThick);
            wall.Slab(-0.04f, rail, g.Width + 0.04f, rail + 0.08f, ParapetThick + 0.1f, Paint.WarmStone, false, from: -ParapetThick - 0.05f);
            // The passage sticks out of the bank: rails on its two sides, up to where the walls take over.
            foreach (var (x, deep) in new[] { (0f, front ? Lean + 0.45f : g.Length - rightRail), (g.Width - 0.3f, front ? Lean + 0.45f : g.Length - leftRail) })
                mesh.Box(wall.Frame, x, Height, -deep, x + 0.3f, rail, -ParapetThick, Paint.OldBrick, true);
            mesh.At(Detail.Near, () => TownHouse.Lantern(wall, 0.35f, 2.6f));
            if (front) wall.Slab(center - 0.4f, springing + opening / 2f + 0.36f, center + 0.4f, Height - 0.34f, 0.14f, Paint.Marble);
        }
        Vector3 Deck(float x, float depth) => Ground(g.Start + g.Along * x + g.Inwards * depth, Height + 0.012f);
        mesh.Face(Vector3.UnitY, Paint.Gravel, true, Surface.Plain, Deck(0f, 0f), Deck(g.Width, 0f), Deck(g.Width, g.Length), Deck(0f, g.Length));
        mesh.At(Detail.Near, () => mesh.Light(Ground(g.Middle(g.Length / 2f), 2.6f)));
    }

    /// <summary>Blocks of travertine around an arch.</summary>
    private static void Blocks(Facade wall, float center, float springing, float opening)
    {
        var random = new Random(1244);
        for (var y = 0.05f; y < Height - 0.4f; y += 0.38f)
        for (var x = 0.04f; x < wall.Width - 0.3f;)
        {
            var next = Math.Min(wall.Width - 0.04f, x + 0.4f + (float)random.NextDouble() * 0.45f);
            // The corner closest to the arch: no block may stand out into the opening.
            var middle = new Vector2(Math.Clamp(center, x, next) - center, Math.Max(0f, y - springing));
            if (middle.Length() > opening / 2f + 0.02f || y > springing + opening / 2f) wall.Rect(x, y, next - 0.03f, y + 0.35f, 0.02f, Paint.Grain(Paint.WarmStone, random));
            x = next;
        }
    }

    private static void BuildRamp(MapMesh mesh, Ramp r)
    {
        var f = new Frame(Ground(r.At), Ground(r.Along), Vector3.UnitY, Ground(r.Out));
        const float end = RampLength + RampLanding, y = Height + 0.012f, thick = 0.25f, rail = 0.8f;
        var step = Paint.Shade(Paint.Gravel, 0.94f);
        const int courses = 12;
        for (var i = 0; i < courses; i++)
        {
            float t0 = i / (float)courses, t1 = (i + 1f) / courses;
            mesh.Face(Vector3.UnitY, i % 2 == 0 ? Paint.Gravel : step, true, Surface.Plain,
                f.At(RampLength * t0, y * t0, RampWidth), f.At(RampLength * t1, y * t1, RampWidth), f.At(RampLength * t1, y * t1, -Bank * t1), f.At(RampLength * t0, y * t0, -Bank * t0));
        }
        mesh.Face(Vector3.UnitY, Paint.Gravel, true, Surface.Plain, f.At(RampLength, y, RampWidth), f.At(end, y, RampWidth), f.At(end, y, -Bank - 0.2f), f.At(RampLength, y, -Bank - 0.2f));
        // Brick sides with a low wall to hold on to.
        foreach (var (z, side) in new[] { (RampWidth, 1f), (RampWidth - thick, -1f) })
        {
            var low = side > 0f ? 0f : 1f;
            mesh.Face(f.Out * side, Paint.OldBrick, true, Surface.Plain, f.At(0f, 0f, z), f.At(RampLength, y * low, z), f.At(RampLength, y + rail, z), f.At(0f, rail, z));
            mesh.Face(f.Out * side, Paint.OldBrick, true, Surface.Plain, f.At(RampLength, y * low, z), f.At(end, y * low, z), f.At(end, y + rail, z), f.At(RampLength, y + rail, z));
        }
        mesh.Face(-f.Right, Paint.WarmStone, true, Surface.Plain, f.At(0f, 0f, RampWidth), f.At(0f, 0f, RampWidth - thick), f.At(0f, rail, RampWidth - thick), f.At(0f, rail, RampWidth));
        mesh.Face(Vector3.UnitY, Paint.WarmStone, true, Surface.Plain, f.At(0f, rail, RampWidth), f.At(RampLength, y + rail, RampWidth), f.At(RampLength, y + rail, RampWidth - thick), f.At(0f, rail, RampWidth - thick));
        mesh.Face(Vector3.UnitY, Paint.WarmStone, true, Surface.Plain, f.At(RampLength, y + rail, RampWidth), f.At(end, y + rail, RampWidth), f.At(end, y + rail, RampWidth - thick), f.At(RampLength, y + rail, RampWidth - thick));
        // The end of the landing, closed.
        mesh.Face(f.Right, Paint.OldBrick, true, Surface.Plain, f.At(end, 0f, RampWidth), f.At(end, 0f, 0f), f.At(end, y, -Bank), f.At(end, y, RampWidth));
        mesh.Box(f, end - thick, y, -Bank * 0.8f, end, y + rail, RampWidth, Paint.OldBrick, true);
    }

    /// <summary>Lamps and benches along the walk on the side of the parapet, trees across it.</summary>
    private void Furnish(MapMesh mesh, Func<Vector2, bool> isFree)
    {
        mesh.Rise = Height;
        var random = new Random(1593);
        foreach (var s in Stretches)
        {
            var next = 6f;
            var lamp = true;
            for (var i = 0; i + 1 < s.OuterTop.Count; i++)
            {
                Vector2 a = s.OuterTop[i], b = s.OuterTop[i + 1];
                var length = (b - a).Length();
                for (; next < length; next += 9f)
                {
                    var inwards = -Right(a, b);
                    var at = Vector2.Lerp(a, b, next / length) + inwards * 1.1f;
                    if (!Outline.Contains(s.Top, at + inwards * 1.5f) || Passages.Any(g => g.Contains(at, 1f)) || !isFree(at)) continue;
                    var f = Frame.Standing(Ground(at), MathF.Atan2(inwards.X, inwards.Y) * 180f / MathF.PI);
                    if (lamp) Furniture.LampPost(mesh, f);
                    else Furniture.Bench(mesh, f);
                    lamp = !lamp;
                    var tree = at + inwards * 3.4f;
                    if (Outline.Contains(s.Top, tree) && Outline.Contains(s.Top, tree + inwards * 0.8f) && isFree(tree)) Furniture.Tree(mesh, Frame.Standing(Ground(tree), random.Next(360)), random);
                }
                next -= length;
            }
        }
        mesh.Rise = 0f;
    }
}
