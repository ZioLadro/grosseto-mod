using System.Numerics;
using GrossetoMod.Core.Police;
using static GrossetoMod.Core.Map.Shapes;

namespace GrossetoMod.Core.Map;

/// <summary>The whole centre inside the walls, with a strip of country around them. The Canapone monument is the origin.</summary>
public static class OldTown
{
    /// <summary>Compared with the real town: streets shorter, doors and people at full size.</summary>
    public const float Scale = 0.6f;

    /// <summary>How far from the walls the player can go.</summary>
    private const float Outside = 14f;

    /// <summary>Centre and half the side of the square that holds everything within reach.</summary>
    public static readonly Vector2 Middle = new(25f, 80f);
    public const float Reach = 218f;

    private static readonly uint[] Walls = { Paint.Cream, Paint.Ochre, Paint.Peach, Paint.Pink, Paint.PaleYellow, Paint.Rose, Paint.OrangePlaster };

    /// <summary>The plan as it is built: at our scale, with wider streets and the places for sale.</summary>
    public static MapLayout Plan(string layoutJson)
    {
        var layout = MapLayout.Read(layoutJson, Scale);
        Shed.Settle(layout);
        WideStreets.Widen(layout, Rampart.Plan(layout), id => PiazzaDante.Owns(id) || Monuments.Owns(id) || Estates.Owns(id) || id == PoliceHouse.LotId);
        return layout;
    }

