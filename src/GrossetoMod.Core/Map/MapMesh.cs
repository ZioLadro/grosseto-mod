using System.Numerics;

namespace GrossetoMod.Core.Map;

/// <summary>What a face is made of.</summary>
public enum Surface
{
    Plain,
    /// <summary>Window panes that light up in the evening.</summary>
    Window,
    /// <summary>Lamps: brighter than the windows at night.</summary>
    Lamp,
    /// <summary>The tubes of a workshop: always on.</summary>
    Tube,
}

/// <summary>Things of Hyland Point that the town uses as they are.</summary>
public enum Prop { Dumpster, TrashCan, Bench, Suv, Sedan, Crate, GarbageBag, PoliceCar, PoliceBarrier, Cone, Hydrant, Chair }

/// <summary>Plants of Hyland Point, stretched to the size wanted: a bush, which also makes the crowns of the trees, and the same with darker leaves for the cypresses.</summary>
public enum Plant { Leaves, Cypress }

/// <summary>From how far a face is worth drawing.</summary>
public enum Detail
{
    Always,
    /// <summary>Small things, only around the player.</summary>
    Near,
    /// <summary>What stands in for the small things further away.</summary>
    Far,
}

/// <summary>
/// Collects coloured faces. Knows nothing about Unity, so the map can be tested and previewed outside the game.
/// A face looks towards cross(b - a, c - a), which is also Unity's rule.
/// </summary>
public sealed class MapMesh
{
    public readonly record struct Triangle(Vector3 A, Vector3 B, Vector3 C, int Color, Surface Surface, Detail Detail)
    {
        /// <summary>See <see cref="MapMesh.Along"/>.</summary>
        public Vector3 Along { get; init; }
        /// <summary>See <see cref="MapMesh.Mark"/>.</summary>
        public int Mark { get; init; }
    }

    private readonly Dictionary<uint, int> _palette = new();

    public List<Triangle> Triangles { get; } = new();

    /// <summary>Corners of the triangles that stop the player, three by three.</summary>
    public List<Vector3> Solid { get; } = new();

    /// <summary>Level of the faces added from now on.</summary>
    public Detail Detail { get; set; }

    /// <summary>The way the boards and tiles of the floors run from now on: along the walls of their room. Zero follows the map.</summary>
    public Vector3 Along { get; set; }

    /// <summary>The room and the part of it that the faces added from now on belong to: those can change colour while the game runs. Zero never does. See <see cref="Homes.Rooms.Mark"/>.</summary>
    public int Mark { get; set; }

    /// <summary>Height added to everything from now on: the ground of what stands on the walls.</summary>
    public float Rise { get; set; }

    /// <summary>Printed things: posters, writings on the walls, dirt. Corners from the bottom left, counter-clockwise as seen by who looks at them.</summary>
    public readonly record struct Picture(string Name, Vector3 A, Vector3 B, Vector3 C, Vector3 D, bool Lit)
    {
        /// <summary>Towards who looks at it.</summary>
        public Vector3 Out => Vector3.Normalize(Vector3.Cross(D - A, B - A));
    }

    public List<Picture> Pictures { get; } = new();

    /// <summary>Things that the game already has, standing on the ground and looking towards an angle (0 = north, clockwise).</summary>
    public List<(Prop Kind, Vector3 At, float Degrees)> Props { get; } = new();
    /// <summary>Which of <see cref="Props"/> do not belong to the ground: whoever hits or drags them moves them.</summary>
    public HashSet<int> Loose { get; } = new();

    /// <summary>The first corner in <see cref="Solid"/> of what is loose, and how many there are. People walk round its place, but the ground must not keep its shape.</summary>
    public List<(int From, int Count)> LooseSolid { get; } = new();

    /// <summary>What only whoever finds their way by themselves goes round: the player meets the real shape.</summary>
    public List<(int From, int Count)> WalkersOnly { get; } = new();

    public void BlockWalkers(Action block)
    {
        var before = Solid.Count;
        block();
        WalkersOnly.Add((before, Solid.Count - before));
    }

    /// <summary>The tiles one can stand on, three corners by three. Apart from <see cref="Solid"/>: nobody of the game looks for a way up there.</summary>
    public List<Vector3> Roofs { get; } = new();

    public List<RoofLadder> Ladders { get; } = new();

    /// <summary>The machines that pay for rubbish, looking towards an angle.</summary>
    public List<(Vector3 At, float Degrees)> Recyclers { get; } = new();

    /// <summary>Where rubbish may lie, see <see cref="Map.Litter"/>.</summary>
    public List<Vector2> Litter { get; } = new();

