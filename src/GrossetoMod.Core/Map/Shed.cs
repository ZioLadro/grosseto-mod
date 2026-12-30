using System.Numerics;
using static GrossetoMod.Core.Map.Shapes;

namespace GrossetoMod.Core.Map;

/// <summary>
/// The places for work: one large room each, larger and dearer than the flat. Their walls are straightened by hand,
/// which also leaves room for the vans in front.
/// </summary>
public sealed class Shed : IEstate
{
    /// <param name="Door">Along the street wall: middle, width and height.</param>
    /// <param name="Windows">Middles, along the street wall.</param>
    /// <param name="Docks">Along the street wall.</param>
    /// <param name="Yard">Depth of the open ground in front, for the vans.</param>
    private sealed record Kind(Deed Deed, long HouseId, Vector2[] Outline, Vector3 Door, bool Rolling, float[] Windows, float[] Docks, float Yard, float Ceiling, int UpperFloors, uint Wall, uint Shutter, float SignAt)
    {
        public bool Hall => UpperFloors == 0;
        /// <summary>Middle of the sign over a business, along the street wall.</summary>
        public float NameAt { get; init; }
        /// <summary>See <see cref="IEstate.Counter"/>.</summary>
        public (int, int, int)? Counter { get; init; }
        /// <summary>Taken by what belongs to the business: wall, from and to along it, depth.</summary>
        public (int Wall, float From, float To, float Deep)[] Taken { get; init; } = Array.Empty<(int, float, float, float)>();
    }

    private static readonly Kind[] Kinds =
    {
        new(new("grossetomod_workshop", "Laboratorio Strada Corsini", "6f1b1a52-7c1e-4d0b-9a35-47524f534701", 3, Array.Empty<(string, string)>()),
            485420656, new Vector2[] { new(104.3f, 42.4f), new(118.2f, 46.5f), new(121.6f, 49.5f), new(119f, 53.6f), new(102.3f, 48.7f) },
            new(2f, 1.1f, 2.2f), false, new[] { 5.6f, 8.6f, 11.6f }, Array.Empty<float>(), 0f, 3.2f, 1, Paint.Peach, Paint.BrownShutter, 3.35f),
        new(new("grossetomod_garage", "Officina Via Colombo", "6f1b1a52-7c1e-4d0b-9a35-47524f534702", 6, new[] { ("6f1b1a52-7c1e-4d0b-9a35-47524f534711", "6f1b1a52-7c1e-4d0b-9a35-47524f534721") }),
            6657987, new Vector2[] { new(116.8f, 5.2f), new(104f, 6.2f), new(101.2f, -10f), new(103f, -11.7f), new(118.9f, 2.2f) },
            new(10.2f, 2.8f, 2.9f), true, new[] { 2.4f, 6.2f }, new[] { 6.2f }, 6.4f, 3.8f, 1, Paint.Ochre, Paint.GreenShutter, 8.25f),
        new(new("grossetomod_warehouse", "Capannone Via Mazzini", "6f1b1a52-7c1e-4d0b-9a35-47524f534703", 12, new[] { ("6f1b1a52-7c1e-4d0b-9a35-47524f534712", "6f1b1a52-7c1e-4d0b-9a35-47524f534722"), ("6f1b1a52-7c1e-4d0b-9a35-47524f534713", "6f1b1a52-7c1e-4d0b-9a35-47524f534723") }),
            448654782, new Vector2[] { new(-95f, 103.3f), new(-95f, 129.4f), new(-108.5f, 129.4f), new(-108.5f, 103.3f) },
            new(13.05f, 4f, 3.6f), true, new[] { 2.5f, 5.8f, 9.1f, 17f, 20.3f, 23.6f }, new[] { 5.4f, 20.7f }, 6.4f, 5.4f, 0, Paint.Brick, 0, 10.4f),
        new(new("grossetomod_laundry", "Lavanderia Strada Vinzaglio", "6f1b1a52-7c1e-4d0b-9a35-47524f534704", 0, Array.Empty<(string, string)>(), Trade.Laundry),
            485442668, new Vector2[] { new(7.4f, 91.5f), new(8.3f, 97.4f), new(-0.7f, 96.4f), new(-0.4f, 90.4f) },
            new(1.1f, 1.1f, 2.2f), false, new[] { 4.1f }, Array.Empty<float>(), 0f, 3.2f, 2, Paint.PaleYellow, Paint.GreenShutter, 2.25f)
            { NameAt = 4.1f, Counter = (8, 14, 180), Taken = new[] { (1, 1.6f, 6.1f, 0.75f) } },
        new(new("grossetomod_bar", "Bar Via Mazzini", "6f1b1a52-7c1e-4d0b-9a35-47524f534705", 0, Array.Empty<(string, string)>(), Trade.Bar),
            485237092, new Vector2[] { new(-52.4f, 1.4f), new(-61f, 9f), new(-64.5f, 4.4f), new(-57.3f, -3.5f) },
            new(1.6f, 1.1f, 2.2f), false, new[] { 5.2f, 8.7f }, Array.Empty<float>(), 0f, 3.2f, 2, Paint.Rose, Paint.BrownShutter, 3f)
            { NameAt = 6.95f, Counter = (19, 10, 180), Taken = new[] { (2, 3.2f, 8.6f, 0.4f), (2, 3.2f, 8.6f, 2f) } },
        new(new("grossetomod_carwash", "Autolavaggio Strada Colombo", "6f1b1a52-7c1e-4d0b-9a35-47524f534706", 0, Array.Empty<(string, string)>(), Trade.CarWash),
            485420654, new Vector2[] { new(99.7f, 56.8f), new(102.4f, 48.8f), new(117.2f, 53.1f), new(112.5f, 60.7f) },
            new(2.3f, 3f, 2.9f), true, new[] { 6.4f }, Array.Empty<float>(), 0f, 3.8f, 1, Paint.Ochre, Paint.GreenShutter, 4.75f)
            { NameAt = 6.35f, Counter = (14, 27, 180), Taken = new[] { (3, 3.6f, 10.4f, 1f) } },
    };