    public static MapMesh Build(string layoutJson)
    {
        var layout = Plan(layoutJson);
        var rampart = Rampart.Plan(layout);
        var monuments = new Monuments(layout, rampart);
        var mesh = new MapMesh();
        var police = new PoliceHouse(layout);
        var paint = new PaintShop();
        var lots = new Lots(layout.Buildings.Concat(layout.Backdrop));

        mesh.Outer = layout.OuterWall;
        mesh.Roads = RoadMap.Read(layout, rampart, lots);

        // As far as grass and trees are seen from close by.
        var near = Edge(layout.OuterWall, Outside + 45f);
        Country.Build(mesh, near);
        TownHouse.Cap(mesh, layout.OuterWall, 0f, Paint.Paving, true, true);
        Streets.Build(mesh, layout, rampart, lots);
        rampart.Build(mesh, p => !lots.Near(p, 1.2f) && !monuments.Claims(p, 1.2f) && !rampart.Passages.Any(g => g.Contains(p, 2f)) && !rampart.Ramps.Any(r => r.Contains(p, 1.5f)));
        PiazzaDante.Build(mesh, layout, lots);
        monuments.Build(mesh, lots);
        foreach (var lot in layout.Buildings.Concat(layout.Backdrop))
        {
            if (PiazzaDante.Owns(lot.Id) || Monuments.Owns(lot.Id) || Estates.Owns(lot.Id) || lot.Id == PoliceHouse.LotId || InTheWay(lot, rampart)) continue;
            var raised = rampart.IsOnTop(Outline.Center(lot.Outline));
            if (raised) TownHouse.Shell(mesh, lot.Outline, 0f, Rampart.Height, Paint.DarkStone, true);
            mesh.Rise = raised ? Rampart.Height : 0f;
            TownHouse.Build(mesh, lot.Outline, Monuments.Styles.TryGetValue(lot.Id, out var style) ? style : Ordinary(lot), lot.Id, lots.LooksOnto);
            mesh.Rise = 0f;
        }
        var flat = new Flat(layout);
        flat.Build(mesh, layout.Buildings.First(b => b.Id == Flat.HouseId), lots.LooksOnto);
        var sheds = Shed.All(layout).Cast<Shed>().ToList();
        foreach (var shed in sheds) shed.Build(mesh, lots.LooksOnto);
        police.Build(mesh, lots.LooksOnto);
        bool InAYard(Vector2 p, float room) => police.Claims(p, room) || paint.Claims(p, room) || sheds.Any(s => s.Claims(p, room));
        // The cars of the police must get to every home for sale.
        var cars = new PoliceRoads(mesh.Roads, police.Station!);
        var homes = sheds.Select(s => s.Doorstep).Append(flat.Doorstep).Select(d => new Vector2(d.X, d.Z));
        var driven = homes.SelectMany(home => new[] { cars.Into(0, home), cars.Outwards(0, home)?.Track }).OfType<Track>().Select(t => t.Cut(0f, t.Length)).ToList();
        bool OnTheWay(Vector2 p) => driven.Any(d => Streets.Distance(p, d) < 2f);
        foreach (var (a, b) in GardenWalls(layout, p => rampart.Covers(p) || InAYard(p, 0.3f) || OnTheWay(p))) Furniture.GardenWall(mesh, a, b);
        Trees(mesh, layout, rampart, lots, p => monuments.Claims(p, 1.2f) || InAYard(p, 1.5f) || OnTheWay(p) || sheds.Any(s => s.Touches(p, 3f)), near);
        Country.Furnish(mesh, layout, near, lots);
        Barrier(mesh, layout.OuterWall);
        var inwards = MathF.Atan2(-flat.Front.Out.X, -flat.Front.Out.Z) * 180f / MathF.PI;
        mesh.Places.Insert(0, ("flat, inside", flat.Inside, inwards));
        mesh.Places.Insert(0, ("flat, door", flat.Doorstep, inwards));
        foreach (var shed in sheds)
        {
            var into = MathF.Atan2(-shed.Front.Out.X, -shed.Front.Out.Z) * 180f / MathF.PI;
            mesh.Places.Add((shed.Deed.Code + ", door", shed.Doorstep, into));
            mesh.Places.Add((shed.Deed.Code + ", inside", shed.Inside, into));
        }
        AddPlaces(mesh, layout, rampart, lots);
        StreetLife.Build(mesh, layout, rampart, lots, p => monuments.Claims(p, 0.6f) || InAYard(p, 0.3f) || p.Length() < 19f, OnTheWay);
        StreetLife.Hoardings(mesh, layout, rampart, lots);
        // Many doors give onto a closed courtyard: only those on a street can be somebody's front door.
        var doors = mesh.Doors.Select(d => OnStreet(layout, rampart, d)).OfType<MapMesh.Door>().ToList();
        mesh.Doors.Clear();
        mesh.Doors.AddRange(doors);
        Stalls.Build(mesh, layout, rampart, lots);
        RealShops.Open(mesh, layout, rampart.Covers);
        Stalls.AddServices(mesh, layout, rampart, lots);
        paint.Build(mesh);
        Stalls.AddSurgeon(mesh, rampart, lots);
        PortCrates.Build(mesh);
        Hydrants.Build(mesh, layout, rampart, lots, p => monuments.Claims(p, 0.6f) || InAYard(p, 0.5f) || OnTheWay(p));
        SkateShack.Build(mesh);
        bool Busy(Vector2 p) => monuments.Claims(p, 0.6f) || InAYard(p, 0.5f) || OnTheWay(p);
        HouseStyle? Plain(MapLayout.Lot lot) => PiazzaDante.Owns(lot.Id) || Monuments.Owns(lot.Id) || Monuments.Styles.ContainsKey(lot.Id) || Estates.Owns(lot.Id) || lot.Id == PoliceHouse.LotId || InTheWay(lot, rampart) ? null : Ordinary(lot);
        Recyclers.Build(mesh, layout, rampart, lots, Plain, Busy);
        Ladders.Build(mesh, layout, rampart, lots, Plain, Busy);
        Covered.Remove(mesh);
        mesh.Tufts.AddRange(Meadow.Sow(mesh, Edge(layout.OuterWall, Outside + 32f)));
        Bushes(mesh, rampart);
        // Last: the street furniture keeps away from the places above, and the square is already furnished.
        mesh.Places.Add(("Piazza Dante", PiazzaDante.Arrival, PiazzaDante.ArrivalDegrees));
        foreach (var wall in Graffiti.PaintWalls.All) mesh.Places.Add((wall.Place, wall.Stand, wall.Degrees + 180f));
        Lookouts.Add(mesh, sheds.Prepend<IEstate>(flat));
        Police.CheckpointPlan.Build(mesh);
        Stalls.AddGarden(mesh, rampart, lots, OnTheWay);
        Litter.Build(mesh, layout, lots, p => rampart.Covers(p) || monuments.Claims(p, 0.3f) || InAYard(p, 0.3f));
        return mesh;
    }

