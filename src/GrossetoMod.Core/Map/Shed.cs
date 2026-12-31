using System.Numerics;
using GrossetoMod.Core.Homes;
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
        /// <summary>See <see cref="IEstate.Samples"/>: along the street wall.</summary>
        public float? SamplesAt { get; init; }
        /// <summary>Along the street wall: see <see cref="IEstate.Tap"/>, <see cref="IEstate.Switches"/> and <see cref="IEstate.Dumpster"/>.</summary>
        public float? TapAt { get; init; }
        public float? SwitchAt { get; init; }
        public float? IntercomAt { get; init; }
        public float? DumpsterAt { get; init; }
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
            new(2f, 1.1f, 2.2f), false, new[] { 5.6f, 8.6f, 11.6f }, Array.Empty<float>(), 0f, 2.9f, 1, Paint.Peach, Paint.BrownShutter, 3.35f) { SamplesAt = 10.1f, TapAt = 7.1f, SwitchAt = 2.86f, IntercomAt = 3.1f, DumpsterAt = 13f },
        new(new("grossetomod_garage", "Officina Via Colombo", "6f1b1a52-7c1e-4d0b-9a35-47524f534702", 6, new[] { ("6f1b1a52-7c1e-4d0b-9a35-47524f534711", "6f1b1a52-7c1e-4d0b-9a35-47524f534721") }),
            6657987, new Vector2[] { new(116.8f, 5.2f), new(104f, 6.2f), new(101.2f, -10f), new(103f, -11.7f), new(118.9f, 2.2f) },
            new(10.2f, 2.8f, 2.9f), true, new[] { 2.4f, 6.2f }, new[] { 6.2f }, 6.4f, 3.8f, 1, Paint.Ochre, Paint.GreenShutter, 8.25f) { SamplesAt = 7.74f, TapAt = 4.3f, SwitchAt = 8.42f, IntercomAt = 8.17f, DumpsterAt = 1.7f },
        new(new("grossetomod_warehouse", "Capannone Via Mazzini", "6f1b1a52-7c1e-4d0b-9a35-47524f534703", 12, new[] { ("6f1b1a52-7c1e-4d0b-9a35-47524f534712", "6f1b1a52-7c1e-4d0b-9a35-47524f534722"), ("6f1b1a52-7c1e-4d0b-9a35-47524f534713", "6f1b1a52-7c1e-4d0b-9a35-47524f534723") }),
            448654782, new Vector2[] { new(-95f, 103.3f), new(-95f, 129.4f), new(-108.5f, 129.4f), new(-108.5f, 103.3f) },
            new(13.05f, 4f, 3.6f), true, new[] { 2.5f, 5.8f, 9.1f, 17f, 20.3f, 23.6f }, new[] { 5.4f, 20.7f }, 6.4f, 5.4f, 0, Paint.Brick, 0, 10.4f) { SamplesAt = 10.4f, TapAt = 23.7f, SwitchAt = 9.9f, IntercomAt = 10.79f, DumpsterAt = 8.6f },
        new(new("grossetomod_laundry", "Lavanderia Strada Vinzaglio", "6f1b1a52-7c1e-4d0b-9a35-47524f534704", 0, Array.Empty<(string, string)>(), Trade.Laundry),
            485442668, new Vector2[] { new(7.4f, 91.5f), new(8.3f, 97.4f), new(-0.7f, 96.4f), new(-0.4f, 90.4f) },
            new(1.1f, 1.1f, 2.2f), false, new[] { 4.1f }, Array.Empty<float>(), 0f, 2.9f, 2, Paint.PaleYellow, Paint.GreenShutter, 2.25f)
            { NameAt = 4.1f, Counter = (8, 14, 180), Taken = new[] { (1, 1.6f, 6.1f, 0.75f) } },
        new(new("grossetomod_bar", "Bar Via Mazzini", "6f1b1a52-7c1e-4d0b-9a35-47524f534705", 0, Array.Empty<(string, string)>(), Trade.Bar),
            485237092, new Vector2[] { new(-52.4f, 1.4f), new(-61f, 9f), new(-64.5f, 4.4f), new(-57.3f, -3.5f) },
            new(1.6f, 1.1f, 2.2f), false, new[] { 5.2f, 8.7f }, Array.Empty<float>(), 0f, 2.9f, 2, Paint.Rose, Paint.BrownShutter, 3f)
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
    public Frame? Samples => _kind.SamplesAt is { } x ? Street.Moved(x, 1.45f) : null;
    public Frame View(string room) => new(At(_kind.SamplesAt ?? Door.X, FrontWall + 0.4f, 1.9f), Front.Right, Vector3.UnitY, -Front.Out);
    /// <summary>Its only room, for those that can be changed.</summary>
    private Room? Renewed => Rooms.Of(Deed.Code).FirstOrDefault();
    private int Mark(bool floor = false, bool dado = false) => Renewed is { } room ? Rooms.Mark(room.Key, floor, dado) : 0;
    public Frame? Tap => _kind.TapAt is { } x ? Street.Moved(x, 0f) : null;
    public bool TapInBench => false;
    public IReadOnlyList<(Frame, IReadOnlyList<int>)> Switches => _kind.SwitchAt is { } x ? new (Frame, IReadOnlyList<int>)[] { (Street.Moved(x, 1.2f), Enumerable.Range(0, Lamps.Count()).ToList()) } : Array.Empty<(Frame, IReadOnlyList<int>)>();
    public Frame? Intercom => _kind.IntercomAt is { } x ? Street.Moved(x, 1.2f) : null;
    public Frame? Dumpster => _kind.DumpsterAt is { } x ? Front.Moved(x, 0f) : null;
    public Vector3 Doorstep => Front.At(Door.X, 0.1f, 1.5f);
    public Vector3 Inside => At(Door.X, 2f, 0.1f);
    public Vector3 Middle => At((Left + Right) / 2f, Depth / 2f);
    public (int X, int Y, int Degrees)? Counter => _kind.Counter;
    public Vector3 Sign => Front.At(_kind.SignAt, 1.55f, 0.08f);
    public bool White => true;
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
        Flat.Outside(street, style with { Wall = style.Base ?? style.Wall, Shutter = shop ? 0 : style.Shutter }, door, InnerWall, Mark(), Windows.ToArray());
        Flat.Corners(street, _inner[0], _inner[1], ground, InnerWall, Mark());
        street.Band(Arch.Flat, Door.X, 0f, Flat.Floor + Door.Z, Door.Y, 0.18f, 0.08f, Rolling ? Paint.Iron : style.Trim);
        street.Slab(door.X0 - 0.1f, 0f, door.X1 + 0.1f, Flat.Floor, 0.12f, Paint.Shade(style.Trim, 0.9f));
        mesh.At(Detail.Far, () => street.Rect(door.X0, 0f, door.X1, door.Y1, 0.02f, Rolling ? Paint.DarkStone : Paint.Wood));
        mesh.Light(Front.At(Door.X, door.Y1 + 0.45f, 0.8f));
        mesh.At(Detail.Near, () => TownHouse.Lantern(street, Door.X, door.Y1 + 0.35f));
        if (_kind.Hall) Industrial(mesh);
        if (shop) Name(street, ground);

        mesh.Along = Front.Right;
        mesh.Marked(Mark(floor: true), () => TownHouse.Cap(mesh, _outline, Flat.Floor, Deed.Trade is Trade.Laundry or Trade.Bar ? Paint.FloorSquares : Paint.WorkFloor, true, true));
        mesh.Along = default;
        Estates.CloseCeiling(mesh, _outline, Height);
        mesh.At(Detail.Near, () => Room(mesh));
        Equip(mesh);
        Furnish(mesh);
        if (Samples is { } samples) Estates.DrawSamples(mesh, samples);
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

    private uint InnerWall => Deed.Trade == Trade.Bar ? Paint.RoomWall : Paint.WorkWall;

    /// <summary>The street wall seen from the room: x along the street, z inwards.</summary>
    private Frame Street => new(Front.At(0f, Flat.Floor, -FrontWall - 0.006f), Front.Right, Vector3.UnitY, -Front.Out);

    /// <summary>What stands along the street wall, where the player cannot build, and what hangs from the walls. People wait there too: they keep their room.</summary>
    private void Furnish(MapMesh mesh)
    {
        var f = Street;
        void Stand(Model model, float x, float turn = 0f) => mesh.Put(f, x, 0f, model.Space.Z / 2f + 0.03f, model, turn, true);
        void Hang(Model model, float x, float y) => mesh.Put(f, x, y, model.Space.Z / 2f, model, hung: true);
        switch (Deed.Code)
        {
            case "grossetomod_workshop":
                Hang(Models.PigeonHoles, 4.02f, 0.95f);
                Stand(Models.Drum, 5.3f);
                Stand(Models.WoodCrate, 6.1f, 4f);
                mesh.Put(f, 6.1f, Models.WoodCrate.Space.Y, 0.35f, Models.Parcel, 12f);
                Hang(Models.WallClock, 7.1f, 2f);
                break;
            case "grossetomod_garage":
                Hang(Models.WallClock, 4.3f, 2.2f);
                Stand(Models.Wheel.Times(0.72f), 5.5f);
                Stand(Models.Wheel.Times(0.72f), 6.35f);
                Stand(Models.Drum, 7.2f);
                mesh.Put(f, 7.2f, Models.Drum.Space.Y, 0.33f, Models.MotorOil, 15f);
                break;
            case "grossetomod_warehouse":
                Stand(Models.ShopRack, 16.7f);
                Fill(mesh, f, 16.7f, 0.26f, Models.Parcel, Models.MotorOil, Models.Gasoline, Models.Parcel, Models.Soil, Models.Cleaner, Models.Parcel);
                for (var i = 0; i < 2; i++) Stand(Models.WoodCrate, 18.6f + i * 0.8f, i * 5f);
                mesh.Put(f, 18.95f, Models.WoodCrate.Space.Y, 0.38f, Models.WoodCrate, -7f, true);
                for (var i = 0; i < 3; i++) Stand(Models.Drum, 21.2f + i * 0.68f);
                Hang(Models.WallClock, 10.4f, 2.6f);
                Hang(Models.PigeonHoles, 5.4f, 1.6f);
                break;
            case "grossetomod_laundry":
                Stand(Models.WaitingBench, 4.1f);
                Hang(Models.WallClock, 2.35f, 2f);
                break;
            case "grossetomod_bar":
                // Its back to the wall between the windows.
                Stand(Models.Jukebox, 6.95f);
                Hang(Models.Millie.Times(0.55f), 3.4f, 1.35f);
                break;
            case "grossetomod_carwash":
                Hang(Models.WallClock, 4.6f, 2.3f);
                Stand(Models.Drum, 4.7f);
                break;
        }
    }

    /// <summary>Washing machines in two rows, one on top of the other.</summary>
    private void Machines(MapMesh mesh)
    {
        var (side, from, to, deep) = _kind.Taken[0];
        var f = Wall(side);
        // As large as those of the laundry in Hyland Point.
        const int columns = 4;
        var width = (to - from) / columns;
        var machine = Models.WashingMachine;
        for (var i = 0; i < columns; i++)
        // The pipes are behind: the backs go into the wall.
        for (var row = 0; row < 2; row++) mesh.Put(f, from + (i + 0.5f) * width, row * machine.Space.Y, deep - machine.Space.Z / 2f, machine);
        mesh.BlockBox(f, from, 0f, 0f, to, 2f * machine.Space.Y, deep);
    }

    /// <summary>Shelves with bottles on the wall, and the counter in front of them with the coffee machine.</summary>
    private void BarCounter(MapMesh mesh)
    {
        var (side, from, to, deep) = _kind.Taken[0];
        var f = Wall(side);
        const float front = 1.95f, back = 1.35f, top = 1.05f, table = top + 0.05f;
        mesh.Box(f, from, 0f, 0f, to, 0.9f, deep, Paint.DarkCounter, true, false);
        mesh.Box(f, from, 0f, back, to, top, front - 0.06f, Paint.CounterWood, true);
        mesh.Box(f, from - 0.04f, top, back - 0.02f, to + 0.04f, table, front, Paint.Marble, true);
        mesh.At(Detail.Near, () =>
        {
            for (var x = from + 0.1f; x < to - 0.5f; x += 0.75f) mesh.Box(f, x, 0.14f, front - 0.06f, x + 0.65f, top - 0.1f, front - 0.04f, Paint.DarkCounter);
            mesh.Box(f, from + 0.1f, 1.05f, 0f, to - 0.1f, 2.45f, 0.02f, Paint.DarkCounter);
            foreach (var y in new[] { 1.3f, 1.8f }) mesh.Box(f, from + 0.1f, y - 0.03f, 0.02f, to - 0.1f, y, 0.28f, Paint.CounterWood);
            // The game has no coffee machine, nor a glass case for the pastries.
            var m = f.Moved(from + 1.1f, table, back + 0.08f);
            mesh.Box(m, 0f, 0.12f, 0f, 0.95f, 0.5f, 0.42f, Paint.SheetMetal);
            mesh.Box(m, 0f, 0f, 0f, 0.95f, 0.05f, 0.42f, Paint.Iron);
            mesh.Box(m, 0.02f, 0.05f, 0.3f, 0.93f, 0.12f, 0.42f, Paint.Iron);
            foreach (var x in new[] { 0.25f, 0.68f }) mesh.Rod(m.At(x, 0.13f, 0f), m.At(x, 0.1f, -0.14f), 0.02f, Paint.DarkWood);
            var c = f.Moved(to - 1.7f, table, back + 0.1f);
            mesh.Box(c, 0f, 0f, 0f, 1.3f, 0.05f, 0.4f, Paint.SheetMetal);
            mesh.Box(c, 0f, 0.36f, 0f, 1.3f, 0.39f, 0.4f, Paint.SheetMetal);
            foreach (var x in new[] { 0f, 1.28f }) foreach (var z in new[] { 0f, 0.38f }) mesh.Box(c, x, 0.05f, z, x + 0.02f, 0.36f, z + 0.02f, Paint.Iron);
        });
        var bottles = new[] { Models.Whiskey, Models.RedWine, Models.Sparkling, Models.RedWine, Models.Whiskey, Models.Acid, Models.Sparkling };
        var n = 0;
        foreach (var y in new[] { 1.3f, 1.8f })
            for (var x = from + 0.32f; x < to - 0.25f; x += 0.27f, n++)
                if (n % 9 != 7) mesh.Put(f, x, y, 0.15f, bottles[n * 3 % bottles.Length]);
        for (var i = 0; i < 4; i++) mesh.Put(f, from + 1.25f + i * 0.21f, table + 0.5f, back + 0.28f, i % 2 == 0 ? Models.Mug : Models.Cup, i * 25f);
        for (var i = 0; i < 6; i++) mesh.Put(f, to - 1.55f + i * 0.2f, table + 0.05f, back + 0.3f, Models.Donut, i * 30f);
        mesh.Put(f, from + 0.55f, table, back + 0.28f, Models.Computer.Times(0.65f), 180f);
        mesh.Put(f, from + 2.45f, table, back + 0.3f, Models.IceBucket);
        mesh.Put(f, from + 2.85f, table, back + 0.38f, Models.Mug, 70f);
    }

    /// <summary>Two tall brushes on a rail, the drums of soap between them, water and what is needed to finish by hand.</summary>
    private void Brushes(MapMesh mesh)
    {
        var (side, from, to, _) = _kind.Taken[0];
        var f = Wall(side);
        foreach (var x in new[] { from + 0.5f, to - 0.5f })
        {
            mesh.BlockBox(f, x - 0.42f, 0f, 0.08f, x + 0.42f, 2.4f, 0.92f);
            mesh.At(Detail.Near, () =>
            {
                // Rows of bristles around an axle.
                mesh.Rod(f.At(x, 0f, 0.5f), f.At(x, 2.64f, 0.5f), 0.05f, Paint.Iron, 6);
                for (var i = 0; i < 18; i++)
                    mesh.Box(Frame.Standing(f.At(x, 0f, 0.5f), i * 20f), -0.022f, 0.12f, 0.04f, 0.022f, 2.35f, i % 2 == 0 ? 0.43f : 0.37f, i % 3 == 0 ? 0xB8453Au : 0x2E5E8Cu);
            });
        }
        mesh.At(Detail.Near, () => mesh.Box(f, from, 2.62f, 0.42f, to, 2.74f, 0.58f, Paint.SheetMetal));
        for (var i = 0; i < 3; i++) mesh.Put(f, from + 1.5f + i * 0.68f, 0f, 0.36f, Models.Drum, i * 40f, true);
        mesh.Put(f, from + 3.45f, 0f, 0.26f, Models.Tap, 0f, true);
        mesh.Put(f, from + 4.8f, 0f, 0.28f, Models.ShopRack, 0f, true);
        Fill(mesh, f, from + 4.8f, 0.28f, Models.SprayBottle, Models.Cleaner, Models.SprayBottle, Models.MotorOil, Models.Mouthwash);
    }

    /// <summary>Goods on the shelves of a rack, one kind after the other, with some already gone.</summary>
    private static void Fill(MapMesh mesh, Frame f, float x, float z, params Model[] goods)
    {
        var n = 0;
        foreach (var y in Models.RackShelves)
        for (var i = 0; i < 6; i++, n++)
            if (n % 7 != 4) mesh.Put(f, x - 0.8f + i * 0.32f, y, z - 0.02f, goods[n * 3 % goods.Length], n * 37 % 11 - 5f);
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
        var dado = Deed.Trade switch { Trade.Laundry => Paint.WallSquares, Trade.Bar => Paint.CounterWood, _ => _kind.Hall ? Paint.GreyDado : Paint.GreenDado };
        for (var i = 1; i < _inner.Count; i++)
        {
            Vector2 a = _inner[i], b = _inner[(i + 1) % _inner.Count];
            var into = Ground(-Outline.OutOf(_inner, i));
            mesh.Marked(Mark(), () => mesh.Face(into, InnerWall, true, Surface.Plain, Ground(a), Ground(b), Ground(b, Height), Ground(a, Height)));
            // The lower part is painted, against dirt.
            Vector2 near = -Outline.OutOf(_inner, i) * 0.006f;
            mesh.Marked(Mark(dado: true), () => mesh.Face(into, dado, Ground(a + near, Flat.Floor), Ground(b + near, Flat.Floor), Ground(b + near, 1.2f), Ground(a + near, 1.2f)));
            Flat.Skirt(mesh, a, b, into);
        }
        StreetWall(mesh, dado);
        TownHouse.Cap(mesh, _inner, Height, _kind.Hall ? Paint.SheetMetal : Paint.RoomCeiling, false, true);
        // Beams from wall to wall.
        for (var x = Left + 2f; x < Right - 0.5f; x += _kind.Hall ? 3.4f : 2.4f)
        {
            if (Reach(x) is not { } depth) continue;
            mesh.Box(Front, x - 0.1f, Height - (_kind.Hall ? 0.35f : 0.2f), -depth, x + 0.1f, Height, -FrontWall, _kind.Hall ? Paint.GreenMetal : Paint.RoomBeam);
        }
        foreach (var lamp in Lamps)
        {
            // As wide as the room allows, the way the street wall runs.
            if (_kind.Hall)
            {
                var f = Front with { Origin = lamp with { Y = Height - Models.HangingLight.Space.Y } };
                mesh.Put(f, 0f, 0f, 0f, Models.HangingLight, hung: true);
                mesh.Turned(f, Paint.LampGlass, 10, false, Surface.Tube, new Ring(0.02f, 0.12f, 0.12f), new Ring(0.1f, 0.2f, 0.2f));
                continue;
            }
            var bar = Front with { Origin = lamp };
            foreach (var x in new[] { -0.6f, 0.6f }) mesh.Rod(bar.At(x, 0.05f), bar.At(x, Height - lamp.Y), 0.008f, Paint.Iron, 4);
            mesh.Box(bar, -0.75f, 0f, -0.07f, 0.75f, 0.05f, 0.07f, Paint.SheetMetal);
            foreach (var z in new[] { -0.045f, 0.015f }) mesh.Box(bar, -0.72f, -0.03f, z, 0.72f, 0f, z + 0.03f, Paint.LampGlass, surface: Surface.Tube);
        }
    }

    /// <summary>The same paint, skirting and door frame on the side of the street, around the door and under the windows.</summary>
    private void StreetWall(MapMesh mesh, uint dado)
    {
        const float high = 1.2f - Flat.Floor;
        var f = Street;
        float Along(Vector2 p) => Vector2.Dot(p - _corner, _along);
        float left = Door.X - Door.Y / 2f - Estates.FrameWide, right = Door.X + Door.Y / 2f + Estates.FrameWide;
        foreach (var (from, to) in new[] { (Along(_inner[0]), left), (right, Along(_inner[1])) })
        {
            if (to - from < 0.02f) continue;
            Flat.Skirt(mesh, Plan(from, FrontWall + 0.006f), Plan(to, FrontWall + 0.006f), Ground(_inwards));
            var x = from;
            void Paint(float end, float top)
            {
                if (end - x > 0.005f) mesh.Marked(Mark(dado: true), () => mesh.Face(f.Out, dado, f.At(x, 0f, 0.002f), f.At(end, 0f, 0.002f), f.At(end, top, 0.002f), f.At(x, top, 0.002f)));
                x = Math.Max(x, end);
            }
            foreach (var hole in Windows.Where(h => h.Y0 - Flat.Floor < high).OrderBy(h => h.X0))
            {
                Paint(Math.Clamp(hole.X0, from, to), high);
                Paint(Math.Clamp(hole.X1, from, to), hole.Y0 - Flat.Floor);
            }
            Paint(to, high);
        }
        Estates.DoorFrame(mesh, f, Door, Rolling ? Core.Map.Paint.Iron : Core.Map.Paint.RoomBeam);
    }

    private IEnumerable<Flat.Hole> Windows => _kind.Windows.Select(x => Deed.Trade != Trade.None ? new Flat.Hole(x - 1.05f, 0.75f, x + 1.05f, 2.5f) : _kind.Hall ? new Flat.Hole(x - 1f, 3.9f, x + 1f, 4.9f) : new Flat.Hole(x - 0.8f, 1.15f, x + 0.8f, 2.5f));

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
