using System.Numerics;

namespace GrossetoMod.Core.Map;

/// <summary>What the game needs to know about the police station.</summary>
/// <param name="Step">Where the officers come out.</param>
/// <param name="Arrival">Where one stands after an arrest, looking away from the building.</param>
/// <param name="Parking">Middle of each place for a car, which faces the road.</param>
public sealed record StationFront(MapMesh.Door Door, Vector3 Step, Vector3 Arrival, float Degrees, IReadOnlyList<Vector3> Parking);

/// <summary>
/// The police station: the last house of the Corso, right at Porta Nuova. An ordinary house of the town with a lit
/// sign, blue lamps, bars on the windows and a yard for its cars. No real coat of arms or badge.
/// </summary>
public sealed class PoliceHouse
{
    public const long LotId = 976768384;
    public const string PlaceName = "police station", Sign = "police sign";
    /// <summary>The wall that looks out of the town, over the yard.</summary>
    private const int Front = 9;
    private const float YardDepth = 9.4f, YardAside = 2.6f, GroundHeight = 3.9f, DoorWidth = 1.7f, DoorHeight = 2.45f;
    /// <summary>The country lies a little lower than the town.</summary>
    private const float Outdoors = -0.05f;
    private const uint Blue = 0x1F4F8A, PaleBlue = 0xBFD8F2, Line = 0xD9D6CC;

    private readonly MapLayout.Lot _lot;
    private readonly Frame _frame;
    private readonly float _width;

    public PoliceHouse(MapLayout layout)
    {
        _lot = layout.Buildings.First(b => b.Id == LotId);
        var wall = Facade.Over(new MapMesh(), _lot.Outline, Front);
        (_frame, _width) = (wall.Frame, wall.Width);
    }

    /// <summary>Whether the yard needs this spot: no trees, bins or other people's cars on it.</summary>
    public bool Claims(Vector2 p, float room = 0f)
    {
        var from = Shapes.Ground(p) - _frame.At(0f, 0f, 0f);
        float x = Vector3.Dot(from, _frame.Right), z = Vector3.Dot(from, _frame.Out);
        return x > -YardAside - room && x < _width + YardAside + room && z > -0.5f && z < YardDepth + room;
    }

    public void Build(MapMesh mesh, Func<Vector2, Side> looksOnto)
    {
        var style = new HouseStyle
        {
            Wall = Paint.PaleYellow, Base = Paint.WarmStone, Shutter = Paint.BrownShutter, UpperFloors = 2, GroundHeight = GroundHeight, FloorHeight = 2.7f, Shops = false, Lamp = false,
        };
        var doors = mesh.Doors.Count;
        TownHouse.Build(mesh, _lot.Outline, style, LotId, looksOnto, i => i == Front);
        // Nobody lives here.
        mesh.Doors.RemoveRange(doors, mesh.Doors.Count - doors);

        var wall = Facade.Over(mesh, _lot.Outline, Front);
        mesh.Box(_frame, 0f, 0f, -0.3f, _width, GroundHeight, 0f, Paint.WarmStone, true);
        mesh.At(Detail.Near, () => GroundFloor(mesh, wall, style));
        mesh.At(Detail.Far, () =>
        {
            wall.Rect(_width / 2f - DoorWidth / 2f, 0f, _width / 2f + DoorWidth / 2f, DoorHeight, 0.02f, Paint.Glass, Surface.Window);
            foreach (var x in Windows()) wall.Rect(x - 0.55f, 1.15f, x + 0.55f, 2.45f, 0.02f, Paint.Glass);
        });
        Yard(mesh);
        var degrees = MathF.Atan2(_frame.Out.X, _frame.Out.Z) * 180f / MathF.PI;
        Station = new StationFront(new MapMesh.Door(At(0f, 0f), _frame.Out), At(0f, 1.1f), At(0f, 3.2f), degrees, Spots().ToList());
        mesh.Station = Station;
        mesh.Places.Add((PlaceName, Station.Arrival + Vector3.UnitY * 0.1f, degrees));
    }

    public StationFront? Station { get; private set; }

    /// <summary>In front of the door: x to the right of who looks at it, z away from it.</summary>
    private Vector3 At(float x, float z) => _frame.At(_width / 2f + x, Outdoors, z);

    private IEnumerable<Vector3> Spots() => new[] { -YardAside + 1.45f, _width + YardAside - 1.45f }.Select(x => _frame.At(x, Outdoors + 0.016f, 4.8f));

    private IEnumerable<float> Windows() => new[] { 1.05f, 2.75f, _width - 2.75f, _width - 1.05f };

