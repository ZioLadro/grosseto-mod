using System.Numerics;
using GrossetoMod.Core.Homes;
using static GrossetoMod.Core.Map.Shapes;

namespace GrossetoMod.Core.Map;

/// <summary>
/// The flat for sale: the ground floor of a real house in Via Galilei, with rooms one can walk into.
/// Depths are measured from the street wall inwards.
/// </summary>
public sealed class Flat : IEstate
{
    public const long HouseId = 485420663;
    /// <summary>Side of the squares in which the game places furniture.</summary>
    public const float TileSize = 0.5f;
    public const float Floor = 0.06f;
    public const float Ceiling = 3f;
    public const float DoorAt = 2f, DoorWidth = 1.1f, DoorHeight = 2.2f;

    private const float GroundHeight = 3.3f;
    private const float WallThickness = 0.35f, SideThickness = 0.2f;
    private const float WindowWidth = 1.6f, WindowBottom = 1f, WindowTop = 2.35f;
    private const float PartitionAt = 5.6f, PartitionThickness = 0.14f, ArchWidth = 1.6f;
    /// <summary>The kitchen bench of the game, and how far its back goes into the wall, so that it does not reach the squares.</summary>
    public const float BenchScale = 0.97f, BenchSunk = 0.03f;
    /// <summary>Of the game's bench: the two ends and the front of what is under it.</summary>
    private const float BenchLeft = 1.18f, BenchRight = 1.22f, BenchFront = 0.28f;
    /// <summary>How far the cabinets go into the wall, and their front from their middle.</summary>
    private const float CabinetsSunk = 0.2f, CabinetsFront = 0.29f;
    private const float CounterFrom = 1.3f, CounterTo = 3.7f, CounterDepth = 0.6f;
    /// <summary>The first column of tiles: the side walls lean outwards.</summary>
    private const float TilesFrom = -1.5f;

    private readonly IReadOnlyList<Vector2> _outline, _inner;
    private readonly Vector2 _corner, _along, _inwards;
    private static readonly int Living = Homes.Rooms.Mark("living"), Bedroom = Homes.Rooms.Mark("bedroom");

    internal readonly record struct Hole(float X0, float Y0, float X1, float Y1);

    public Flat(MapLayout layout)
    {
        var outline = layout.Buildings.First(b => b.Id == HouseId).Outline;
        // The street wall is the southern one: put it first.
        var front = Enumerable.Range(0, outline.Count).OrderBy(i => Outline.OutOf(outline, i).Y).First();
        _outline = outline.Skip(front).Concat(outline.Take(front)).ToList();
        _inner = Outline.Moved(_outline, i => i is 0 or 2 ? -WallThickness : -SideThickness) ?? throw new InvalidOperationException("the house of the flat is too small");
        _corner = _outline[0];
        _along = Vector2.Normalize(_outline[1] - _outline[0]);
        _inwards = -Outline.OutOf(_outline, 0);
        Front = new Frame(Ground(_corner), Ground(_along), Vector3.UnitY, Ground(-_inwards));
        Tiles = FindTiles();
        Depth = _inner.Max(p => Vector2.Dot(p - _corner, _inwards));
        (Left, Right) = (_inner.Min(p => Vector2.Dot(p - _corner, _along)), _inner.Max(p => Vector2.Dot(p - _corner, _along)));
    }