    /// <summary>Stood where the vans turn.</summary>
    private const long InTheYard = 485441803;

    private const float FrontWall = 0.35f, OtherWalls = 0.25f;
    /// <summary>Along the street wall nothing is built: people wait there and the door opens.</summary>
    private const float Hallway = 1.15f;
    private const float Clear = 0.05f;

    private readonly Kind _kind;
    private readonly IReadOnlyList<Vector2> _outline, _inner;
    private readonly Vector2 _corner, _along, _inwards;
    private readonly float _firstColumn;

    private Shed(Kind kind)
    {
        _kind = kind;
        _outline = kind.Outline;
        _inner = Outline.Moved(_outline, i => i == 0 ? -FrontWall : -OtherWalls) ?? throw new InvalidOperationException($"no room inside {kind.Deed.Code}");
        _corner = _outline[0];
        _along = Vector2.Normalize(_outline[1] - _outline[0]);
        _inwards = -Outline.OutOf(_outline, 0);
        Front = new Frame(Ground(_corner), Ground(_along), Vector3.UnitY, Ground(-_inwards));
        Depth = _inner.Max(p => Vector2.Dot(p - _corner, _inwards));
        (Left, Right) = (_inner.Min(p => Vector2.Dot(p - _corner, _along)), _inner.Max(p => Vector2.Dot(p - _corner, _along)));
        _firstColumn = MathF.Ceiling((Left + Clear) / Flat.TileSize) * Flat.TileSize;
        Tiles = FindTiles();
        Idle = FindIdle();
    }

    public static IEnumerable<IEstate> All(MapLayout layout) => Kinds.Select(k => new Shed(k));

    public static bool Owns(long id) => Kinds.Any(k => k.HouseId == id);

    /// <summary>Puts the straightened walls into the plan of the town.</summary>
    public static void Settle(MapLayout layout)
    {
        layout.Buildings.RemoveAll(b => b.Id == InTheYard);
        for (var i = 0; i < layout.Buildings.Count; i++)
            if (Kinds.FirstOrDefault(k => k.HouseId == layout.Buildings[i].Id) is { } kind)
                layout.Buildings[i] = layout.Buildings[i] with { Outline = kind.Outline.ToList() };
    }