    /// <summary>The glass of the shop windows, in the order in which it was drawn.</summary>
    public List<Pane> Panes { get; } = new();

    /// <summary>One for each gate; only that of the day is there.</summary>
    public List<Police.Checkpoint> Checkpoints { get; } = new();

    /// <summary>A plant standing on <paramref name="At"/> in the middle of its foot, inside a box of this size before it is tilted.</summary>
    public readonly record struct Growth(Plant Kind, Vector3 At, Vector3 Size, Quaternion Turn, Detail Detail);

    public List<Growth> Plants { get; } = new();

    public void Grow(Plant kind, Vector3 at, Vector3 size, float degrees) => Grow(kind, at, size, Quaternion.CreateFromAxisAngle(Vector3.UnitY, degrees * MathF.PI / 180f));

    public void Grow(Plant kind, Vector3 at, Vector3 size, Quaternion turn) => Plants.Add(new Growth(kind, at + Vector3.UnitY * Rise, size, turn, Detail));

    /// <summary>A front door at street level: the middle of its threshold, and the way out.</summary>
    public sealed record Door(Vector3 At, Vector3 Out)
    {
        /// <summary>The middle of the street it gives onto, once the town is finished.</summary>
        public Vector3 Street { get; init; }
    }

    public List<Door> Doors { get; } = new();

    /// <summary>Places for shops, with the height of their ground.</summary>
    public List<(ShopWindow Window, float Rise)> Windows { get; } = new();

    /// <summary>The real shops, in front of their windows.</summary>
    public List<(string Name, Vector2 At)> Shops { get; } = new();

    /// <summary>The way into each real shop, under its sign.</summary>
    public Dictionary<string, Door> ShopDoors { get; } = new();

    /// <summary>The shops of the mod.</summary>
    public List<ShopFront> Fronts { get; } = new();

    /// <summary>The place of the body shop for a car.</summary>
    public PaintBay? Paint { get; set; }

    /// <summary>The police station.</summary>
    public StationFront? Station { get; set; }

    /// <summary>The outer line of the walls.</summary>
    public IReadOnlyList<Vector2> Outer { get; set; } = Array.Empty<Vector2>();

    /// <summary>Null only while the town is being built.</summary>
    public RoadMap? Roads { get; set; }

    /// <summary>Tufts of grass.</summary>
    public List<Vector3> Tufts { get; } = new();

    /// <param name="lit">With a lamp inside.</param>
    public void Print(string name, Frame f, float x0, float y0, float x1, float y1, float z, bool lit = false)
    {
        var up = Vector3.UnitY * Rise;
        Pictures.Add(new Picture(name, f.At(x0, y0, z) + up, f.At(x1, y0, z) + up, f.At(x1, y1, z) + up, f.At(x0, y1, z) + up, lit));
    }

    /// <summary>Width, height and depth, measured in the game.</summary>
    public static Vector3 SizeOf(Prop kind) => kind switch
    {
        Prop.Dumpster => new(2.2f, 1.5f, 1.25f), Prop.TrashCan => new(0.6f, 0.9f, 0.6f), Prop.Bench => new(1.8f, 0.95f, 0.7f),
        Prop.Suv or Prop.PoliceCar => new(2.1f, 1.8f, 4.7f), Prop.Sedan => new(1.85f, 1.5f, 4.8f), Prop.Crate => new(0.7f, 0.7f, 0.7f), Prop.Hydrant => new(0.4f, 0.95f, 0.4f), Prop.Chair => new(0.62f, 1.05f, 0.7f), _ => new(0.6f, 0.8f, 0.6f),
    };

    /// <summary>One of the game's own things, with the space it takes.</summary>
    /// <param name="loose">It can be moved.</param>
    public void Place(Prop kind, Vector3 at, float degrees, bool loose = false)
    {
        if (loose) Loose.Add(Props.Count);
        Props.Add((kind, at + Vector3.UnitY * Rise, degrees));
        // Its place is empty while the car is out on patrol.
        if (kind == Prop.PoliceCar) return;
        var size = SizeOf(kind);
        var before = Solid.Count;
        BlockBox(Frame.Standing(at, degrees), -size.X / 2f, 0f, -size.Z / 2f, size.X / 2f, size.Y, size.Z / 2f);
        if (loose) LooseSolid.Add((before, Solid.Count - before));
    }

    /// <summary>Things of the game in rooms and on counters. Whatever is not hung stands on something.</summary>
    public readonly record struct Placed(Model Model, Vector3 At, float Degrees, bool Hung);

    public List<Placed> Models { get; } = new();