    public Deed Deed { get; } = new("grossetomod_flat", "Appartamento Via Galilei", "6f1b1a52-7c1e-4d0b-9a35-47524f534554", 2, Array.Empty<(string, string)>());
    public float Height => Ceiling;
    public Vector3 Door => new(DoorAt, DoorWidth, DoorHeight);
    public bool Rolling => false;
    /// <summary>Between the door and the window, or from the arch.</summary>
    public Frame View(string room) => new(room == "bedroom" ? At(3.4f, PartitionAt + 0.35f, 1.75f) : At(3f, 0.75f, 1.75f), Front.Right, Vector3.UnitY, -Front.Out);
    public Frame? Samples => new Frame(Front.At(3.55f, Floor + 1.4f, -WallThickness - 0.006f), Front.Right, Vector3.UnitY, -Front.Out);
    public Vector3 Middle => At(3.5f, 4.4f);
    public (int X, int Y, int Degrees)? Counter => null;
    public float LampRange => 7.5f;
    public bool White => false;
    /// <summary>Outside, next to the door: the rooms are small.</summary>
    public IReadOnlyList<Vector3> Idle => new[] { Front.At(0.25f, 0.03f, 0.7f), Front.At(1f, 0.03f, 0.7f) };
    public Frame? Tap => RightWall.Moved((CounterFrom + CounterTo) / 2f, Floor);
    public bool TapInBench => true;
    public IReadOnlyList<(Frame, IReadOnlyList<int>)> Switches => new (Frame, IReadOnlyList<int>)[]
    {
        (new Frame(Front.At(DoorAt + DoorWidth / 2f + 0.3f, Floor + 1.2f, -WallThickness - 0.006f), Front.Right, Vector3.UnitY, -Front.Out), new[] { 0 }),
        (RightWall.Moved(PartitionAt + 0.25f, Floor + 1.2f), new[] { 1 }),
    };
    public Frame? Intercom => new Frame(Front.At(DoorAt + DoorWidth / 2f + 0.54f, Floor + 1.2f, -WallThickness - 0.006f), Front.Right, Vector3.UnitY, -Front.Out);
    public Frame? Dumpster => Front.Moved(6.8f, 0f);
    public IReadOnlyList<Vector3> Docks => Array.Empty<Vector3>();

    /// <summary>The street wall: x to the right along the street, z out of the house.</summary>
    public Frame Front { get; }
    /// <summary>Extent of the rooms in the street wall's own directions.</summary>
    public float Left { get; }
    public float Right { get; }
    public float Depth { get; }

    /// <summary>Free squares of the floor, as column and row.</summary>
    public IReadOnlyList<(int X, int Y)> Tiles { get; }

    /// <summary>Middle of a square, on the floor.</summary>
    public Vector3 Tile(int x, int y) => At(TilesFrom + (x + 0.5f) * TileSize, (y + 0.5f) * TileSize);

    /// <summary>A point on the floor.</summary>
    public Vector3 At(float along, float depth, float height = 0f) => Front.At(along, Floor + height, -depth);

    public Vector3 Doorstep => Front.At(DoorAt, 0.1f, 1.5f);
    public Vector3 Inside => At(DoorAt, 2f, 0.1f);
    public IEnumerable<Vector3> Lamps => new[] { At(3.4f, 2.9f, 2.45f), At(3f, 7.3f, 2.45f) };
    /// <summary>For the "for sale" sign, between the door and the window.</summary>
    public Vector3 Sign => Front.At(3.35f, 1.55f, 0.08f);

    public void Build(MapMesh mesh, MapLayout.Lot lot, Func<Vector2, Side> looksOnto)
    {
        var style = OldTown.Ordinary(lot) with { Wall = Paint.PaleYellow, Shutter = Paint.GreenShutter, UpperFloors = 2, GroundHeight = GroundHeight, FloorHeight = 2.65f, Fine = true, Lamp = false };
        TownHouse.Build(mesh, _outline, style, lot.Id, looksOnto, i => i is 0 or 2);

        var door = new Hole(DoorAt - DoorWidth / 2f, 0f, DoorAt + DoorWidth / 2f, Floor + DoorHeight);
        Facade street = Facade.Over(mesh, _outline, 0), yard = Facade.Over(mesh, _outline, 2);
        Outside(street, style, door, Paint.RoomWall, Living, Window(5.4f));
        Outside(yard, style, null, Paint.FloralPaper, Bedroom, Window(yard.Width / 2f));
        Corners(street, _inner[0], _inner[1], style.GroundHeight, Paint.RoomWall, Living);
        Corners(yard, _inner[2], _inner[3], style.GroundHeight, Paint.FloralPaper, Bedroom);
        street.Band(Arch.Flat, DoorAt, 0f, Floor + DoorHeight, DoorWidth, 0.16f, 0.08f, style.Trim);
        street.Slab(door.X0 - 0.1f, 0f, door.X1 + 0.1f, Floor, 0.12f, Paint.Shade(style.Trim, 0.9f));
        mesh.At(Detail.Far, () => street.Rect(door.X0, 0f, door.X1, door.Y1, 0.02f, Paint.Wood));
        mesh.At(Detail.Near, () => TownHouse.Lantern(street, 3.35f, 2.35f));

        mesh.Along = Front.Right;
        // Each room has its own floor. The border is under the partition.
        var border = _corner + _inwards * (PartitionAt + PartitionThickness / 2f);
        foreach (var (way, room) in new[] { (-_along, "living"), (_along, "bedroom") })
            mesh.Marked(Homes.Rooms.Mark(room, floor: true), () => TownHouse.Cap(mesh, Outline.KeepLeft(_outline, border, way), Floor, Paint.FloorBoards, true, true));
        mesh.Along = default;
        mesh.At(Detail.Near, () => Rooms(mesh));
        Estates.CloseCeiling(mesh, _outline, Ceiling);
        Partition(mesh);
        Kitchen(mesh);
        Furnish(mesh, yard.Frame.At(yard.Width / 2f, 0f));
        Estates.DrawSamples(mesh, Samples!.Value);
    }