    private static MapMesh.Door? OnStreet(MapLayout layout, Rampart rampart, MapMesh.Door door)
    {
        const float pavement = 1.5f;
        var step = new Vector2(door.At.X + door.Out.X, door.At.Z + door.Out.Z);
        // Between a house and the foot of the walls there is often no way through.
        const float clear = 4f;
        if (Enumerable.Range(0, 8).Any(i => rampart.Covers(step + new Vector2(MathF.Cos(i * MathF.PI / 4f), MathF.Sin(i * MathF.PI / 4f)) * clear))) return null;
        var street = layout.Streets.Select(s => (Middle: Streets.Nearest(step, s.Line), s.Width)).MinBy(s => Vector2.Distance(s.Middle, step) - s.Width / 2f);
        return Vector2.Distance(street.Middle, step) < street.Width / 2f + pavement ? door with { Street = Shapes.Ground(street.Middle) } : null;
    }

    private static void AddPlaces(MapMesh mesh, MapLayout layout, Rampart rampart, Lots lots)
    {
        void Add(string name, Vector2 at, float height, Vector2 towards) => mesh.Places.Add((name, Ground(at, height + 0.1f), MathF.Atan2(towards.X, towards.Y) * 180f / MathF.PI));
        foreach (var name in new[] { "Corso Carducci", "Via Mazzini", "Via Amiata", "Via Garibaldi" })
            if (layout.Streets.Where(s => s.Name == name && !rampart.Covers(s.Line[s.Line.Count / 2])).OrderByDescending(s => (s.Line[^1] - s.Line[0]).Length()).FirstOrDefault() is { } street)
            {
                // The middle of the street, or the nearest wide enough spot.
                var middle = street.Line[street.Line.Count / 2];
                var spots = street.Line.Zip(street.Line.Skip(1), (a, b) => Enumerable.Range(0, 11).Select(i => Vector2.Lerp(a, b, i / 10f))).SelectMany(p => p).OrderBy(p => Vector2.Distance(p, middle)).ToList();
                Add(name, spots.FirstOrDefault(p => !lots.Near(p, 0.8f) && !Enumerable.Range(0, 8).Any(i => rampart.Covers(p + new Vector2(MathF.Cos(i * MathF.PI / 4f), MathF.Sin(i * MathF.PI / 4f)))) && !rampart.Passages.Any(g => g.Contains(p, 1f)), middle), 0f, street.Line[^1] - street.Line[0]);
            }
        foreach (var g in rampart.Passages)
        {
            Add($"{g.Name}, inside", g.Middle(g.Length + 2.5f), 0f, -g.Inwards);
            Add($"{g.Name}, outside", g.Middle(-5f), 0f, g.Inwards);
            Add($"{g.Name}, on top", g.Middle(g.Length / 2f), Rampart.Height, g.Inwards);
        }
        foreach (var gate in layout.Gates.Where(g => g.Gap > 0f)) Add(gate.Name, (gate.From + gate.To) / 2f, 0f, gate.To - gate.From);
        for (var i = 0; i < rampart.Ramps.Count; i++)
        {
            var r = rampart.Ramps[i];
            Add($"ramp {i}, bottom", r.Bottom, 0f, r.Along);
            Add($"ramp {i}, top", r.At + r.Along * (Rampart.RampLength + 1f) - r.Out * 1.9f, Rampart.Height, r.Along);
        }
        foreach (var (name, at) in layout.Points.Where(p => p.Key.StartsWith("Bastione")))
        {
            // The names stand in the middle of the bastions, sometimes in a house: take the nearest open spot.
            var open = Enumerable.Range(0, 400).Select(i => at + new Vector2(MathF.Cos(i * 0.7f), MathF.Sin(i * 0.7f)) * i * 0.06f)
                .First(p => rampart.IsOnTop(p) && !lots.Near(p, 1.5f) && !rampart.Passages.Any(g => g.Contains(p)));
            Add(name, open, Rampart.Height, -open);
        }
    }