    public Deed Deed => _kind.Deed;
    public Frame Front { get; }
    public float Left { get; }
    public float Right { get; }
    public float Depth { get; }
    public float Height => _kind.Ceiling;
    public IReadOnlyList<(int X, int Y)> Tiles { get; }
    public IReadOnlyList<Vector3> Idle { get; }
    public Vector3 Door => _kind.Door;
    public bool Rolling => _kind.Rolling;
    public Vector3 Doorstep => Front.At(Door.X, 0.1f, 1.5f);
    public Vector3 Inside => At(Door.X, 2f, 0.1f);
    public Vector3 Middle => At((Left + Right) / 2f, Depth / 2f);
    public (int X, int Y, int Degrees)? Counter => _kind.Counter;
    public Vector3 Sign => Front.At(_kind.SignAt, 1.55f, 0.08f);
    public float LampRange => _kind.Hall ? 12f : 9f;
    public IReadOnlyList<Vector3> Docks => _kind.Docks.Select(x => Front.At(x, 0.03f, 1.3f)).ToList();

    public IEnumerable<Vector3> Lamps
    {
        get
        {
            var (step, high) = (_kind.Hall ? 6.5f : 4.5f, _kind.Ceiling - 0.7f);
            int across = Math.Max(1, (int)MathF.Round((Right - Left) / step)), deep = Math.Max(1, (int)MathF.Round(Depth / step));
            for (var i = 0; i < across; i++)
            for (var k = 0; k < deep; k++)
            {
                var (x, z) = (Left + (Right - Left) * (i + 0.5f) / across, Depth * (k + 0.5f) / deep);
                if (Outline.Contains(_inner, Plan(x, z))) yield return At(x, z, high);
            }
        }
    }

    public Vector3 Tile(int x, int y) => At(_firstColumn + (x + 0.5f) * Flat.TileSize, (y + 0.5f) * Flat.TileSize);

    /// <summary>Whether the vans need this spot.</summary>
    public bool Claims(Vector2 p, float room = 0f)
    {
        var from = p - _corner;
        float x = Vector2.Dot(from, _along), z = -Vector2.Dot(from, _inwards);
        if (z < -0.5f) return false;
        return _kind.Docks.Any(d => Math.Abs(x - d) < 1.6f + room && z < _kind.Yard + room) || Math.Abs(x - Door.X) < Door.Y / 2f + 0.3f + room && z < Math.Max(2.6f, _kind.Yard) + room;
    }

    /// <summary>Whether a tree here would grow through the walls into the room.</summary>
    public bool Touches(Vector2 p, float room) => Outline.Contains(_outline, p) || Enumerable.Range(0, _outline.Count).Any(i => Streets.Distance(p, new[] { _outline[i], _outline[(i + 1) % _outline.Count] }) < room);

    private Vector2 Plan(float along, float depth) => _corner + _along * along + _inwards * depth;

    private Vector3 At(float along, float depth, float height = 0f) => Front.At(along, Flat.Floor + height, -depth);

    private List<(int, int)> FindTiles()
    {
        var tiles = new List<(int, int)>();
        // A finger's breadth from the walls, or furniture would sink into them.
        var room = Outline.Moved(_inner, _ => -Clear) ?? _inner;
        for (var x = 0; x < 80; x++)
        for (var y = 0; y < 80; y++)
        {
            float u = _firstColumn + x * Flat.TileSize, v = y * Flat.TileSize;
            if (v < Hallway) continue;
            if (new[] { (u, v), (u + Flat.TileSize, v), (u + Flat.TileSize, v + Flat.TileSize), (u, v + Flat.TileSize) }.All(c => Outline.Contains(room, Plan(c.Item1, c.Item2))) && !Used(Plan(u + Flat.TileSize / 2f, v + Flat.TileSize / 2f))) tiles.Add((x, y));
        }
        return tiles;
    }

    /// <summary>Whether a square around this point would reach into what belongs to the business.</summary>
    private bool Used(Vector2 middle)
    {
        const float room = 0.38f;
        return _kind.Taken.Any(t =>
        {
            var wall = Wall(t.Wall);
            var from = Ground(middle) - wall.Origin;
            float x = Vector3.Dot(from, wall.Right), z = Vector3.Dot(from, wall.Out);
            return x > t.From - room && x < t.To + room && z < t.Deep + room;
        });
    }

    /// <summary>A wall seen from the room: x along it, z into the room.</summary>
    private Frame Wall(int i)
    {
        Vector2 a = _inner[i], b = _inner[(i + 1) % _inner.Count];
        return new Frame(Ground(a, Flat.Floor), Ground(Vector2.Normalize(b - a)), Vector3.UnitY, Ground(-Outline.OutOf(_inner, i)));
    }