    private static Hole Window(float center) => new(center - WindowWidth / 2f, WindowBottom, center + WindowWidth / 2f, WindowTop);

    /// <summary>The wall ends square: where the next one leans outwards, a slit would stay open between the two.</summary>
    /// <param name="a">The corners of the room at the ends of the wall.</param>
    internal static void Corners(Facade wall, Vector2 a, Vector2 b, float top, uint inside, int mark)
    {
        var f = wall.Frame;
        float Along(Vector2 p) => Vector3.Dot(Ground(p) - f.Origin, f.Right);
        foreach (var (from, to) in new[] { (Along(a), 0.02f), (wall.Width - 0.02f, Along(b)) })
            if (to - from > 0.02f)
                wall.Mesh.Marked(mark, () => wall.Mesh.Face(-f.Out, inside, true, Surface.Plain, f.At(from, 0f, -WallThickness - 0.003f), f.At(to, 0f, -WallThickness - 0.003f), f.At(to, top, -WallThickness - 0.003f), f.At(from, top, -WallThickness - 0.003f)));
    }

    /// <summary>A wall one can see through, drawn on both sides.</summary>
    /// <param name="mark">Of the inner side, see <see cref="MapMesh.Mark"/>.</param>
    internal static void Outside(Facade wall, HouseStyle style, Hole? door, uint inside, int mark, params Hole[] windows)
    {
        var mesh = wall.Mesh;
        var holes = door is { } d ? windows.Append(d).ToArray() : windows;
        Pierced(mesh, wall.Frame, 0f, wall.Width, style.GroundHeight, WallThickness, style.Wall, inside, 0, mark, holes);
        wall.Slab(0f, style.GroundHeight - 0.08f, wall.Width, style.GroundHeight + 0.06f, 0.07f, style.Trim);
        // The plinth stops at the door.
        var x = 0f;
        if (door is { } gap)
        {
            wall.Slab(0f, 0f, gap.X0 - 0.16f, 0.5f, 0.05f, Paint.Shade(style.Trim, 0.9f));
            x = gap.X1 + 0.16f;
        }
        wall.Slab(x, 0f, wall.Width, 0.5f, 0.05f, Paint.Shade(style.Trim, 0.9f));
        foreach (var window in windows) Pane(wall, style, window);
    }

    private static void Pane(Facade wall, HouseStyle style, Hole window)
    {
        var mesh = wall.Mesh;
        var (x0, y0, x1, y1) = window;
        var middle = (x0 + x1) / 2f;
        wall.Band(Arch.Flat, middle, y0, y1, x1 - x0, 0.1f, 0.05f, style.Trim);
        wall.Slab(x0 - 0.15f, y0 - 0.1f, x1 + 0.15f, y0, 0.12f, style.Trim);
        mesh.At(Detail.Near, () =>
        {
            const float back = -0.2f, front = -0.15f;
            foreach (var bar in new[] { x0, middle - 0.03f, x1 - 0.06f }) mesh.Box(wall.Frame, bar, y0, back, bar + 0.06f, y1, front, Paint.White);
            foreach (var bar in new[] { y0, y0 + 0.8f, y1 - 0.06f }) mesh.Box(wall.Frame, x0, bar, back, x1, bar + 0.06f, front, Paint.White);
            if (style.Shutter != 0)
            foreach (var side in new[] { x0 - 0.86f, x1 + 0.11f })
            {
                wall.Slab(side, y0, side + 0.75f, y1, 0.07f, style.Shutter);
                for (var y = y0 + 0.12f; y < y1 - 0.08f; y += 0.14f) wall.Rect(side + 0.06f, y, side + 0.69f, y + 0.035f, 0.076f, Paint.Shade(style.Shutter, 0.7f));
            }
        });
        mesh.At(Detail.Far, () => wall.Rect(x0, y0, x1, y1, 0.02f, Paint.Glass));
        // Panes cannot be seen, but nobody climbs through them.
        foreach (var order in new[] { false, true })
        {
            Vector3 a = wall.Frame.At(x0, y0, -0.17f), b = wall.Frame.At(x1, y0, -0.17f), c = wall.Frame.At(x1, y1, -0.17f), e = wall.Frame.At(x0, y1, -0.17f);
            mesh.Block(a, order ? b : c, order ? c : b);
            mesh.Block(a, order ? c : e, order ? e : c);
        }
    }

