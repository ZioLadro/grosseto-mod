using System.Numerics;
using GrossetoMod.Core.Map;

public static class MapTests
{
    private static readonly string Layout = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "map.json"));
    private static readonly MapMesh Town = PoliceTests.Town.Value;
    private static readonly MapLayout Plan = OldTown.Plan(Layout);
    private static readonly Rampart Walls = Rampart.Plan(Plan);

    public static void LayoutHasTheKnownPlaces()
    {
        var layout = MapLayout.Read(Layout, 1f);
        Check.True(layout.Buildings.Any(b => b.Id == Cathedral.OsmId), "the cathedral is missing");
        Check.True(layout.Buildings.Any(b => b.Id == ProvincePalace.OsmId), "the palace is missing");
        Check.True(layout.Squares.Any(s => s.Name == "Piazza Dante"), "the square is missing");
        foreach (var b in layout.Buildings) Check.True(Outline.Area(b.Outline) > 0f, $"building {b.Id} is not counter-clockwise");
    }

    public static void ScaleShrinksThePlan()
    {
        var (full, half) = (MapLayout.Read(Layout, 1f), MapLayout.Read(Layout, 0.5f));
        Check.True(Math.Abs(Outline.Area(half.Buildings[0].Outline) * 4f / Outline.Area(full.Buildings[0].Outline) - 1f) < 0.05f, "half the scale is not a quarter of the area");
    }

    public static void EveryFaceIsSound()
    {
        foreach (var t in Town.Triangles)
        foreach (var p in new[] { t.A, t.B, t.C })
            Check.True(float.IsFinite(p.X + p.Y + p.Z), "a corner is not a number");
        var flat = Town.Triangles.Count(t => Vector3.Cross(t.B - t.A, t.C - t.A).Length() < 1e-9f);
        Check.Equal(0, flat);
        Check.Equal(0, Town.Solid.Count % 3);
        Check.True(Town.Triangles.All(t => t.Color >= 0 && t.Color < Town.Colors.Count), "a colour is missing");
    }

    public static void StaysWithinItsBudget()
    {
        Check.True(Town.Triangles.Count < 1_300_000, $"{Town.Triangles.Count} triangles");
        // What is drawn wherever one looks from.
        var far = Town.Triangles.Count(t => t.Detail != Detail.Near);
        Check.True(far < 180_000, $"{far} triangles from afar");
        var crowded = Town.Triangles.Where(t => t.Detail == Detail.Near).GroupBy(t => (MathF.Floor(t.A.X / 24f), MathF.Floor(t.A.Z / 24f))).Max(g => g.Count());
        Check.True(crowded < 45_000, $"{crowded} small triangles in one place");
        Check.True(Town.Colors.Count <= 1024, $"{Town.Colors.Count} colours");
    }

    public static void CatsHaveARealPlaceToWait()
    {
        foreach (var name in GrossetoMod.Core.Pets.TownSpots.Names)
            Check.Equal(1, Town.Places.Count(p => p.Name == name));
    }

    public static void ArrivalIsFreeAndOnTheGround()
    {
        var feet = PiazzaDante.Arrival + Vector3.UnitY * 0.3f;
        Check.True(Hit(feet, -Vector3.UnitY) < 1f, "no ground under the arrival");
        for (var i = 0; i < 16; i++)
            Check.True(Hit(feet, Towards(i, 16)) > 0.6f, "something stands on the arrival");
    }

    public static void NobodyCanLeaveTheTown()
    {
        foreach (var height in new[] { 0.5f, 1.5f, 8f, 25f })
            for (var i = 0; i < 180; i++)
                Check.True(Hit(new Vector3(8f, height, -3f), Towards(i, 180)) <= OldTown.Reach * 2f, $"a gap at step {i}, height {height}");
    }

    public static void EverythingWithinReachIsInsideTheBounds()
    {
        foreach (var p in OldTown.Edge(Plan.OuterWall, 14f))
            Check.True(Math.Abs(p.X - OldTown.Middle.X) < OldTown.Reach && Math.Abs(p.Y - OldTown.Middle.Y) < OldTown.Reach, $"{p} is out of bounds");
        foreach (var place in Town.Places) Check.True(Hit(place.At + Vector3.UnitY * 0.5f, -Vector3.UnitY) < 0.8f, $"no ground at {place.Name}");
    }

    public static void WallsHaveTheirGatesAndRamps()
    {
        Check.Equal(3, Walls.Passages.Count);
        Check.Equal(4, Walls.Stretches.Count);
        Check.True(Walls.Ramps.Count >= 6, $"{Walls.Ramps.Count} ramps");
        foreach (var s in Walls.Stretches) Check.True(Outline.Area(s.Top) > 0f, "the top of a stretch is inside out");
        // The walk is broken at Porta Nuova: a way up is needed on both sides of it.
        foreach (var side in new[] { 1, 2 }) Check.True(Walls.Ramps.Any(r => Outline.Contains(Walls.Stretches[side].Top, r.At + r.Along * 10.5f - r.Out * 3.5f)), $"no way up on side {side}");
    }

    /// <summary>On foot from the bus stop to every gate and every ramp, between the buildings.</summary>
    public static void EveryGateAndRampCanBeReached()
    {
        const float step = 0.5f;
        var lots = new Lots(Plan.Buildings.Concat(Plan.Backdrop).Where(b => !OldTown.InTheWay(b, Walls)));
        var edge = OldTown.Edge(Plan.OuterWall, 14f);
        bool Free(Vector2 p) => Outline.Contains(edge, p) && !lots.Near(p, 0.3f) && (!Walls.Covers(p) || Walls.Passages.Any(g => g.Contains(p) && Math.Abs(Vector2.Dot(p - g.Middle(0f), g.Along)) < 1.4f));
        (int, int) Key(Vector2 p) => ((int)MathF.Round(p.X / step), (int)MathF.Round(p.Y / step));
        var start = Key(new Vector2(PiazzaDante.Arrival.X, PiazzaDante.Arrival.Z));
        var seen = new HashSet<(int x, int y)> { start };
        var next = new Queue<(int x, int y)>(seen);
        while (next.TryDequeue(out var at))
            foreach (var to in new[] { (at.x + 1, at.y), (at.x - 1, at.y), (at.x, at.y + 1), (at.x, at.y - 1) })
                if (!seen.Contains(to) && Free(new Vector2(to.Item1, to.Item2) * step))
                {
                    seen.Add(to);
                    next.Enqueue(to);
                }
        bool Reached(Vector2 p) => Enumerable.Range(-2, 5).Any(x => Enumerable.Range(-2, 5).Any(y => seen.Contains((Key(p).Item1 + x, Key(p).Item2 + y))));
        foreach (var g in Walls.Passages)
        {
            Check.True(Reached(g.Middle(g.Length + 1.5f)), $"{g.Name} cannot be reached from inside");
            Check.True(Reached(g.Middle(g.Length / 2f)), $"{g.Name} is blocked");
            Check.True(Reached(g.Middle(-2f)), $"{g.Name} does not lead out");
        }
        foreach (var r in Walls.Ramps) Check.True(Reached(r.Bottom), $"the ramp at {r.At} cannot be reached");
    }

    public static void MonumentsStandInTheirPlace()
    {
        foreach (var name in Monuments.Names)
        {
            Check.True(Plan.Points.ContainsKey(name), $"{name} is not in the plan");
            Check.True(Town.Places.Any(p => p.Name == name), $"{name} cannot be visited");
        }
        var ids = new[] { Churches.SanFrancescoId, Churches.CloisterId, Churches.MisericordiaId, Churches.SanPietroId, Churches.ClarisseId, Fortress.KeepId, Fortress.HousesId, Fortress.ChapelId };
        foreach (var id in ids.Concat(Monuments.Styles.Keys)) Check.True(Plan.Buildings.Any(b => b.Id == id), $"building {id} is not in the plan");
        // The citadel is drawn at the height of the walls: it must stand on them.
        foreach (var lot in Plan.Buildings.Where(b => b.Id is Fortress.KeepId or Fortress.HousesId or Fortress.ChapelId))
            foreach (var p in lot.Outline) Check.True(Walls.IsOnTop(p), $"{lot.Name} hangs over the edge at {p}");
    }

    public static void KnownPlacesAreFree()
    {
        foreach (var place in Town.Places)
            for (var i = 0; i < 8; i++)
                Check.True(Hit(place.At + Vector3.UnitY * 0.9f, Towards(i, 8)) > 0.35f, $"something stands on {place.Name}");
    }

    public static void PassagesOfTheMonumentsAreOpen()
    {
        var gate = Fortress.Gate - Fortress.GateInwards * 3f;
        var inwards = new Vector3(Fortress.GateInwards.X, 0f, Fortress.GateInwards.Y);
        Check.True(Hit(new Vector3(gate.X, Rampart.Height + 1f, gate.Y), inwards) > 6f, "the gate of the fortress is closed");
        // From the square, through the arch, into the cloister.
        Check.True(Hit(new Vector3(27f, 1f, 283.3f) * new Vector3(OldTown.Scale, 1f, OldTown.Scale), Vector3.UnitX) > 6f, "the way into the cloister is closed");
    }

    public static void TheFlatCanBeFurnishedAndEntered()
    {
        var flat = new Flat(Plan);
        Check.True(flat.Tiles.Count > 130, $"{flat.Tiles.Count} tiles");
        foreach (var (x, y) in flat.Tiles)
        {
            var at = flat.Tile(x, y) + Vector3.UnitY * 0.4f;
            Check.True(Math.Abs(Hit(at, -Vector3.UnitY) - 0.4f) < 0.01f, $"no floor under tile {x},{y}");
            for (var i = 0; i < 8; i++) Check.True(Hit(at, Towards(i, 8)) > 0.24f, $"something stands on tile {x},{y}");
        }
        // Straight in from the street, then from one room to the other.
        Check.True(Hit(flat.Doorstep + Vector3.UnitY, -flat.Front.Out) > 4f, "the door is walled up");
        Check.True(Hit(flat.At((flat.Left + flat.Right) / 2f, 4.6f, 1f), -flat.Front.Out) > 2f, "the second room is closed");
        // Nobody gets out through the walls, the windows or the ceiling.
        for (var i = 0; i < 90; i++) Check.True(Hit(flat.At(6.3f, 7.4f, 1.5f), Towards(i, 90)) < 11f, "a gap in the walls");
        Check.True(Hit(flat.Inside, Vector3.UnitY) < Flat.Ceiling, "no ceiling");
    }

    public static void ThePlacesForWorkCanBeFurnishedAndEntered()
    {
        var all = Estates.All(Plan);
        var homes = all.Where(e => e.Deed.Trade == Trade.None).ToList();
        Check.Equal(4, homes.Count);
        Check.Equal("Laundry, Bar, CarWash", string.Join(", ", all.Skip(4).Select(e => e.Deed.Trade)));
        Check.True(homes.Zip(homes.Skip(1), (a, b) => a.Tiles.Count < b.Tiles.Count && a.Deed.Staff < b.Deed.Staff).All(ok => ok), "not from the smallest to the largest: " + string.Join(", ", homes.Select(e => e.Tiles.Count)));
        Check.True(all.SelectMany(e => e.Deed.Docks.SelectMany(d => new[] { d.Dock, d.Parking }).Append(e.Deed.GridId)).GroupBy(id => id).All(g => g.Count() == 1 && Guid.TryParse(g.Key, out _)), "an identity twice");
        foreach (var shed in all.Skip(1))
        {
            var name = shed.Deed.Code;
            Check.Equal(shed.Deed.Staff, shed.Idle.Count);
            Check.Equal(shed.Deed.Docks.Count, shed.Docks.Count);
            var random = new Random(7);
            foreach (var (x, y) in shed.Tiles.OrderBy(_ => random.Next()).Take(150))
            {
                var at = shed.Tile(x, y) + Vector3.UnitY * 0.4f;
                Check.True(Math.Abs(Hit(at, -Vector3.UnitY) - 0.4f) < 0.01f, $"{name}: no floor under tile {x},{y}");
                for (var i = 0; i < 4; i++) Check.True(Hit(at, Towards(i, 4)) > 0.24f, $"{name}: something stands on tile {x},{y}");
            }
            foreach (var at in shed.Idle) for (var i = 0; i < 8; i++) Check.True(Hit(at + Vector3.UnitY, Towards(i, 8)) > 0.3f, $"{name}: nobody can wait at {at}");
            Check.True(Hit(shed.Doorstep + Vector3.UnitY, -shed.Front.Out) > 4f, $"{name}: the door is walled up");
            // The gate itself is not part of the walls.
            bool ThroughTheDoor(Vector3 way)
            {
                var from = shed.Middle - shed.Front.Origin;
                var outwards = Vector3.Dot(way, shed.Front.Out);
                var there = Vector3.Dot(from, shed.Front.Right) - Vector3.Dot(way, shed.Front.Right) * Vector3.Dot(from, shed.Front.Out) / outwards;
                return outwards > 0f && MathF.Abs(there - Vector3.Dot(shed.Doorstep - shed.Front.Origin, shed.Front.Right)) < shed.Door.Y / 2f;
            }
            for (var i = 0; i < 90; i++) Check.True(ThroughTheDoor(Towards(i, 90)) || Hit(shed.Middle + Vector3.UnitY * 1.5f, Towards(i, 90)) < 60f, $"{name}: a gap in the walls");
            Check.True(Hit(shed.Inside, Vector3.UnitY) < shed.Height, $"{name}: no ceiling");
            // A van is three metres wide, and there must be room to unload it.
            foreach (var dock in shed.Docks)
                foreach (var side in new[] { -1.4f, 0f, 1.4f })
                    Check.True(Hit(dock + shed.Front.Right * side + shed.Front.Out * -0.9f + Vector3.UnitY * 0.8f, shed.Front.Out) > 5.8f, $"{name}: something stands where the vans go");
        }
    }

    /// <summary>Where the walls do not meet at a right angle, a slit was left next to the street wall.</summary>
    public static void TheCornersOfTheRoomsAreClosed()
    {
        foreach (var place in Estates.All(Plan))
        {
            var near = new List<Vector3>();
            for (var i = 0; i < Town.Solid.Count; i += 3)
                if (Enumerable.Range(i, 3).Any(k => Vector3.Distance(Town.Solid[k], place.Middle) < 60f)) for (var k = i; k < i + 3; k++) near.Add(Town.Solid[k]);
            var tiles = place.Tiles.Select(t => place.Tile(t.X, t.Y)).ToList();
            var front = -place.Front.Out;
            // From the squares that are the furthest to the left, to the right, and in the middle.
            foreach (var from in new[] { tiles.MinBy(t => Vector3.Dot(t, place.Front.Right)), tiles.MaxBy(t => Vector3.Dot(t, place.Front.Right)), tiles[tiles.Count / 2] })
                for (var i = 0; i < 720; i++)
                {
                    var way = Towards(i, 720);
                    var eye = from + Vector3.UnitY * 0.35f;
                    var far = Hit(eye, way, near);
                    if (far < 45f && far > 0f && Vector3.Dot(eye + way * far - place.Front.Origin, place.Front.Out) < 0.05f) continue;
                    var x = Vector3.Dot(eye - place.Front.Origin, place.Front.Right) + Vector3.Dot(way, place.Front.Right) * Vector3.Dot(eye - place.Front.Origin, front) / Vector3.Dot(way, place.Front.Out);
                    if (Vector3.Dot(way, place.Front.Out) > 0f && MathF.Abs(x - place.Door.X) < place.Door.Y / 2f + 0.05f) continue;
                    throw new Exception($"{place.Deed.Code}: a slit at {i / 2f} degrees from {from}, {far:0.0} m, x {x:0.00}");
                }
        }
    }

    /// <summary>Water, light switches and a dumpster, as in the places of Hyland Point, where one can get at them.</summary>
    public static void HomesHaveWhatThoseOfHylandPointHave()
    {
        foreach (var home in Estates.All(Plan).Where(e => e.Deed.Trade == Trade.None))
        {
            var name = home.Deed.Code;
            Check.True(home.Tap is { } tap && Hit(tap.At(0f, 1.3f, 0.2f), tap.Out) > 1f, $"{name}: no way to the tap");
            Check.Equal(string.Join(",", Enumerable.Range(0, home.Lamps.Count())), string.Join(",", home.Switches.SelectMany(s => s.Lamps).OrderBy(i => i)));
            var intercom = home.Intercom ?? throw new Exception($"{name}: nowhere to save");
            Check.True(home.Switches.All(s => (s.At.Origin - intercom.Origin).Length() > 0.2f), $"{name}: the intercom on the switch");
            Check.True(home.Samples is not { } board || Math.Abs(Vector3.Dot(board.Origin - intercom.Origin, home.Front.Right)) > Estates.SamplesWide + 0.1f, $"{name}: the intercom on the samples");
            Check.True(Math.Abs(Vector3.Dot(intercom.Origin - home.Front.Origin, home.Front.Right) - home.Door.X) > home.Door.Y / 2f + 0.19f, $"{name}: the intercom on the door");
            foreach (var at in home.Switches.Select(s => s.At).Append(intercom))
            {
                Check.True(Hit(at.At(0f, 0f, 0.1f), at.Out) > 0.8f, $"{name}: no way to the switch");
                Check.True(Hit(at.At(0f, 0f, 0.1f), -at.Out) < 0.12f, $"{name}: a switch without a wall");
                foreach (var m in Town.Models) Check.True((m.At + Vector3.UnitY * m.Model.Space.Y / 2f - at.Origin).Length() > 0.2f + m.Model.Space.X / 2f || Math.Abs(m.At.Y + m.Model.Space.Y / 2f - at.Origin.Y) > m.Model.Space.Y / 2f + 0.1f, $"{name}: {m.Model.Source} on the switch");
            }
            var bin = home.Dumpster ?? throw new Exception($"{name}: no dumpster");
            var x = Vector3.Dot(bin.Origin - home.Front.Origin, home.Front.Right);
            Check.True(Math.Abs(x - home.Door.X) > home.Door.Y / 2f + Estates.DumpsterWide / 2f + 0.3f, $"{name}: the dumpster in front of the door");
            foreach (var dock in home.Docks) Check.True(Math.Abs(x - Vector3.Dot(dock - home.Front.Origin, home.Front.Right)) > 1.5f + Estates.DumpsterWide / 2f, $"{name}: the dumpster where the van stands");
            foreach (var side in new[] { -1f, 0f, 1f })
            {
                Check.True(Hit(bin.At(side * Estates.DumpsterWide / 2f, 0.7f, 0.12f), bin.Out) > Estates.DumpsterDeep + 1.4f, $"{name}: no room for the dumpster");
                Check.True(Hit(bin.At(side * Estates.DumpsterWide / 2f, 0.7f, 0.5f), -bin.Out) < 0.6f, $"{name}: no wall behind the dumpster at {side}: {string.Join(" ", new[] { 0.3f, 0.7f, 1.2f }.Select(y => Hit(bin.At(side * Estates.DumpsterWide / 2f, y, 0.5f), -bin.Out).ToString("0.00")))}");
            }
        }
    }

    /// <summary>The station takes four squares by two, and whoever uses it stands on the ones in front.</summary>
    public static void EveryBusinessHasRoomForItsStation()
    {
        foreach (var place in Estates.All(Plan))
        {
            Check.Equal(place.Deed.Trade != Trade.None, place.Counter != null);
            if (place.Counter is not { } at) continue;
            Check.Equal(180, at.Degrees);
            for (var x = 0; x < 4; x++)
                for (var y = 0; y < 4; y++) Check.True(place.Tiles.Contains((at.X - x, at.Y - y)), $"{place.Deed.Code}: no square {at.X - x},{at.Y - y}");
        }
    }

    private static Vector3 Towards(int i, int count) => new(MathF.Cos(i * MathF.Tau / count), 0f, MathF.Sin(i * MathF.Tau / count));

    /// <summary>Distance to the first solid face looking at the ray, as the game sees them.</summary>
    private static float Hit(Vector3 from, Vector3 towards) => Hit(from, towards, Town.Solid);

    private static float Hit(Vector3 from, Vector3 towards, IReadOnlyList<Vector3> solid)
    {
        var best = float.PositiveInfinity;
        for (var i = 0; i < solid.Count; i += 3)
        {
            Vector3 a = solid[i], ab = solid[i + 1] - a, ac = solid[i + 2] - a;
            var normal = Vector3.Cross(ab, ac);
            var facing = Vector3.Dot(normal, towards);
            if (facing >= 0f) continue;
            var distance = Vector3.Dot(normal, a - from) / facing;
            if (distance < 0f || distance >= best) continue;
            var p = from + towards * distance - a;
            var size = normal.LengthSquared();
            float u = Vector3.Dot(Vector3.Cross(p, ac), normal) / size, v = Vector3.Dot(Vector3.Cross(ab, p), normal) / size;
            if (u >= -1e-4f && v >= -1e-4f && u + v <= 1.0002f) best = distance;
        }
        return best;
    }
}