    private List<Vector3> FindIdle()
    {
        const float apart = 0.8f, depth = 0.85f;
        var spots = new List<Vector3>();
        for (var x = Left + 0.5f; x < Right - 0.4f && spots.Count < Deed.Staff; x += apart)
            if (Math.Abs(x - Door.X) > Door.Y / 2f + 0.35f && new[] { -0.4f, 0.4f }.All(d => Outline.Contains(_inner, Plan(x + d, depth)))) spots.Add(At(x, depth));
        return spots;
    }

    public void Build(MapMesh mesh, Func<Vector2, Side> looksOnto)
    {
        var ground = _kind.Ceiling + 0.35f;
        var style = new HouseStyle
        {
            Wall = _kind.Wall, Base = _kind.Hall ? null : Paint.WarmStone, Trim = Paint.Stone, Shutter = _kind.Shutter, UpperFloors = _kind.UpperFloors, GroundHeight = ground, FloorHeight = 2.7f, Shops = false, Lamp = false,
        };
        var doors = mesh.Doors.Count;
        TownHouse.Build(mesh, _outline, style, _kind.HouseId, looksOnto, i => i == 0 || _kind.Hall);
        // Whoever knocks at the back would knock at the player's.
        mesh.Doors.RemoveRange(doors, mesh.Doors.Count - doors);

        var street = Facade.Over(mesh, _outline, 0);
        var door = new Flat.Hole(Door.X - Door.Y / 2f, 0f, Door.X + Door.Y / 2f, Flat.Floor + Door.Z);
        var shop = Deed.Trade != Trade.None;
        Flat.Outside(street, style with { Wall = style.Base ?? style.Wall, Shutter = shop ? 0 : style.Shutter }, door, _kind.Windows.Select(x => shop ? new Flat.Hole(x - 1.05f, 0.75f, x + 1.05f, 2.5f) : _kind.Hall ? new Flat.Hole(x - 1f, 3.9f, x + 1f, 4.9f) : new Flat.Hole(x - 0.8f, 1.15f, x + 0.8f, 2.5f)).ToArray());
        street.Band(Arch.Flat, Door.X, 0f, Flat.Floor + Door.Z, Door.Y, 0.18f, 0.08f, Rolling ? Paint.Iron : style.Trim);
        street.Slab(door.X0 - 0.1f, 0f, door.X1 + 0.1f, Flat.Floor, 0.12f, Paint.Shade(style.Trim, 0.9f));
        mesh.At(Detail.Far, () => street.Rect(door.X0, 0f, door.X1, door.Y1, 0.02f, Rolling ? Paint.DarkStone : Paint.Wood));
        mesh.Light(Front.At(Door.X, door.Y1 + 0.45f, 0.8f));
        mesh.At(Detail.Near, () => TownHouse.Lantern(street, Door.X, door.Y1 + 0.35f));
        if (_kind.Hall) Industrial(mesh);
        if (shop) Name(street, ground);

        TownHouse.Cap(mesh, _outline, Flat.Floor, Paint.Platform, true, true);
        mesh.At(Detail.Near, () => Room(mesh));
        Equip(mesh);
        if (_kind.Docks.Length > 0) Yard(mesh);
    }

    /// <summary>The lit sign, right under the cornice.</summary>
    private void Name(Facade street, float ground)
    {
        const float half = 1.6f, high = half * 2f / Ads.SignShape;
        var (x, y) = (_kind.NameAt, ground - 0.13f - high);
        street.Slab(x - half - 0.05f, y - 0.05f, x + half + 0.05f, y + high + 0.05f, 0.13f, Paint.Iron);
        street.Print(Ads.SignOf(Deed.Trade), x - half, y, x + half, y + high, 0.137f, true);
        street.Mesh.Light(street.Frame.At(x, y, 0.9f));
    }

    /// <summary>What makes it a laundry, a bar or a car wash. For show: the customers are only on paper.</summary>
    private void Equip(MapMesh mesh)
    {
        switch (Deed.Trade)
        {
            case Trade.Laundry: Machines(mesh); break;
            case Trade.Bar: BarCounter(mesh); break;
            case Trade.CarWash: Brushes(mesh); break;
        }
    }