    /// <summary>A solid wall with rectangular holes, next to each other. Its back has another colour.</summary>
    private static void Pierced(MapMesh mesh, Frame f, float x0, float x1, float top, float thick, uint front, uint back, int frontMark, int backMark, params Hole[] holes)
    {
        void Piece(float a, float bottom, float b, float up)
        {
            if (b - a < 0.01f || up - bottom < 0.01f) return;
            mesh.Marked(frontMark, () => mesh.Box(f, a, bottom, -thick, b, up, 0f, front, true));
            mesh.Marked(backMark, () => mesh.Face(-f.Out, back, f.At(a, bottom, -thick - 0.004f), f.At(b, bottom, -thick - 0.004f), f.At(b, up, -thick - 0.004f), f.At(a, up, -thick - 0.004f)));
        }
        var x = x0;
        foreach (var hole in holes.OrderBy(h => h.X0))
        {
            Piece(x, 0f, hole.X0, top);
            Piece(hole.X0, 0f, hole.X1, hole.Y0);
            Piece(hole.X0, hole.Y1, hole.X1, top);
            x = hole.X1;
        }
        Piece(x, 0f, x1, top);
    }

    private void Rooms(MapMesh mesh)
    {
        foreach (var side in new[] { 1, 3 })
        {
            Vector2 a = _inner[side], b = _inner[(side + 1) % 4];
            // The bedroom, behind the partition, has its wallpaper.
            float Depth(Vector2 p) => Vector2.Dot(p - _corner, _inwards);
            var split = Vector2.Lerp(a, b, (PartitionAt + PartitionThickness / 2f - Depth(a)) / (Depth(b) - Depth(a)));
            foreach (var (from, to) in new[] { (a, split), (split, b) })
            {
                var into = Ground(-Outline.OutOf(_inner, side));
                var living = Depth((from + to) / 2f) < PartitionAt;
                mesh.Marked(living ? Living : Bedroom, () => mesh.Face(into, living ? Paint.RoomWall : Paint.FloralPaper, true, Surface.Plain, Ground(from), Ground(to), Ground(to, Ceiling), Ground(from, Ceiling)));
                Skirt(mesh, from, to, into);
            }
        }
        // The two walls with windows, the one on the street up to the door, and both sides of the partition up to the arch.
        Vector2 On(float along, float depth) => _corner + _along * along + _inwards * depth;
        var (a0, b0) = Span(WallThickness);
        Skirt(mesh, On(a0, WallThickness), On(DoorAt - DoorWidth / 2f - Estates.FrameWide, WallThickness), Ground(_inwards));
        Skirt(mesh, On(DoorAt + DoorWidth / 2f + Estates.FrameWide, WallThickness), On(b0, WallThickness), Ground(_inwards));
        Skirt(mesh, _inner[2], _inner[3], Ground(-Outline.OutOf(_inner, 2)));
        foreach (var (depth, into) in new[] { (PartitionAt, -_inwards), (PartitionAt + PartitionThickness + 0.004f, _inwards) })
        {
            var (from, to) = Span(depth);
            var arch = Span(PartitionAt);
            var middle = (arch.Left + arch.Right) / 2f;
            Skirt(mesh, On(from, depth), On(middle - ArchWidth / 2f - 0.1f, depth), Ground(into));
            Skirt(mesh, On(middle + ArchWidth / 2f + 0.1f, depth), On(to, depth), Ground(into));
        }
        TownHouse.Cap(mesh, _inner, Ceiling, Paint.RoomCeiling, false, true);
        for (var v = 1.1f; v < Depth - 0.3f; v += 1.2f)
        {
            if (Math.Abs(v - PartitionAt) < 0.3f) continue;
            var (left, right) = Span(v);
            mesh.Box(Front, left, Ceiling - 0.16f, -v - 0.09f, right, Ceiling, -v + 0.09f, Paint.RoomBeam);
        }
        foreach (var lamp in Lamps)
        {
            // A fan in each room, with the light under it.
            var f = Frame.Standing(lamp) with { Origin = new Vector3(lamp.X, Ceiling - Models.Fan.Space.Y, lamp.Z) };
            mesh.Put(f, 0f, 0f, 0f, Models.Fan, 20f, hung: true);
            mesh.Turned(f, Paint.LampGlass, 10, false, Surface.Tube, new Ring(-0.07f, 0.05f, 0.05f), new Ring(-0.04f, 0.1f, 0.1f), new Ring(0.01f, 0.11f, 0.11f));
        }
    }