/// <summary>Materials, textures and printed things of the town.</summary>
public static class StyleTests
{
    private static readonly string Layout = File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Data", "map.json"));
    private static readonly MapMesh Town = PoliceTests.Town.Value;

    public static void ShadesKeepTheirMaterial()
    {
        Check.Equal(Stuff.Brick, Paint.StuffOf(Paint.Shade(Paint.Brick, 0.5f)));
        Check.Equal(Stuff.Tiles, Paint.StuffOf(Paint.Shade(Paint.Tiles, 3f)));
        Check.Equal(Stuff.Stone, Paint.StuffOf(Paint.Grain(Paint.WarmStone, new Random(1))));
        Check.Equal(Stuff.Plaster, Paint.StuffOf(Paint.Toned(Paint.Cream)));
        Check.Equal(Stuff.Flat, Paint.StuffOf(Paint.Iron));
    }

    public static void TonesAreDarkerAndLessColourful()
    {
        foreach (var color in Town.Colors)
        {
            var toned = Paint.Toned(color);
            (int, int) Range(uint c) { var p = new[] { (int)(c >> 16) & 255, (int)(c >> 8) & 255, (int)c & 255 }; return (p.Max(), p.Max() - p.Min()); }
            var ((before, wide), (after, narrow)) = (Range(color), Range(toned));
            Check.True(after <= before + 1 && narrow <= wide + 1, $"{color:X8} became {toned:X8}");
        }
    }

