using System.Numerics;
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
    private const float CounterFrom = 1.3f, CounterTo = 3.7f, CounterDepth = 0.6f;
    /// <summary>The first column of tiles: the side walls lean outwards.</summary>
    private const float TilesFrom = -1.5f;

    private readonly IReadOnlyList<Vector2> _outline, _inner;
    private readonly Vector2 _corner, _along, _inwards;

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

    public Deed Deed { get; } = new("grossetomod_flat", "Appartamento Via Galilei", "6f1b1a52-7c1e-4d0b-9a35-47524f534554", 0, Array.Empty<(string, string)>());
    public float Height => Ceiling;
    public Vector3 Door => new(DoorAt, DoorWidth, DoorHeight);
    public bool Rolling => false;
    public Vector3 Middle => At(3.5f, 4.4f);
    public (int X, int Y, int Degrees)? Counter => null;
    public float LampRange => 7.5f;
    public IReadOnlyList<Vector3> Idle => Array.Empty<Vector3>();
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
        Outside(street, style, door, Window(5.4f));
        Outside(yard, style, null, Window(yard.Width / 2f));
        street.Band(Arch.Flat, DoorAt, 0f, Floor + DoorHeight, DoorWidth, 0.16f, 0.08f, style.Trim);
        street.Slab(door.X0 - 0.1f, 0f, door.X1 + 0.1f, Floor, 0.12f, Paint.Shade(style.Trim, 0.9f));
        mesh.At(Detail.Far, () => street.Rect(door.X0, 0f, door.X1, door.Y1, 0.02f, Paint.Wood));
        mesh.At(Detail.Near, () => TownHouse.Lantern(street, 3.35f, 2.35f));

        TownHouse.Cap(mesh, _outline, Floor, Paint.Cotto, true, true);
        mesh.At(Detail.Near, () => Rooms(mesh));
        Partition(mesh);
        Kitchen(mesh);
    }

    private static Hole Window(float center) => new(center - WindowWidth / 2f, WindowBottom, center + WindowWidth / 2f, WindowTop);

    /// <summary>A wall one can see through, drawn on both sides.</summary>
    internal static void Outside(Facade wall, HouseStyle style, Hole? door, params Hole[] windows)
    {
        var mesh = wall.Mesh;
        var holes = door is { } d ? windows.Append(d).ToArray() : windows;
        Pierced(mesh, wall.Frame, 0f, wall.Width, style.GroundHeight, WallThickness, style.Wall, Paint.White, holes);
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
    private static void Pierced(MapMesh mesh, Frame f, float x0, float x1, float top, float thick, uint front, uint back, params Hole[] holes)
    {
        void Piece(float a, float bottom, float b, float up)
        {
            if (b - a < 0.01f || up - bottom < 0.01f) return;
            mesh.Box(f, a, bottom, -thick, b, up, 0f, front, true);
            mesh.Face(-f.Out, back, f.At(a, bottom, -thick - 0.004f), f.At(b, bottom, -thick - 0.004f), f.At(b, up, -thick - 0.004f), f.At(a, up, -thick - 0.004f));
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
            mesh.Face(Ground(-Outline.OutOf(_inner, side)), Paint.White, true, Surface.Plain, Ground(a), Ground(b), Ground(b, Ceiling), Ground(a, Ceiling));
        }
        TownHouse.Cap(mesh, _inner, Ceiling, Paint.Shade(Paint.White, 0.95f), false, true);
        foreach (var (x, y) in Tiles)
        {
            // Terracotta in squares of a metre.
            if ((x / 2 + y / 2) % 2 == 0) continue;
            float u = TilesFrom + x * TileSize, v = y * TileSize;
            mesh.Face(Vector3.UnitY, Paint.Shade(Paint.Cotto, 0.93f), At(u, v, 0.004f), At(u + TileSize, v, 0.004f), At(u + TileSize, v + TileSize, 0.004f), At(u, v + TileSize, 0.004f));
        }
        for (var v = 1.1f; v < Depth - 0.3f; v += 1.2f)
        {
            if (Math.Abs(v - PartitionAt) < 0.3f) continue;
            var (left, right) = Span(v);
            mesh.Box(Front, left, Ceiling - 0.16f, -v - 0.09f, right, Ceiling, -v + 0.09f, Paint.Beam);
        }
        foreach (var lamp in Lamps)
        {
            var f = Frame.Standing(lamp);
            mesh.Rod(f.At(0f, 0.12f), f.At(0f, Ceiling - Floor - 2.45f), 0.012f, Paint.Iron, 4);
            mesh.Turned(f, Paint.LampGlass, 8, false, Surface.Lamp, new Ring(-0.1f, 0.06f, 0.06f), new Ring(-0.03f, 0.1f, 0.1f), new Ring(0.03f, 0.06f, 0.06f));
            mesh.Turned(f, Paint.GreenShutter, 10, false, new Ring(0f, 0.24f, 0.24f), new Ring(0.13f, 0.05f, 0.05f));
        }
    }

    private void Partition(MapMesh mesh)
    {
        var (left, right) = Span(PartitionAt);
        var middle = (left + right) / 2f;
        Pierced(mesh, Front.Moved(0f, 0f, -PartitionAt), left - 0.1f, right + 0.1f, Ceiling, PartitionThickness, Paint.White, Paint.White, new Hole(middle - ArchWidth / 2f, 0f, middle + ArchWidth / 2f, 2.4f));
        mesh.At(Detail.Near, () =>
        {
            foreach (var side in new[] { middle - ArchWidth / 2f - 0.1f, middle + ArchWidth / 2f }) mesh.Box(Front, side, Floor, -PartitionAt - PartitionThickness - 0.03f, side + 0.1f, 2.4f, -PartitionAt + 0.03f, Paint.Wood);
            mesh.Box(Front, middle - ArchWidth / 2f - 0.1f, 2.4f, -PartitionAt - PartitionThickness - 0.03f, middle + ArchWidth / 2f + 0.1f, 2.52f, -PartitionAt + 0.03f, Paint.Wood);
        });
    }

    /// <summary>Against the wall on the right. For show: the game's own appliances go on the tiles.</summary>
    private void Kitchen(MapMesh mesh)
    {
        var f = RightWall;
        const float x0 = CounterFrom, x1 = CounterTo, top = Floor + 0.88f;
        mesh.Box(f, x0, 0f, 0f, x1, top, CounterDepth - 0.04f, Paint.GreenShutter, true, false);
        mesh.Box(f, x0 - 0.02f, top, 0f, x1 + 0.02f, top + 0.05f, CounterDepth, Paint.Marble, true, false);
        mesh.At(Detail.Near, () =>
        {
            var wall = new Facade(mesh, f, (_inner[2] - _inner[1]).Length());
            for (var x = x0 + 0.03f; x < x1 - 0.3f; x += 0.6f)
            {
                wall.Slab(x + 0.02f, 0.16f, x + 0.55f, top - 0.05f, 0.02f, Paint.Shade(Paint.GreenShutter, 1.1f), from: CounterDepth - 0.04f);
                wall.Slab(x + 0.44f, top - 0.2f, x + 0.49f, top - 0.12f, 0.03f, Paint.Iron, from: CounterDepth - 0.02f);
            }
            // White tiles, the sink and its tap, a shelf with jars.
            wall.Rect(x0, top + 0.05f, x1, top + 0.65f, 0.01f, Paint.Shade(Paint.Marble, 0.92f));
            mesh.Box(f, x0 + 0.35f, top + 0.051f, 0.14f, x0 + 0.95f, top + 0.054f, 0.5f, Paint.DarkStone);
            mesh.Rod(f.At(x0 + 0.65f, top + 0.05f, 0.08f), f.At(x0 + 0.65f, top + 0.33f, 0.08f), 0.018f, Paint.Iron);
            mesh.Rod(f.At(x0 + 0.65f, top + 0.33f, 0.08f), f.At(x0 + 0.65f, top + 0.3f, 0.27f), 0.018f, Paint.Iron);
            wall.Slab(x0 + 0.2f, 1.75f, x1 - 0.2f, 1.79f, 0.24f, Paint.Wood);
            for (var i = 0; i < 6; i++) mesh.Turned(f.Moved(x0 + 0.42f + i * 0.3f, 1.79f, 0.12f), Paint.Signs[i], 7, false, new Ring(0f, 0.06f, 0.06f), new Ring(0.16f, 0.06f, 0.06f), new Ring(0.2f, 0.035f, 0.035f));
        });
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