    /// <summary>The board at the foot of a wall.</summary>
    internal static void Skirt(MapMesh mesh, Vector2 a, Vector2 b, Vector3 into)
    {
        var f = new Frame(Ground(a, Floor), Ground(Vector2.Normalize(b - a)), Vector3.UnitY, into);
        mesh.Box(f, 0f, 0f, 0f, (b - a).Length(), 0.1f, 0.018f, Paint.Skirting, back: false);
    }

    private void Partition(MapMesh mesh)
    {
        var (left, right) = Span(PartitionAt);
        var middle = (left + right) / 2f;
        Pierced(mesh, Front.Moved(0f, 0f, -PartitionAt), left - 0.1f, right + 0.1f, Ceiling, PartitionThickness, Paint.RoomWall, Paint.FloralPaper, Living, Bedroom, new Hole(middle - ArchWidth / 2f, 0f, middle + ArchWidth / 2f, 2.4f));
        mesh.At(Detail.Near, () =>
        {
            foreach (var side in new[] { middle - ArchWidth / 2f - 0.1f, middle + ArchWidth / 2f }) mesh.Box(Front, side, Floor, -PartitionAt - PartitionThickness - 0.03f, side + 0.1f, 2.4f, -PartitionAt + 0.03f, Paint.RoomBeam);
            mesh.Box(Front, middle - ArchWidth / 2f - 0.1f, 2.4f, -PartitionAt - PartitionThickness - 0.03f, middle + ArchWidth / 2f + 0.1f, 2.52f, -PartitionAt + 0.03f, Paint.RoomBeam);
        });
    }

    /// <summary>Against the wall on the right. For show: the game's own appliances go on the tiles.</summary>
    private void Kitchen(MapMesh mesh)
    {
        const float middle = (CounterFrom + CounterTo) / 2f, wide = CounterTo - CounterFrom;
        var f = RightWall.Moved(0f, Floor);
        var bench = Models.KitchenBench.Times(BenchScale);
        mesh.Put(f, middle, 0f, bench.Space.Z / 2f - BenchSunk, bench);
        const float hang = 1.6f;
        var top = bench.Top;
        mesh.BlockBox(f, CounterFrom, 0f, 0f, CounterTo, top, CounterDepth);
        var cabinets = Models.KitchenCabinets;
        mesh.Put(f, middle, hang, cabinets.Space.Z / 2f - CabinetsSunk, cabinets, hung: true);
        mesh.Put(f, CounterFrom + 0.3f, top, 0.26f, Models.Mug, 40f);
        mesh.Put(f, CounterTo - 0.3f, top, 0.24f, Models.Jar);
        mesh.Put(f, CounterTo - 0.5f, top, 0.22f, Models.Cleaner);
        mesh.At(Detail.Near, () =>
        {
            // In Hyland Point both stand in a niche, and only their fronts are drawn: here one sees their sides.
            var deep = bench.Space.Z / 2f - BenchSunk + BenchFront * BenchScale - 0.004f;
            float left = middle - BenchLeft * BenchScale - 0.003f, right = middle + BenchRight * BenchScale - 0.003f;
            foreach (var x in new[] { left, right - 0.018f }) mesh.Box(f, x, 0f, 0f, x + 0.018f, 0.675f * BenchScale, deep, Paint.CabinetWood);
            mesh.Box(f, middle - cabinets.Space.X / 2f, hang, 0f, middle + cabinets.Space.X / 2f, hang + cabinets.Space.Y, cabinets.Space.Z / 2f - CabinetsSunk + CabinetsFront - 0.003f, Paint.CabinetWhite, back: false);
        });
        // White tiles between the bench and the cabinets.
        mesh.At(Detail.Near, () => mesh.Box(f, middle - wide / 2f, top - 0.02f, 0f, middle + wide / 2f, hang, 0.012f, Paint.WallSquares, back: false));
    }