    public static void MergedShadesStayClose()
    {
        var merged = Cover.Merge(Town.Colors);
        Check.Equal(Town.Colors.Count, merged.Length);
        for (var i = 0; i < merged.Length; i++)
        {
            Check.Equal(Paint.StuffOf(Town.Colors[i]), Paint.StuffOf(merged[i]));
            for (var shift = 0; shift < 24; shift += 8) Check.True(Math.Abs((int)((Town.Colors[i] >> shift) & 255) - (int)((merged[i] >> shift) & 255)) <= 9, "a colour moved too far");
        }
        Check.True(merged.Distinct().Count(c => Paint.StuffOf(c) is var s && s != Stuff.Flat && !Paint.Indoors(s)) < 90, "too many materials");
        Check.True(merged.Distinct().Count(c => Paint.Indoors(Paint.StuffOf(c))) < 30, "too many materials indoors");
    }

    public static void PicturesLieUprightOnWalls()
    {
        foreach (var t in Town.Triangles.Where(t => t.Detail == Detail.Always))
        {
            var normal = Vector3.Normalize(Vector3.Cross(t.B - t.A, t.C - t.A));
            var (across, up) = Cover.Axes(normal);
            Check.True(MathF.Abs(Vector3.Dot(across, up)) < 0.01f && MathF.Abs(across.Length() - 1f) < 0.01f && MathF.Abs(up.Length() - 1f) < 0.01f, "the directions are not square");
            Check.True(MathF.Abs(across.Y) < 0.01f, "the rows of bricks are not level");
        }
    }