    /// <summary>A row of washing machines with the dryers on top.</summary>
    private void Machines(MapMesh mesh)
    {
        var (side, from, to, deep) = _kind.Taken[0];
        var f = Wall(side);
        var width = (to - from) / 6f;
        mesh.Box(f, from, 0f, 0f, to, 1.9f, deep - 0.05f, Paint.White, true, false);
        mesh.At(Detail.Near, () =>
        {
            for (var i = 0; i < 6; i++)
            {
                var x = from + i * width;
                if (i > 0) mesh.Box(f, x - 0.012f, 0f, deep - 0.05f, x + 0.012f, 1.9f, deep - 0.04f, Paint.Iron);
                foreach (var (y, color) in new[] { (0f, 0x4F7FA3u), (0.95f, 0xB9BEC2u) })
                {
                    mesh.Box(f, x + 0.04f, y + 0.76f, deep - 0.05f, x + width - 0.04f, y + 0.9f, deep - 0.03f, color);
                    Porthole(mesh, f.Moved(x + width / 2f, y + 0.42f, deep - 0.05f), 0.25f);
                }
            }
            mesh.Box(f, from, 0.94f, deep - 0.05f, to, 0.96f, deep - 0.035f, Paint.Iron);
        });
    }

    private static void Porthole(MapMesh mesh, Frame f, float radius)
    {
        const int sides = 14;
        Vector3 At(int i, float r, float z) => f.At(MathF.Cos(i * MathF.Tau / sides) * r, MathF.Sin(i * MathF.Tau / sides) * r, z);
        for (var i = 0; i < sides; i++)
        {
            mesh.Face(f.Out, 0x8F959A, At(i, radius * 0.72f, 0.03f), At(i + 1, radius * 0.72f, 0.03f), At(i + 1, radius, 0.03f), At(i, radius, 0.03f));
            mesh.Face(f.Out, Paint.Glass, false, Surface.Window, f.At(0f, 0f, 0.018f), At(i, radius * 0.72f, 0.018f), At(i + 1, radius * 0.72f, 0.018f));
        }
    }

    /// <summary>Shelves with bottles on the wall, and the counter in front of them with the coffee machine.</summary>
    private void BarCounter(MapMesh mesh)
    {
        var (side, from, to, deep) = _kind.Taken[0];
        var f = Wall(side);
        const float front = 1.95f, back = 1.35f, top = 1.05f;
        mesh.Box(f, from, 0f, 0f, to, 0.9f, deep, Paint.DarkWood, true, false);
        mesh.Box(f, from, 0f, back, to, top, front - 0.06f, Paint.Wood, true);
        mesh.Box(f, from - 0.04f, top, back - 0.02f, to + 0.04f, top + 0.05f, front, Paint.Marble, true);
        mesh.At(Detail.Near, () =>
        {
            for (var x = from + 0.1f; x < to - 0.5f; x += 0.75f) mesh.Box(f, x, 0.14f, front - 0.06f, x + 0.65f, top - 0.1f, front - 0.04f, Paint.Shade(Paint.Wood, 1.2f));
            // A mirror between the shelves.
            mesh.Box(f, from + 0.1f, 1.05f, 0f, to - 0.1f, 2.35f, 0.02f, Paint.DarkWood);
            var n = 0;
            foreach (var y in new[] { 1.3f, 1.8f })
            {
                mesh.Box(f, from + 0.1f, y - 0.03f, 0.02f, to - 0.1f, y, 0.28f, Paint.Wood);
                for (var x = from + 0.3f; x < to - 0.2f; x += 0.23f, n++)
                {
                    if (n % 7 == 5) continue;
                    var (color, high) = (Paint.Signs[n * 5 % Paint.Signs.Length], 0.24f + n * 3 % 4 * 0.025f);
                    mesh.Turned(f.Moved(x, y, 0.15f), color, 6, false, new Ring(0f, 0.042f, 0.042f), new Ring(high * 0.65f, 0.042f, 0.042f), new Ring(high * 0.78f, 0.016f, 0.016f), new Ring(high, 0.016f, 0.016f));
                }
            }
            // The coffee machine, its handles and a pile of cups; then the glass case for the pastries.
            var m = f.Moved(from + 1.1f, top + 0.05f, back + 0.08f);
            mesh.Box(m, 0f, 0.12f, 0f, 0.95f, 0.5f, 0.42f, 0xA83A32);
            mesh.Box(m, 0f, 0f, 0f, 0.95f, 0.05f, 0.42f, Paint.Iron);
            mesh.Box(m, 0.02f, 0.05f, 0.3f, 0.93f, 0.12f, 0.42f, 0xB9BEC2);
            foreach (var x in new[] { 0.25f, 0.68f }) mesh.Rod(m.At(x, 0.13f, 0f), m.At(x, 0.1f, -0.14f), 0.02f, Paint.DarkWood);
            for (var i = 0; i < 5; i++) mesh.Turned(m.Moved(0.14f + i * 0.17f, 0.5f, 0.2f), Paint.White, 8, false, new Ring(0f, 0.03f, 0.03f), new Ring(0.07f, 0.045f, 0.045f));
            var c = f.Moved(to - 1.7f, top + 0.05f, back + 0.1f);
            mesh.Box(c, 0f, 0f, 0f, 1.3f, 0.05f, 0.4f, Paint.Iron);
            mesh.Box(c, 0f, 0.36f, 0f, 1.3f, 0.39f, 0.4f, Paint.Iron);
            foreach (var x in new[] { 0f, 1.28f }) foreach (var z in new[] { 0f, 0.38f }) mesh.Box(c, x, 0.05f, z, x + 0.02f, 0.36f, z + 0.02f, Paint.Iron);
            for (var i = 0; i < 7; i++) mesh.Turned(c.Moved(0.14f + i * 0.17f, 0.05f, 0.2f), i % 3 == 0 ? 0x8A5A2Bu : 0xC98A3Bu, 7, false, new Ring(0f, 0.06f, 0.09f), new Ring(0.05f, 0.06f, 0.09f), new Ring(0.08f, 0.02f, 0.04f));
        });
    }

