using System.Numerics;
using static GrossetoMod.Core.Map.Shapes;

namespace GrossetoMod.Core.Map;

/// <summary>A church with a single nave: a box with a gabled front.</summary>
public sealed class Hall
{
    private readonly MapMesh _mesh;
    private readonly Vector2 _corner, _along, _across;

    /// <param name="corner">The end of the front on the right of who looks at it.</param>
    /// <param name="along">From the front to the back.</param>
    public Hall(MapMesh mesh, Vector2 corner, Vector2 along, float width, float length, float eaves, float rise)
    {
        _mesh = mesh;
        _corner = corner;
        _along = Vector2.Normalize(along);
        _across = new Vector2(-_along.Y, _along.X);
        (Width, Length, Eaves, Rise) = (width, length, eaves, rise);
        Block = new List<Vector2> { P(0f, 0f), P(length, 0f), P(length, width), P(0f, width) };
    }

    public float Width { get; }
    public float Length { get; }
    public float Eaves { get; }
    public float Rise { get; }
    /// <summary>Right side, back, left side, front.</summary>
    public List<Vector2> Block { get; }

    public Facade Right => Facade.Over(_mesh, Block, 0);
    public Facade Left => Facade.Over(_mesh, Block, 2);
    public Facade Front => Facade.Over(_mesh, Block, 3);

    /// <param name="u">From the front backwards.</param>
    /// <param name="v">From the right side to the left one.</param>
    public Vector2 P(float u, float v) => _corner + _along * u + _across * v;

    public void Build(uint wall, uint front)
    {
        for (var i = 0; i < 4; i++)
        {
            Vector2 a = Block[i], b = Block[(i + 1) % 4];
            var color = i == 3 ? front : wall;
            var out_ = Ground(Outline.OutOf(Block, i));
            _mesh.Face(out_, color, true, Surface.Plain, Ground(a), Ground(b), Ground(b, Eaves), Ground(a, Eaves));
            if (i % 2 == 1) _mesh.Face(out_, color, Ground(a, Eaves), Ground(b, Eaves), Ground((a + b) / 2f, Eaves + Rise));
        }
        // The roof sticks out a little on every side.
        const float over = 0.35f, thick = 0.13f;
        float half = Width / 2f, drop = Rise * over / half, y = Eaves + 0.02f;
        foreach (var side in new[] { -1f, 1f })
        {
            Vector3 low0 = Ground(P(-over, half + side * (half + over)), y - drop), low1 = Ground(P(Length + over, half + side * (half + over)), y - drop);
            Vector3 high0 = Ground(P(-over, half), y + Rise), high1 = Ground(P(Length + over, half), y + Rise), up = Vector3.UnitY * thick;
            _mesh.Face(Vector3.UnitY, Paint.Tiles, low0 + up, low1 + up, high1 + up, high0 + up);
            _mesh.Face(-Vector3.UnitY, Paint.Shade(Paint.Beam, 0.8f), low0, low1, high1, high0);
            _mesh.Face(Ground(_across * side), Paint.Shade(Paint.Tiles, 0.85f), low0, low1, low1 + up, low0 + up);
            _mesh.Face(-Ground(_along), Paint.Shade(Paint.Tiles, 0.85f), low0, high0, high0 + up, low0 + up);
            _mesh.Face(Ground(_along), Paint.Shade(Paint.Tiles, 0.85f), low1, high1, high1 + up, low1 + up);
            _mesh.At(Detail.Near, () =>
            {
                var rows = (int)(Length / 0.55f);
                var wide = Ground(_along) * 0.09f;
                for (var r = 1; r < rows; r++)
                {
                    var t = r / (float)rows;
                    Vector3 p = Vector3.Lerp(low0, low1, t) + up * 1.25f, q = Vector3.Lerp(high0, high1, t) + up * 1.25f;
                    _mesh.Face(Vector3.UnitY, Paint.Shade(Paint.Tiles, r % 2 == 0 ? 0.88f : 1.08f), p - wide, p + wide, q + wide, q - wide);
                }
            });
        }
    }

    /// <summary>A round window with a frame and spokes.</summary>
    public static void Rose(Facade wall, float x, float y, float radius, uint frame)
    {
        var center = wall.Frame.At(x, y);
        Vector3 At(int k, float r, float z) => center + (wall.Frame.Right * MathF.Cos(k * MathF.PI / 8f) + wall.Frame.Up * MathF.Sin(k * MathF.PI / 8f)) * r + wall.Frame.Out * z;
        for (var i = 0; i < 16; i++)
        {
            wall.Mesh.Face(wall.Frame.Out, i % 2 == 0 ? frame : Paint.Shade(frame, 0.88f), At(i, radius, 0.1f), At(i + 1, radius, 0.1f), At(i + 1, radius * 1.28f, 0.1f), At(i, radius * 1.28f, 0.1f));
            wall.Mesh.Face(wall.Frame.Out, Paint.Glass, false, Surface.Window, center + wall.Frame.Out * 0.04f, At(i, radius, 0.04f), At(i + 1, radius, 0.04f));
            if (i % 4 == 0) wall.Mesh.Rod(center + wall.Frame.Out * 0.07f, At(i, radius, 0.07f), 0.025f, frame, 4);
        }
    }