    public static void RoofTilesRepeatWithoutSeams()
    {
        var p = RoofTiles.Draw();
        Check.Equal(RoofTiles.Size * RoofTiles.Size, p.Length);
        Check.True(p.All(s => s is >= 0f and <= 1f), "a shade is out of range");
        Check.True(p.Average() is > 0.4f and < 0.9f, "too dark or too bright");
    }

    public static void AdvertsFitOnTheSheet()
    {
        var names = Ads.Names.ToList();
        Check.True(Ads.Posters.Count >= 10, "too few adverts");
        for (var i = 0; i < names.Count; i++)
        {
            var a = Ads.Find(names[i]);
            Check.True(a.X0 >= 0f && a.Y0 >= 0f && a.X1 <= 1f && a.Y1 <= 1f && a.X0 < a.X1 && a.Y0 < a.Y1, $"{names[i]} is off the sheet");
            for (var k = 0; k < i; k++)
            {
                var b = Ads.Find(names[k]);
                Check.True(a.X1 <= b.X0 || b.X1 <= a.X0 || a.Y1 <= b.Y0 || b.Y1 <= a.Y0, $"{names[i]} covers {names[k]}");
            }
        }
        foreach (var p in Town.Pictures) Check.True(p.Name.StartsWith(Ads.GameMark) || names.Contains(p.Name), $"{p.Name} is not on the sheet");
    }