    /// <summary>What hangs on the walls: the floor is left to the player.</summary>
    private void Furnish(MapMesh mesh, Vector3 yardWindow)
    {
        // Seen from the room, a wall looks the other way.
        var street = new Frame(Front.At(0f, Floor, -WallThickness - 0.006f), Front.Right, Vector3.UnitY, -Front.Out);
        Curtains(street, 5.4f);
        Estates.DoorFrame(mesh, street, Door, Paint.RoomBeam);
        mesh.Put(street, 3.55f, 1.75f, 0.02f, Models.WallClock, hung: true);
        var depth = Vector2.Dot(new Vector2(yardWindow.X, yardWindow.Z) - _corner, _inwards);
        var along = Vector2.Dot(new Vector2(yardWindow.X, yardWindow.Z) - _corner, _along);
        var yard = Front.Moved(0f, Floor, -depth + WallThickness + 0.006f);
        Curtains(yard, along);
        // Over the place for the bed.
        var wall = RightWall.Moved(0f, Floor);
        mesh.Put(wall, PartitionAt + 1.9f, 1.35f, 0.04f, Models.BeachDay.Times(0.75f), hung: true);

        void Curtains(Frame f, float x)
        {
            const float rail = WindowTop + 0.1f - Floor;
            foreach (var side in new[] { -1f, 1f }) mesh.Put(f, x + side * (WindowWidth / 2f - 0.05f), rail - Models.Curtain.Space.Y, 0.06f, Models.Curtain, hung: true);
            mesh.At(Detail.Near, () => mesh.Rod(f.At(x - WindowWidth / 2f - 0.3f, rail, 0.06f), f.At(x + WindowWidth / 2f + 0.3f, rail, 0.06f), 0.015f, Paint.Iron));
            // What holds the rail.
            foreach (var side in new[] { -1f, 1f }) mesh.At(Detail.Near, () => mesh.Box(f, x + side * (WindowWidth / 2f + 0.24f) - 0.012f, rail - 0.03f, 0f, x + side * (WindowWidth / 2f + 0.24f) + 0.012f, rail + 0.03f, 0.075f, Paint.Iron));
        }
    }

    /// <summary>The wall on the right as seen from the street: x inwards from the corner, z into the room.</summary>
    private Frame RightWall
    {
        get
        {
            var along = Vector2.Normalize(_inner[2] - _inner[1]);
            return new Frame(Ground(_inner[1]), Ground(along), Vector3.UnitY, Ground(-Outline.OutOf(_inner, 1)));
        }
    }

    /// <summary>From wall to wall at a depth.</summary>
    private (float Left, float Right) Span(float depth)
    {
        float Cross(Vector2 a, Vector2 b)
        {
            float da = Vector2.Dot(a - _corner, _inwards) - depth, db = Vector2.Dot(b - _corner, _inwards) - depth;
            return Vector2.Dot(Vector2.Lerp(a, b, da / (da - db)) - _corner, _along);
        }
        return (Cross(_inner[0], _inner[3]), Cross(_inner[1], _inner[2]));
    }

    private List<(int, int)> FindTiles()
    {
        var tiles = new List<(int, int)>();
        var counter = RightWall;
        Vector2 origin = new(counter.Origin.X, counter.Origin.Z), along = new(counter.Right.X, counter.Right.Z), into = new(counter.Out.X, counter.Out.Z);
        for (var x = 0; x < 30; x++)
        for (var y = 0; y < 30; y++)
        {
            float u0 = TilesFrom + x * TileSize, v0 = y * TileSize, u1 = u0 + TileSize, v1 = v0 + TileSize;
            var corners = new[] { (u0, v0), (u1, v0), (u1, v1), (u0, v1) }.Select(c => _corner + _along * c.Item1 + _inwards * c.Item2).ToList();
            var free = corners.All(c => Outline.Contains(_inner, c))
                && (v1 < PartitionAt || v0 > PartitionAt + PartitionThickness)
                // The door must be able to open.
                && (v1 > WallThickness + DoorWidth + 0.1f == false ? u1 < DoorAt - DoorWidth / 2f - 0.05f || u0 > DoorAt + DoorWidth / 2f + 0.05f : true)
                && corners.All(c => Vector2.Dot(c - origin, into) > CounterDepth || Vector2.Dot(c - origin, along) is < CounterFrom or > CounterTo);
            if (free) tiles.Add((x, y));
        }
        return tiles;
    }
}