    /// <summary>Steps, a frame and two panelled leaves.</summary>
    public static void Door(Facade wall, float x, float width, float height, uint frame, uint wood, int steps = 2)
    {
        for (var s = 0; s < steps; s++) wall.Slab(x - width / 2f - 0.7f + s * 0.2f, s * 0.14f, x + width / 2f + 0.7f - s * 0.2f, (s + 1) * 0.14f, 0.3f * (steps - s) + 0.15f, Paint.Shade(Paint.Stone, 0.98f + s * 0.05f), true);
        var floor = steps * 0.14f;
        wall.Band(Arch.Flat, x, floor, floor + height, width, 0.2f, 0.14f, frame);
        wall.Rect(x - width / 2f, floor, x + width / 2f, floor + height, 0.08f, wood);
        foreach (var side in new[] { -1f, 1f })
        for (var row = 0; row < 3; row++)
        {
            var center = x + side * width / 4f;
            wall.Slab(center - width * 0.19f, floor + height * (0.06f + row * 0.32f), center + width * 0.19f, floor + height * (0.32f + row * 0.32f), 0.03f, Paint.Shade(wood, 0.8f), from: 0.085f);
        }
    }

    /// <summary>A bar that climbs along a wall: the slope of a gable.</summary>
    public static void Slope(Facade wall, Vector2 a, Vector2 b, float high, float thick, uint color, float from = 0f)
    {
        var f = wall.Frame;
        Vector3 At(Vector2 p, float dy, float z) => f.At(p.X, p.Y + dy, z);
        wall.Mesh.Face(f.Out, color, At(a, 0f, from + thick), At(b, 0f, from + thick), At(b, high, from + thick), At(a, high, from + thick));
        wall.Mesh.Face(f.Up, color, At(a, high, from), At(b, high, from), At(b, high, from + thick), At(a, high, from + thick));
        wall.Mesh.Face(-f.Up, Paint.Shade(color, 0.85f), At(a, 0f, from), At(b, 0f, from), At(b, 0f, from + thick), At(a, 0f, from + thick));
    }

    /// <summary>A triangle over a door or on top of a front.</summary>
    public static void Pediment(Facade wall, float x, float y, float width, float rise, float thick, uint frame, uint inside)
    {
        wall.Slab(x - width / 2f, y, x + width / 2f, y + 0.13f, thick, frame);
        wall.Mesh.Face(wall.Frame.Out, inside, wall.Frame.At(x - width / 2f, y + 0.13f, thick * 0.4f), wall.Frame.At(x + width / 2f, y + 0.13f, thick * 0.4f), wall.Frame.At(x, y + rise, thick * 0.4f));
        foreach (var side in new[] { -1f, 1f }) Slope(wall, new Vector2(x + side * width / 2f, y + 0.1f), new Vector2(x, y + rise), 0.14f, thick, frame);
    }

    /// <summary>Corner stones, long and short in turn.</summary>
    public static void Quoins(Facade wall, float top, uint color, bool left = true, bool right = true)
    {
        var i = 0;
        for (var y = 0.1f; y < top - 0.3f; y += 0.36f, i++)
        {
            var w = i % 2 == 0 ? 0.55f : 0.34f;
            if (left) wall.Slab(0f, y, w, y + 0.33f, 0.05f, Paint.Shade(color, 0.94f + i % 3 * 0.04f));
            if (right) wall.Slab(wall.Width - w, y, wall.Width, y + 0.33f, 0.05f, Paint.Shade(color, 0.94f + (i + 1) % 3 * 0.04f));
        }
    }

    public static void ArchedWindow(Facade wall, float x, float bottom, float height, float width, uint frame, Arch arch = Arch.Round)
    {
        var springing = bottom + height - Facade.Rise(arch, width);
        wall.Band(arch, x, bottom, springing, width, 0.1f, 0.06f, frame);
        wall.Fill(arch, x, bottom, springing, width, 0.03f, Paint.Glass, Surface.Window);
    }

    public static void Cross(MapMesh mesh, Vector3 at, float size)
    {
        mesh.Rod(at, at + Vector3.UnitY * size, 0.03f, Paint.Iron, 4);
        mesh.Rod(at + new Vector3(0f, size * 0.68f, -size * 0.28f), at + new Vector3(0f, size * 0.68f, size * 0.28f), 0.03f, Paint.Iron, 4);
    }
}