    /// <summary>Puts down a thing of the game: the middle of its foot, looking out of the frame.</summary>
    /// <param name="solid">Stops the player and whoever walks.</param>
    public void Put(Frame f, float x, float y, float z, Model model, float turn = 0f, bool solid = false, bool hung = false)
    {
        var degrees = MathF.Atan2(f.Out.X, f.Out.Z) * 180f / MathF.PI + turn;
        Models.Add(new Placed(model, f.At(x, y, z) + Vector3.UnitY * Rise, degrees, hung));
        if (solid) BlockBox(Frame.Standing(f.At(x, y, z), degrees), -model.Space.X / 2f, 0f, -model.Space.Z / 2f, model.Space.X / 2f, model.Space.Y, model.Space.Z / 2f);
    }

    /// <summary>A box that is felt and not seen.</summary>
    public void BlockBox(Frame f, float x0, float y0, float z0, float x1, float y1, float z1)
    {
        // A throwaway mesh, so only the solid part is kept.
        var shape = new MapMesh();
        shape.Box(f, x0, y0, z0, x1, y1, z1, 0, true);
        for (var i = 0; i < shape.Solid.Count; i += 3) Block(shape.Solid[i], shape.Solid[i + 1], shape.Solid[i + 2]);
    }

    /// <summary>Colours as 0xSSRRGGBB, in the order of <see cref="Triangle.Color"/>.</summary>
    public List<uint> Colors { get; } = new();

    /// <summary>Places for the few real lights of the night.</summary>
    public List<Vector3> Lights { get; } = new();

    /// <summary>Spots that must be reachable on foot, and which way to look from there (0 = north, clockwise).</summary>
    public List<(string Name, Vector3 At, float Degrees)> Places { get; } = new();

    /// <summary>Draws something at another level of detail.</summary>
    public void At(Detail detail, Action draw)
    {
        var before = Detail;
        Detail = detail;
        draw();
        Detail = before;
    }

    /// <summary>Draws something that belongs to a room.</summary>
    public void Marked(int mark, Action draw)
    {
        var before = Mark;
        Mark = mark;
        draw();
        Mark = before;
    }

    /// <summary>White, and on by day as well.</summary>
    public List<Vector3> WorkLights { get; } = new();

    public void Light(Vector3 at) => Lights.Add(at + Vector3.UnitY * Rise);

    /// <summary>A flat convex face, turned towards <paramref name="towards"/> whatever the order of its corners.</summary>
    public void Face(Vector3 towards, uint color, bool solid, Surface surface, params Vector3[] corners)
    {
        if (corners.Length < 3) return;
        var normal = Vector3.Zero;
        for (var i = 1; i + 1 < corners.Length; i++) normal += Vector3.Cross(corners[i] - corners[0], corners[i + 1] - corners[0]);
        var flip = Vector3.Dot(normal, towards) < 0f;
        for (var i = 1; i + 1 < corners.Length; i++)
            Add(corners[0], corners[flip ? i + 1 : i], corners[flip ? i : i + 1], color, solid, surface);
    }

    public void Face(Vector3 towards, uint color, params Vector3[] corners) => Face(towards, color, false, Surface.Plain, corners);

    public void Add(Vector3 a, Vector3 b, Vector3 c, uint color, bool solid, Surface surface = Surface.Plain)
    {
        // Slivers have no direction, and would confuse lighting and collisions.
        if (Vector3.Cross(b - a, c - a).LengthSquared() < 1e-9f) return;
        if (!_palette.TryGetValue(color, out var index))
        {
            _palette[color] = index = Colors.Count;
            Colors.Add(color);
        }
        if (solid) Block(a, b, c);
        var up = Vector3.UnitY * Rise;
        Triangles.Add(new Triangle(a + up, b + up, c + up, index, surface, Detail) { Along = Along, Mark = Mark });
    }

    /// <summary>Stops the player without being seen.</summary>
    public void Block(Vector3 a, Vector3 b, Vector3 c)
    {
        var up = Vector3.UnitY * Rise;
        Solid.Add(a + up);
        Solid.Add(b + up);
        Solid.Add(c + up);
    }
}

/// <summary>A sheet of glass on a wall, with the lower left corner in the origin of its frame as seen from the street.</summary>
public readonly record struct Pane(Frame Frame, float Width, float Height);