    public static void AdvertsCanBeRead()
    {
        // Seen from the front, the left side is on the left: the third corner lies up and to the right.
        foreach (var p in Town.Pictures.Where(p => MathF.Abs(p.Out.Y) < 0.5f))
        {
            var right = Vector3.Cross(Vector3.UnitY, -p.Out);
            Check.True(Vector3.Dot(p.B - p.A, right) > 0f && p.D.Y > p.A.Y, $"{p.Name} is mirrored or upside down");
        }
    }

    public static void NothingCoversThePosters()
    {
        var before = Town.Pictures.Count;
        Check.True(before > 1000, $"{before} pictures");
        Check.Equal(0, Covered.Remove(Town));

        var mesh = new MapMesh();
        var wall = Frame.Standing(Vector3.Zero);
        mesh.Print(Ads.Posters[0], wall, 0.6f, 1f, 0f, 1.9f, 0.03f);
        mesh.Print(Ads.Posters[1], wall, 5.6f, 1f, 5f, 1.9f, 0.03f);
        mesh.Box(wall, 0.4f, 0f, -0.1f, 2f, 2.5f, 0.07f, Paint.DarkWood);
        Check.Equal(1, Covered.Remove(mesh));
        Check.Equal(Ads.Posters[1], mesh.Pictures.Single().Name);
    }

    public static void ThingsDoNotBlockTheKnownPlaces()
    {
        Check.True(Town.Props.Count > 60, $"{Town.Props.Count} things");
        foreach (var (kind, at, _) in Town.Props)
        foreach (var place in Town.Places)
            Check.True(Vector3.Distance(at, place.At) > MathF.Max(MapMesh.SizeOf(kind).X, MapMesh.SizeOf(kind).Z) / 2f + 0.6f, $"{kind} stands on {place.Name}");
    }

    public static void NoGardenWallStandsInAStreet()
    {
        var layout = OldTown.Plan(Layout);
        var walls = OldTown.GardenWalls(layout, _ => false).ToList();
        Check.True(walls.Count > 8, $"{walls.Count} walls");
        foreach (var (from, to) in walls)
        foreach (var street in layout.Streets)
            Check.True(Streets.Distance((from + to) / 2f, street.Line) >= street.Width / 2f, $"{street.Name} {from} {to}");
    }
}
