using System.Numerics;
using GrossetoMod.Core.Damage;
using GrossetoMod.Core.Map;
using GrossetoMod.Core.Net;

public static class DamageTests
{
    private static readonly Lazy<MapMesh> TownOnce = new(() => OldTown.Build(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "map.json"))));
    private static MapMesh Town => TownOnce.Value;

    public static void AHoleStaysInItsPaneAndLeavesTeethOfGlass()
    {
        for (var seed = 0; seed < 200; seed++)
        {
            float width = 0.6f + seed % 7 * 0.2f, height = 1.5f + seed % 3 * 0.2f;
            var glass = BrokenGlass.Of(width, height, new Vector2(seed % 11 * 0.2f - 0.3f, seed % 13 * 0.2f - 0.3f), seed);
            foreach (var p in glass.Hole.Concat(glass.Edge)) Check.True(p.X > 0f && p.X < width && p.Y > 0f && p.Y < height, $"{seed}: {p} is out of the pane");
            var area = Enumerable.Range(0, glass.Hole.Count).Sum(i => Cross(glass.Hole[i] - glass.Hit, glass.Hole[(i + 1) % glass.Hole.Count] - glass.Hit) / 2f);
            Check.True(area > width * height * 0.35f && area < width * height * 0.9f, $"{seed}: the hole is {area / width / height:0.00} of the pane");
            for (var i = 0; i < glass.Hole.Count; i++)
                Check.True(Cross(glass.Hole[i] - glass.Hit, glass.Hole[(i + 1) % glass.Hole.Count] - glass.Hit) > 0f, $"{seed}: the hole crosses itself");
        }
    }

    public static void EverybodySeesTheSameHole()
    {
        BrokenGlass a = BrokenGlass.Of(1f, 1.8f, new(0.4f, 1f), 12), b = BrokenGlass.Of(1f, 1.8f, new(0.4f, 1f), 12), c = BrokenGlass.Of(1f, 1.8f, new(0.4f, 1f), 13);
        Check.True(a.Hole.SequenceEqual(b.Hole), "two holes from one blow");
        Check.True(!a.Hole.SequenceEqual(c.Hole), "all the panes break alike");
    }

    public static void PiecesFallToTheGround()
    {
        foreach (var speed in new[] { 0f, 1.5f })
            Check.True(MathF.Abs(BrokenGlass.Lift(speed, BrokenGlass.FallTime(1.4f, speed)) + 1.4f) < 1e-3f, "they stop in the air");
    }

    public static void WhatIsBrokenStaysSoUntilTheNight()
    {
        var damage = new StreetDamage(3, 2);
        Check.True(damage.Add(new(Breakable.Pane, 2, 0.1f, 0.2f)), "the pane");
        Check.True(!damage.Add(new(Breakable.Pane, 2, 0.5f, 0.5f)), "broken twice");
        Check.True(damage.Add(new(Breakable.Hydrant, 1, 0f, 0f)), "the hydrant");
        foreach (var wrong in new Break[] { new(Breakable.Pane, 3, 0f, 0f), new(Breakable.Pane, -1, 0f, 0f), new(Breakable.Hydrant, 2, 0f, 0f), new((Breakable)9, 0, 0f, 0f), new(Breakable.Pane, 0, float.NaN, 0f) })
            Check.True(!damage.Add(wrong), $"{wrong}");
        Check.Equal(2, damage.Broken.Count);
        Check.True(damage.IsBroken(Breakable.Hydrant, 1) && !damage.IsBroken(Breakable.Pane, 1), "the wrong thing");
        damage.Mend();
        Check.Equal(0, damage.Broken.Count);
    }

    public static void StreetMessagesSurviveTheTrip()
    {
        var broke = new Break(Breakable.Pane, 7, 0.25f, 1.1f);
        Check.True(StreetAsk.TryDecode(new StreetAsk { Broke = broke }.Encode(), out var ask) && ask.Broke == broke, "ask");
        Check.True(StreetAsk.TryDecode(new StreetAsk().Encode(), out ask) && ask.Broke == null, "empty ask");
        var moved = new Moved(4, 1f, 0f, -20f, 0f, 1f, 0f, 0f);
        Check.True(StreetNews.TryDecode(new StreetNews { Broken = { broke }, Moved = { moved } }.Encode(), out var news) && news.Broken.Single() == broke && news.Moved.Single() == moved, "news");
        Check.True(!StreetNews.TryDecode(new StreetNews { Moved = { moved with { Qy = 0f } } }.Encode(), out _), "a turn that is not one");
        Check.True(!StreetNews.TryDecode(new StreetNews { Moved = { moved with { X = 5000f } } }.Encode(), out _), "outside the world");
        Check.True(!StreetNews.TryDecode(new StreetNews { Broken = { broke with { Kind = (Breakable)8 } } }.Encode(), out _), "an unknown thing");
        Check.True(!StreetNews.TryDecode(new byte[] { 1, 2, 3 }, out _) && !StreetAsk.TryDecode(new byte[] { 1, 2, 3 }, out _), "rubbish");
        // Everything broken at once must still fit in one message.
        var all = new StreetNews { Broken = Enumerable.Range(0, Town.Panes.Count).Select(i => new Break(Breakable.Pane, i, 0.123456f, 1.234567f)).ToList(), Moved = Enumerable.Range(0, Town.Loose.Count).Select(i => new Moved(i, 123.4567f, 1.234567f, 123.4567f, 0.1234567f, 0.1234567f, 0.1234567f, 0.9765432f)).ToList() };
        Check.True(all.Encode().Length < Envelope.MaxSize - 4, $"{all.Encode().Length} bytes");
    }

    public static void EveryPaneIsWhereItsGlassIsDrawn()
    {
        Check.True(Town.Panes.Count > 80, $"{Town.Panes.Count} panes");
        var drawn = new DrawnSurfaces(Town.Triangles);
        var wrong = 0;
        foreach (var pane in Town.Panes)
        {
            Check.True(pane.Width > 0.4f && pane.Height > 1.5f, $"a pane of {pane.Width} x {pane.Height}");
            var middle = pane.Frame.At(pane.Width / 2f, pane.Height / 2f);
            if (drawn.First(middle + pane.Frame.Out * 0.02f, -pane.Frame.Out, 0.1f) is not { } face || Vector3.Distance(face.At, middle) > 0.005f || Vector3.Dot(face.Out, pane.Frame.Out) < 0.99f) wrong++;
        }
        Check.Equal(0, wrong);
    }

    public static void AMarkGoesOnTheFaceThatIsSeen()
    {
        var mesh = new MapMesh();
        var wall = Frame.Standing(Vector3.Zero);
        mesh.Box(wall, 0f, 0f, -0.3f, 4f, 3f, 0f, Paint.Cream, true);
        mesh.Box(wall, 1f, 1f, 0f, 2f, 2f, 0.1f, Paint.Marble);
        mesh.At(Detail.Far, () => mesh.Box(wall, 0f, 0f, 0f, 4f, 3f, 0.5f, Paint.Marble));
        var drawn = new DrawnSurfaces(mesh.Triangles);
        Check.True(drawn.First(new(1.5f, 1.4f, 2f), -Vector3.UnitZ, 4f) is { } sill && MathF.Abs(sill.At.Z - 0.1f) < 1e-4f && sill.Out.Z > 0.99f, "behind the sill");
        Check.True(drawn.First(new(3f, 1.4f, 2f), -Vector3.UnitZ, 4f) is { } plain && MathF.Abs(plain.At.Z) < 1e-4f, "not on the wall");
        Check.True(drawn.First(new(3f, 1.4f, 2f), -Vector3.UnitZ, 1.5f) == null, "too far");
        Check.True(drawn.First(new(3f, 1.4f, 2f), Vector3.UnitZ, 4f) == null, "behind the shooter");
    }

    public static void HydrantsStandAgainstWallsFarFromEachOther()
    {
        var all = Town.Props.Select((p, i) => (p.Kind, p.At, Out: Frame.Standing(p.At, p.Degrees).Out, Index: i)).Where(p => p.Kind == Prop.Hydrant).ToList();
        Check.True(all.Count is >= 8 and <= Hydrants.Most, $"{all.Count} hydrants");
        foreach (var h in all)
        {
            Check.True(Town.Loose.Contains(h.Index), "it cannot fall");
            Check.True(all.All(o => o.Index == h.Index || Vector3.Distance(o.At, h.At) >= Hydrants.Apart), "two together");
            Check.True(Town.Doors.All(d => Vector3.Distance(d.At, h.At) > 1.5f), "in front of a door");
            Check.True(Hit(h.At + Vector3.UnitY * 0.5f, -h.Out, 0.6f), $"no wall behind the one at {h.At}");
            Check.True(!Hit(h.At + Vector3.UnitY * 1.3f, h.Out, 1.9f), $"no room to pass at {h.At}");
        }
    }

    public static void LooseThingsAreLeftOutOfTheGround()
    {
        Check.Equal(Town.Loose.Count, Town.LooseSolid.Count);
        foreach (var (from, count) in Town.LooseSolid) Check.True(count == 36 && from % 3 == 0 && from + count <= Town.Solid.Count, "not a box");
        var kinds = Town.Loose.Select(i => Town.Props[i].Kind).ToHashSet();
        foreach (var kind in new[] { Prop.Bench, Prop.TrashCan, Prop.Crate, Prop.GarbageBag, Prop.Hydrant, Prop.Chair }) Check.True(kinds.Contains(kind), $"no loose {kind}");
        Check.True(kinds.All(k => k is not (Prop.Suv or Prop.Sedan or Prop.Dumpster or Prop.PoliceCar)), "cars do not get dragged");
        // The boxes are really those of the loose things, in the same order.
        foreach (var (prop, (from, count)) in Town.Loose.OrderBy(i => i).Zip(Town.LooseSolid))
        {
            var middle = Enumerable.Range(from, count).Aggregate(Vector3.Zero, (sum, i) => sum + Town.Solid[i]) / count;
            Check.True(Vector2.Distance(new(middle.X, middle.Z), new(Town.Props[prop].At.X, Town.Props[prop].At.Z)) < 0.05f, $"the box of {Town.Props[prop].Kind} is elsewhere");
        }
    }

    public static void NothingLooseStartsInsideSomethingElse()
    {
        // One inside the other they would jump apart as soon as they are free.
        var all = Town.Props.Select((p, i) => (p.Kind, p.At, F: Frame.Standing(p.At, p.Degrees), Size: MapMesh.SizeOf(p.Kind), Loose: Town.Loose.Contains(i))).ToList();
        foreach (var a in all.Where(p => p.Loose))
        foreach (var b in all)
        {
            if (a == b || Vector3.Distance(a.At, b.At) > 5f || a.At.Y + a.Size.Y < b.At.Y + 0.01f || b.At.Y + b.Size.Y < a.At.Y + 0.01f) continue;
            float Reach((Prop Kind, Vector3 At, Frame F, Vector3 Size, bool Loose) p, Vector3 axis) => MathF.Abs(Vector3.Dot(p.F.Right, axis)) * p.Size.X / 2f + MathF.Abs(Vector3.Dot(p.F.Out, axis)) * p.Size.Z / 2f;
            Check.True(new[] { a.F.Right, a.F.Out, b.F.Right, b.F.Out }.Any(axis => MathF.Abs(Vector3.Dot(a.At - b.At, axis)) > Reach(a, axis) + Reach(b, axis) - 0.01f), $"{a.Kind} at {a.At} is inside {b.Kind} at {b.At}");
        }
    }

    public static void NothingLooseStartsInsideAWallOrTheGround()
    {
        var loose = Town.LooseSolid.SelectMany(l => Enumerable.Range(l.From, l.Count)).ToHashSet();
        var wrong = new List<string>();
        foreach (var i in Town.Loose)
        {
            var (kind, at, degrees) = Town.Props[i];
            var (frame, size) = (Frame.Standing(at, degrees), MapMesh.SizeOf(kind));
            for (var t = 0; t + 2 < Town.Solid.Count; t += 3)
            {
                if (loose.Contains(t) || Vector3.Distance(Town.Solid[t], at) > 60f) continue;
                // Points of the face, seen from the thing.
                Vector3 a = Town.Solid[t], b = Town.Solid[t + 1], c = Town.Solid[t + 2], low = Vector3.Min(a, Vector3.Min(b, c)), high = Vector3.Max(a, Vector3.Max(b, c));
                if (low.X > at.X + 1.5f || high.X < at.X - 1.5f || low.Z > at.Z + 1.5f || high.Z < at.Z - 1.5f || low.Y > at.Y + size.Y || high.Y < at.Y + 0.03f) continue;
                if (Enters(frame, size, a, b, c)) { wrong.Add($"{kind} {i} at {at}: face {a} {b} {c}"); break; }
            }
        }
        Check.True(wrong.Count == 0, $"{wrong.Count}: {string.Join("; ", wrong.Take(6))}");
    }

    /// <summary>The face, cut by the six sides of the box, leaves something inside.</summary>
    private static bool Enters(Frame frame, Vector3 size, params Vector3[] face)
    {
        const float skin = 0.03f;
        var left = face.Select(p => p - frame.Origin).Select(p => new Vector3(Vector3.Dot(p, frame.Right), p.Y, Vector3.Dot(p, frame.Out))).ToList();
        foreach (var (axis, limit) in new[] { (Vector3.UnitX, size.X / 2f), (-Vector3.UnitX, size.X / 2f), (Vector3.UnitZ, size.Z / 2f), (-Vector3.UnitZ, size.Z / 2f), (Vector3.UnitY, size.Y), (-Vector3.UnitY, 0f) })
        {
            var cut = new List<Vector3>();
            for (var i = 0; i < left.Count; i++)
            {
                Vector3 a = left[i], b = left[(i + 1) % left.Count];
                float da = Vector3.Dot(a, axis) - limit + skin, db = Vector3.Dot(b, axis) - limit + skin;
                if (da <= 0f) cut.Add(a);
                if (da < 0f != db < 0f && da != db) cut.Add(a + (b - a) * (da / (da - db)));
            }
            left = cut;
            if (left.Count == 0) return false;
        }
        return true;
    }

    private static bool Hit(Vector3 from, Vector3 way, float reach)
    {
        for (var i = 0; i + 2 < Town.Solid.Count; i += 3)
        {
            Vector3 a = Town.Solid[i], e1 = Town.Solid[i + 1] - a, e2 = Town.Solid[i + 2] - a, h = Vector3.Cross(way, e2), s = from - a, q = Vector3.Cross(s, e1);
            var det = Vector3.Dot(e1, h);
            if (MathF.Abs(det) < 1e-9f) continue;
            float u = Vector3.Dot(s, h) / det, v = Vector3.Dot(way, q) / det, t = Vector3.Dot(e2, q) / det;
            if (u >= 0f && v >= 0f && u + v <= 1f && t > 0f && t < reach) return true;
        }
        return false;
    }

    private static float Cross(Vector2 a, Vector2 b) => a.X * b.Y - a.Y * b.X;
}