    public static HouseStyle Ordinary(MapLayout.Lot lot)
    {
        var random = new Random((int)(lot.Id % 100003));
        return new HouseStyle
        {
            Wall = Walls[random.Next(Walls.Length)],
            UpperFloors = lot.Levels > 1 ? Math.Min(3, lot.Levels - 1) : Outline.Area(lot.Outline) < 14f ? 0 : random.Next(1, 4),
            Shutter = random.Next(3) == 0 ? Paint.BrownShutter : Paint.GreenShutter,
            FloorHeight = 2.5f + random.Next(3) * 0.15f,
            GroundHeight = 3.3f,
            Fine = Outline.Center(lot.Outline).Length() < 55f * Scale,
            Lamp = lot.Id % 2 == 0,
        };
    }

    /// <summary>The plan is not exact to the metre: nothing may stand in a gate or on a ramp.</summary>
    public static bool InTheWay(MapLayout.Lot lot, Rampart rampart) =>
        rampart.Passages.Any(g => Enumerable.Range(-6, (int)g.Length + 12).Any(d => Outline.Contains(lot.Outline, g.Middle(d)) || Outline.Contains(lot.Outline, g.Middle(d) + g.Along * 1.4f) || Outline.Contains(lot.Outline, g.Middle(d) - g.Along * 1.4f)));

    /// <summary>The streets are wider than the real ones: what is left of the garden walls beside them.</summary>
    public static IEnumerable<(Vector2 From, Vector2 To)> GardenWalls(MapLayout layout, Func<Vector2, bool> taken)
    {
        const float step = 0.5f, shortest = 1.5f;
        bool Free(Vector2 p) => !taken(p) && !layout.Streets.Any(s => Streets.Distance(p, s.Line) < s.Width / 2f + 0.4f);
        foreach (var fence in layout.Fences)
            for (var i = 0; i + 1 < fence.Count; i++)
            {
                var (from, to) = (fence[i], fence[i + 1]);
                var steps = Math.Max(1, (int)MathF.Ceiling(Vector2.Distance(from, to) / step));
                Vector2 At(int n) => Vector2.Lerp(from, to, n / (float)steps);
                for (var n = 0; n <= steps; n++)
                {
                    if (!Free(At(n))) continue;
                    var first = n;
                    while (n < steps && Free(At(n + 1))) n++;
                    var whole = first == 0 && n == steps;
                    if (n > first && (whole || Vector2.Distance(At(first), At(n)) >= shortest)) yield return (At(first), At(n));
                }
            }
    }

    private static void Trees(MapMesh mesh, MapLayout layout, Rampart rampart, Lots lots, Func<Vector2, bool> taken, IReadOnlyList<Vector2> near)
    {
        var random = new Random(1572);
        var standing = new List<Vector2>();
        foreach (var at in layout.Trees)
        {
            var raised = rampart.IsOnTop(at);
            // Not in a house, a gate, a street or another tree.
            if (!Outline.Contains(near, at) || lots.Near(at, 0.9f) || taken(at) || !raised && rampart.Covers(at) || standing.Any(p => Vector2.Distance(p, at) < 2.6f)
                || rampart.Passages.Any(g => g.Contains(at, 3f)) || rampart.Ramps.Any(r => r.Contains(at, 1.5f)) || Vector2.Distance(at, Vector2.Zero) < 26f
                || !raised && layout.Streets.Any(s => !s.Foot && Streets.Distance(at, s.Line) < s.Width / 2f + 0.4f)) continue;
            standing.Add(at);
            mesh.Rise = raised ? Rampart.Height : Outline.Contains(layout.OuterWall, at) ? 0f : -0.05f;
            Furniture.Tree(mesh, Frame.Standing(Ground(at), random.Next(360)), random);
            mesh.Rise = 0f;
        }
    }