    private void GroundFloor(MapMesh mesh, Facade wall, HouseStyle style)
    {
        float middle = _width / 2f, left = middle - DoorWidth / 2f, right = middle + DoorWidth / 2f;
        foreach (var (x0, x1) in new[] { (0f, left - 0.2f), (right + 0.2f, _width) }) wall.Slab(x0, Outdoors, x1, 0.5f, 0.06f, Paint.Shade(style.Trim, 0.9f));
        wall.Slab(0f, GroundHeight - 0.08f, _width, GroundHeight + 0.06f, 0.08f, style.Trim);
        // The joints of the stone.
        for (var y = 0.92f; y < GroundHeight - 0.3f; y += 0.42f)
            foreach (var (x0, x1) in new[] { (0f, left - 0.2f), (right + 0.2f, _width) }) wall.Rect(x0, y, x1, y + 0.03f, 0.008f, Paint.Shade(Paint.WarmStone, 0.8f));

        // Two glass leaves in a metal frame.
        wall.Band(Arch.Flat, middle, Outdoors, DoorHeight, DoorWidth, 0.18f, 0.1f, style.Trim);
        wall.Slab(left, Outdoors, right, 0.05f, 0.35f, Paint.Shade(style.Trim, 0.9f));
        wall.Rect(left, 0.05f, right, DoorHeight, 0.02f, Paint.Glass, Surface.Window);
        foreach (var x in new[] { left, middle - 0.05f, right - 0.1f }) wall.Slab(x, 0.05f, x + 0.1f, DoorHeight, 0.05f, Blue);
        foreach (var y in new[] { 0.05f, 1.05f, DoorHeight - 0.1f }) wall.Slab(left, y, right, y + 0.1f, 0.05f, Blue);
        foreach (var x in new[] { middle - 0.14f, middle + 0.1f }) wall.Slab(x, 1f, x + 0.04f, 1.45f, 0.1f, Paint.White);

        // The sign is lit from inside.
        const float half = 1.75f, bottom = 2.88f, high = half * 2f / Ads.SignShape;
        wall.Slab(middle - half - 0.06f, bottom - 0.06f, middle + half + 0.06f, bottom + high + 0.06f, 0.14f, Paint.Iron);
        mesh.Print(Sign, wall.Frame, middle - half, bottom, middle + half, bottom + high, 0.146f, true);
        foreach (var x in new[] { left - 0.55f, right + 0.55f }) Lamp(wall, x, 2.1f);
        wall.Mesh.Light(_frame.At(middle, 2.6f, 0.9f));

        foreach (var x in Windows())
        {
            wall.Slab(x - 0.65f, 1.15f, x + 0.65f, 2.55f, 0.05f, style.Trim);
            wall.Slab(x - 0.7f, 1.05f, x + 0.7f, 1.15f, 0.14f, style.Trim);
            wall.Rect(x - 0.55f, 1.15f, x + 0.55f, 2.45f, 0.055f, Paint.Glass, Surface.Window);
            for (var bar = -0.44f; bar < 0.5f; bar += 0.22f) wall.Slab(x + bar - 0.015f, 1.15f, x + bar + 0.015f, 2.45f, 0.03f, Paint.Iron, from: 0.09f);
            foreach (var y in new[] { 1.5f, 2.1f }) wall.Slab(x - 0.55f, y, x + 0.55f, y + 0.04f, 0.03f, Paint.Iron, from: 0.09f);
        }
    }

    /// <summary>A blue globe on each side of the door.</summary>
    private static void Lamp(Facade wall, float x, float y)
    {
        wall.Slab(x - 0.03f, y - 0.05f, x + 0.03f, y, 0.3f, Paint.Iron);
        var f = wall.Frame.Moved(x, y, 0.26f);
        wall.Mesh.Turned(f, PaleBlue, 8, false, Surface.Lamp, new Shapes.Ring(0f, 0.07f, 0.07f), new Shapes.Ring(0.09f, 0.14f, 0.14f), new Shapes.Ring(0.22f, 0.14f, 0.14f), new Shapes.Ring(0.31f, 0.05f, 0.05f));
    }

    /// <summary>Tarmac up to the road, with painted places and the cars.</summary>
    private void Yard(MapMesh mesh)
    {
        const float ground = Outdoors + 0.016f, paint = Outdoors + 0.024f;
        void Flat(float x0, float z0, float x1, float z1, float y, uint color) =>
            mesh.Face(Vector3.UnitY, color, false, Surface.Plain, _frame.At(x0, y, z0), _frame.At(x1, y, z0), _frame.At(x1, y, z1), _frame.At(x0, y, z1));
        Flat(-YardAside, 0f, _width + YardAside, YardDepth, ground, Paint.Asphalt);
        foreach (var x in new[] { -YardAside, -YardAside + 2.9f, _width + YardAside - 2.9f, _width + YardAside }) Flat(x - 0.05f, 2.2f, x + 0.05f, 7.4f, paint, Line);
        // Nose to the road, ready to leave.
        var degrees = MathF.Atan2(_frame.Out.X, _frame.Out.Z) * 180f / MathF.PI;
        foreach (var spot in Spots()) mesh.Place(Prop.PoliceCar, spot, degrees);
        mesh.At(Detail.Near, () =>
        {
            foreach (var x in new[] { _width / 2f - 1.6f, _width / 2f + 1.6f })
            {
                var f = _frame.Moved(x, Outdoors, 0.45f);
                mesh.Box(f, -0.3f, 0f, -0.3f, 0.3f, 0.45f, 0.3f, Paint.Pot, true);
                mesh.Grow(Plant.Leaves, f.At(0f, 0.35f, 0f), new Vector3(0.75f, 0.8f, 0.75f), 20f);
            }
        });
    }
}