    /// <summary>Two tall brushes on a rail, the tanks of soap between them and the hose.</summary>
    private void Brushes(MapMesh mesh)
    {
        var (side, from, to, _) = _kind.Taken[0];
        var f = Wall(side);
        foreach (var x in new[] { from + 0.5f, to - 0.5f }) mesh.Turned(f.Moved(x, 0.1f, 0.5f), 0x2E5E8C, 14, true, new Ring(0f, 0.42f, 0.42f), new Ring(2.3f, 0.42f, 0.42f));
        for (var i = 0; i < 3; i++) mesh.Turned(f.Moved(from + 2.2f + i * 1.2f, 0f, 0.5f), Paint.Signs[new[] { 1, 3, 2 }[i]], 12, true, new Ring(0f, 0.36f, 0.36f), new Ring(1.05f, 0.36f, 0.36f), new Ring(1.12f, 0.1f, 0.1f));
        mesh.At(Detail.Near, () =>
        {
            mesh.Box(f, from, 2.62f, 0.42f, to, 2.74f, 0.58f, Paint.Iron);
            foreach (var x in new[] { from + 0.5f, to - 0.5f })
            {
                mesh.Rod(f.At(x, 2.4f, 0.5f), f.At(x, 2.64f, 0.5f), 0.05f, Paint.Iron, 6);
                for (var y = 0.35f; y < 2.3f; y += 0.4f) mesh.Turned(f.Moved(x, y, 0.5f), y % 0.8f < 0.4f ? 0xF3F0EAu : 0xA83A32u, 14, false, new Ring(0f, 0.44f, 0.44f), new Ring(0.14f, 0.44f, 0.44f));
            }
            for (var i = 0; i < 3; i++) mesh.Rod(f.At(from + 2.2f + i * 1.2f, 1.1f, 0.5f), f.At(from + 2.2f + i * 1.2f, 2.64f, 0.5f), 0.025f, Paint.Iron);
        });
    }

    /// <summary>The other walls of the warehouse: pillars, a plinth and a row of high windows.</summary>
    private void Industrial(MapMesh mesh)
    {
        var top = _kind.Ceiling + 0.35f;
        TownHouse.Shell(mesh, _outline, 0f, top, _kind.Wall, true, i => i == 0);
        for (var i = 0; i < _outline.Count; i++)
        {
            var wall = Facade.Over(mesh, _outline, i);
            var bays = Math.Max(1, (int)MathF.Round(wall.Width / 3.4f));
            // On the street the windows come first: a pillar stands halfway between two of them.
            var pillars = i > 0 ? Enumerable.Range(0, bays + 1).Select(k => wall.Width * k / bays)
                : _kind.Windows.Zip(_kind.Windows.Skip(1), (a, b) => (a + b) / 2f).Prepend(0f).Append(wall.Width);
            foreach (var at in pillars)
            {
                var x = Math.Clamp(at, 0.2f, wall.Width - 0.2f);
                if (i == 0 && Math.Abs(x - Door.X) < Door.Y / 2f + 0.5f) continue;
                wall.Slab(x - 0.2f, 0f, x + 0.2f, top, 0.12f, Paint.Shade(_kind.Wall, 0.88f));
            }
            if (i == 0) continue;
            wall.Slab(0f, 0f, wall.Width, 0.5f, 0.06f, Paint.Shade(Paint.Stone, 0.9f));
            for (var k = 0; k < bays; k++)
            {
                var x = wall.Width * (k + 0.5f) / bays;
                wall.Slab(x - 1.08f, 3.82f, x + 1.08f, 4.98f, 0.04f, Paint.Stone);
                wall.Rect(x - 1f, 3.9f, x + 1f, 4.9f, 0.05f, Paint.Glass, Surface.Window);
            }
        }
    }