    /// <summary>A bush here and there, in the grass.</summary>
    private static void Bushes(MapMesh mesh, Rampart rampart)
    {
        var random = new Random(1244);
        for (var i = 0; i < mesh.Tufts.Count; i += 200 + random.Next(300))
        {
            var at = mesh.Tufts[i];
            var flat = new Vector2(at.X, at.Z);
            if (mesh.Places.Any(p => Vector2.Distance(new(p.At.X, p.At.Z), flat) < 3f) || rampart.Passages.Any(g => g.Contains(flat, 3f)) || rampart.Ramps.Any(r => r.Contains(flat, 1.5f))) continue;
            var size = 1f + (float)random.NextDouble() * 0.9f;
            mesh.Grow(Plant.Leaves, at - Vector3.UnitY * 0.05f, new Vector3(size * 1.1f, size * 0.7f, size), random.Next(360));
        }
    }

    /// <summary>A simple shape around the walls: no corner of it can fold.</summary>
    public static List<Vector2> Edge(IReadOnlyList<Vector2> walls, float away)
    {
        var hull = new List<Vector2>();
        var sorted = walls.OrderBy(p => p.X).ThenBy(p => p.Y).ToList();
        foreach (var points in new[] { sorted, Enumerable.Reverse(sorted).ToList() })
        {
            var start = hull.Count;
            foreach (var p in points)
            {
                while (hull.Count >= start + 2 && Outline.Cross(hull[^1] - hull[^2], p - hull[^1]) <= 0f) hull.RemoveAt(hull.Count - 1);
                hull.Add(p);
            }
            hull.RemoveAt(hull.Count - 1);
        }
        return Outline.Moved(hull, _ => away) ?? hull;
    }

    /// <summary>Nobody walks off into the fields.</summary>
    private static void Barrier(MapMesh mesh, IReadOnlyList<Vector2> walls)
    {
        var edge = Edge(walls, Outside);
        for (var i = 0; i < edge.Count; i++)
        {
            Vector3 At(int k, float y) => Ground(edge[k % edge.Count], y);
            // Both faces: a one-sided wall would let through whoever comes from behind.
            mesh.Block(At(i, -1f), At(i + 1, -1f), At(i + 1, 40f));
            mesh.Block(At(i, -1f), At(i + 1, 40f), At(i, 40f));
            mesh.Block(At(i + 1, 40f), At(i + 1, -1f), At(i, -1f));
            mesh.Block(At(i, 40f), At(i + 1, 40f), At(i, -1f));
        }
    }
}

/// <summary>Finds quickly which building stands somewhere.</summary>
public sealed class Lots
{
    private const float Cell = 12f;
    private readonly Dictionary<(int, int), List<MapLayout.Lot>> _cells = new();

    public Lots(IEnumerable<MapLayout.Lot> buildings)
    {
        foreach (var lot in buildings)
        {
            var (from, to) = (Key(new Vector2(lot.Outline.Min(p => p.X), lot.Outline.Min(p => p.Y))), Key(new Vector2(lot.Outline.Max(p => p.X), lot.Outline.Max(p => p.Y))));
            for (var x = from.Item1; x <= to.Item1; x++)
            for (var y = from.Item2; y <= to.Item2; y++)
            {
                if (!_cells.TryGetValue((x, y), out var cell)) _cells[(x, y)] = cell = new List<MapLayout.Lot>();
                cell.Add(lot);
            }
        }
    }

    /// <summary>The square whose arcades face it.</summary>
    public IReadOnlyList<Vector2> Square { get; set; } = Array.Empty<Vector2>();

    public MapLayout.Lot? At(Vector2 p) => _cells.TryGetValue(Key(p), out var cell) ? cell.FirstOrDefault(b => Outline.Contains(b.Outline, p)) : null;

    public bool Occupied(Vector2 p) => _cells.TryGetValue(Key(p), out var cell) && cell.Any(b => Outline.Contains(b.Outline, p));

    public bool Near(Vector2 p, float distance) => Occupied(p) || Enumerable.Range(0, 8).Any(i => Occupied(p + new Vector2(MathF.Cos(i * MathF.PI / 4f), MathF.Sin(i * MathF.PI / 4f)) * distance));

    public Side LooksOnto(Vector2 p) => Occupied(p) ? Side.Blind : Square.Count > 2 && Outline.Contains(Square, p) ? Side.Square : Side.Street;

    private static (int, int) Key(Vector2 p) => ((int)MathF.Floor(p.X / Cell), (int)MathF.Floor(p.Y / Cell));
}