/// <summary>A place and three directions: drawing in here is like drawing on a sheet hung anywhere.</summary>
public readonly record struct Frame(Vector3 Origin, Vector3 Right, Vector3 Up, Vector3 Out)
{
    /// <summary>Standing on the ground, looking towards an angle in degrees (0 = north, clockwise).</summary>
    public static Frame Standing(Vector3 at, float degrees = 0f)
    {
        var angle = degrees * MathF.PI / 180f;
        var forward = new Vector3(MathF.Sin(angle), 0f, MathF.Cos(angle));
        return new Frame(at, new Vector3(forward.Z, 0f, -forward.X), Vector3.UnitY, forward);
    }

    public Vector3 At(float x, float y, float z = 0f) => Origin + Right * x + Up * y + Out * z;
    public Frame Moved(float x, float y, float z = 0f) => this with { Origin = At(x, y, z) };
}

/// <summary>Simple solids in a frame.</summary>
public static class Shapes
{
    public static Vector3 Ground(Vector2 p, float y = 0f) => new(p.X, y, p.Y);

    /// <param name="back">False leaves out the side that leans on a wall.</param>
    public static void Box(this MapMesh mesh, Frame f, float x0, float y0, float z0, float x1, float y1, float z1, uint color, bool solid = false, bool back = true, Surface surface = Surface.Plain)
    {
        Vector3 a = f.At(x0, y0, z1), b = f.At(x1, y0, z1), c = f.At(x1, y1, z1), d = f.At(x0, y1, z1);
        Vector3 e = f.At(x0, y0, z0), g = f.At(x1, y0, z0), h = f.At(x1, y1, z0), i = f.At(x0, y1, z0);
        mesh.Face(f.Out, color, solid, surface, a, b, c, d);
        if (back) mesh.Face(-f.Out, color, solid, surface, e, g, h, i);
        mesh.Face(-f.Right, color, solid, surface, a, d, i, e);
        mesh.Face(f.Right, color, solid, surface, b, c, h, g);
        mesh.Face(f.Up, color, solid, surface, d, c, h, i);
        mesh.Face(-f.Up, color, solid, surface, a, b, g, e);
    }

    /// <summary>A cross-section of a turned shape: height, centre and radii.</summary>
    public readonly record struct Ring(float Y, float Rx, float Rz, float X = 0f, float Z = 0f);

    /// <summary>Joins rings from the bottom up: columns, vases, bodies, spires.</summary>
    public static void Turned(this MapMesh mesh, Frame f, uint color, int sides, bool solid, params Ring[] rings) =>
        mesh.Turned(f, color, sides, solid, Surface.Plain, rings);

    public static void Turned(this MapMesh mesh, Frame f, uint color, int sides, bool solid, Surface surface, params Ring[] rings)
    {
        Vector3 Point(Ring r, int side)
        {
            var angle = (side + 0.5f) * 2f * MathF.PI / sides;
            return f.At(r.X + MathF.Cos(angle) * r.Rx, r.Y, r.Z + MathF.Sin(angle) * r.Rz);
        }

        for (var i = 0; i + 1 < rings.Length; i++)
        for (var side = 0; side < sides; side++)
        {
            Vector3 a = Point(rings[i], side), b = Point(rings[i], side + 1), c = Point(rings[i + 1], side + 1), d = Point(rings[i + 1], side);
            var middle = (f.At(rings[i].X, rings[i].Y, rings[i].Z) + f.At(rings[i + 1].X, rings[i + 1].Y, rings[i + 1].Z)) / 2f;
            var out_ = (a + b + c + d) / 4f - middle;
            // Flat rings (a step, a brim) look up or down.
            if (MathF.Abs(rings[i + 1].Y - rings[i].Y) < 1e-4f) out_ = f.Up * (rings[i + 1].Rx < rings[i].Rx ? 1f : -1f);
            mesh.Face(out_, color, solid, surface, a, b, c);
            mesh.Face(out_, color, solid, surface, a, c, d);
        }
        mesh.Face(-f.Up, color, solid, surface, Enumerable.Range(0, sides).Select(s => Point(rings[0], s)).ToArray());
        mesh.Face(f.Up, color, solid, surface, Enumerable.Range(0, sides).Select(s => Point(rings[^1], s)).ToArray());
    }

    /// <summary>A thin round bar between two points.</summary>
    public static void Rod(this MapMesh mesh, Vector3 from, Vector3 to, float radius, uint color, int sides = 5)
    {
        var up = Vector3.Normalize(to - from);
        var right = Vector3.Normalize(Vector3.Cross(MathF.Abs(up.Y) > 0.9f ? Vector3.UnitX : Vector3.UnitY, up));
        mesh.Turned(new Frame(from, right, up, Vector3.Cross(right, up)), color, sides, false, new Ring(0f, radius, radius), new Ring((to - from).Length(), radius, radius));
    }
}