    private void Room(MapMesh mesh)
    {
        var walls = _kind.Hall ? Paint.Shade(Paint.White, 0.9f) : Paint.White;
        for (var i = 1; i < _inner.Count; i++)
        {
            Vector2 a = _inner[i], b = _inner[(i + 1) % _inner.Count];
            var into = Ground(-Outline.OutOf(_inner, i));
            mesh.Face(into, walls, true, Surface.Plain, Ground(a), Ground(b), Ground(b, Height), Ground(a, Height));
            // The lower part is painted, against dirt.
            Vector2 near = -Outline.OutOf(_inner, i) * 0.006f;
            mesh.Face(into, Paint.Shade(_kind.Hall ? Paint.DarkStone : Paint.GreenShutter, 1.15f), Ground(a + near, Flat.Floor), Ground(b + near, Flat.Floor), Ground(b + near, 1.2f), Ground(a + near, 1.2f));
        }
        TownHouse.Cap(mesh, _inner, Height, Paint.Shade(Paint.White, 0.9f), false, true);
        // Beams from wall to wall, and the joints of the concrete under them.
        for (var x = Left + 2f; x < Right - 0.5f; x += _kind.Hall ? 3.4f : 2.4f)
        {
            if (Reach(x) is not { } depth) continue;
            mesh.Box(Front, x - 0.1f, Height - (_kind.Hall ? 0.35f : 0.2f), -depth, x + 0.1f, Height, -FrontWall, _kind.Hall ? Paint.Iron : Paint.Beam);
            mesh.Face(Vector3.UnitY, Paint.Shade(Paint.Platform, 0.85f), At(x - 0.02f, FrontWall, 0.004f), At(x + 0.02f, FrontWall, 0.004f), At(x + 0.02f, depth, 0.004f), At(x - 0.02f, depth, 0.004f));
        }
        foreach (var lamp in Lamps)
        {
            var f = Frame.Standing(lamp);
            mesh.Rod(f.At(0f, 0.1f), f.At(0f, 0.7f), 0.012f, Paint.Iron, 4);
            mesh.Turned(f, Paint.LampGlass, 8, false, Surface.Lamp, new Ring(-0.1f, 0.08f, 0.08f), new Ring(-0.03f, 0.13f, 0.13f), new Ring(0.03f, 0.08f, 0.08f));
            mesh.Turned(f, Paint.Iron, 10, false, new Ring(0f, 0.32f, 0.32f), new Ring(0.16f, 0.06f, 0.06f));
        }
    }

    /// <summary>How far the room goes at a place along the street wall.</summary>
    private float? Reach(float x)
    {
        var deepest = Enumerable.Range(1, 200).Select(i => i * 0.1f).Where(d => Outline.Contains(_inner, Plan(x, d))).DefaultIfEmpty(0f).Max();
        return deepest > 1f ? deepest : null;
    }

    /// <summary>Tarmac where the vans stand. The game paints the places itself.</summary>
    private void Yard(MapMesh mesh)
    {
        const float over = 0.022f;
        var from = Math.Min(_kind.Docks.Min() - 1.8f, Door.X - Door.Y / 2f - 0.4f);
        var to = Math.Max(_kind.Docks.Max() + 1.8f, Door.X + Door.Y / 2f + 0.4f);
        mesh.Face(Vector3.UnitY, Paint.Asphalt, Front.At(from, over, 0f), Front.At(to, over, 0f), Front.At(to, over, _kind.Yard), Front.At(from, over, _kind.Yard));
    }
}
