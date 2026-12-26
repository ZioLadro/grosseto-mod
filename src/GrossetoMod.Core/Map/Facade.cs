using System.Numerics;

namespace GrossetoMod.Core.Map;

public enum Arch { Flat, Round, Pointed }

/// <summary>Drawing on a wall: x to the right, y up, both in metres from the bottom left corner seen from the street.</summary>
public sealed class Facade
{
    private const int ArchSteps = 10;

    public Facade(MapMesh mesh, Frame frame, float width)
    {
        Mesh = mesh;
        Frame = frame;
        Width = width;
    }

    /// <summary>The wall over the edge of an outline.</summary>
    public static Facade Over(MapMesh mesh, IReadOnlyList<Vector2> outline, int edge)
    {
        Vector2 a = outline[edge], b = outline[(edge + 1) % outline.Count];
        var along = Vector2.Normalize(b - a);
        return new Facade(mesh, new Frame(Shapes.Ground(a), Shapes.Ground(along), Vector3.UnitY, Shapes.Ground(Outline.OutOf(outline, edge))), (b - a).Length());
    }

    public MapMesh Mesh { get; }
    public Frame Frame { get; }
    public float Width { get; }

    public void Slab(float x0, float y0, float x1, float y1, float thick, uint color, bool solid = false, float from = 0f) =>
        Mesh.Box(Frame, x0, y0, from, x1, y1, from + thick, color, solid, from > 0f);

    public void Rect(float x0, float y0, float x1, float y1, float z, uint color, Surface surface = Surface.Plain) =>
        Mesh.Face(Frame.Out, color, false, surface, Frame.At(x0, y0, z), Frame.At(x1, y0, z), Frame.At(x1, y1, z), Frame.At(x0, y1, z));

    /// <summary>Height of an arch above its springing line.</summary>
    public static float Rise(Arch arch, float width) => arch switch { Arch.Round => width / 2f, Arch.Pointed => width * 0.8f, _ => 0f };

    /// <summary>Points of an arch from left to right.</summary>
    private static List<Vector2> Curve(Arch arch, float center, float springing, float width)
    {
        var points = new List<Vector2>();
        if (arch == Arch.Flat) return new List<Vector2> { new(center - width / 2f, springing), new(center + width / 2f, springing) };
        for (var i = 0; i <= ArchSteps; i++)
        {
            var t = i / (float)ArchSteps;
            if (arch == Arch.Round)
            {
                var angle = MathF.PI * (1f - t);
                points.Add(new Vector2(center + MathF.Cos(angle) * width / 2f, springing + MathF.Sin(angle) * width / 2f));
            }
            else
            {
                // Two arcs, each centred on the opposite springing point.
                var half = t <= 0.5f ? t * 2f : (1f - t) * 2f;
                var angle = half * MathF.PI / 3f;
                var x = width / 2f - (1f - MathF.Cos(angle)) * width;
                points.Add(new Vector2(center + (t <= 0.5f ? -x : x), springing + MathF.Sin(angle) * Rise(arch, width) / 0.866f));
            }
        }
        return points;
    }

    /// <summary>A filled opening (glass, a door): a rectangle with an arch on top.</summary>
    public void Fill(Arch arch, float center, float bottom, float springing, float width, float z, uint color, Surface surface = Surface.Plain)
    {
        var points = Curve(arch, center, springing, width);
        points.Add(new Vector2(center + width / 2f, bottom));
        points.Add(new Vector2(center - width / 2f, bottom));
        Mesh.Face(Frame.Out, color, false, surface, points.Select(p => Frame.At(p.X, p.Y, z)).ToArray());
    }

    /// <summary>A raised band around an opening.</summary>
    /// <param name="colors">Taken in turn by the stones of the arch.</param>
    public void Band(Arch arch, float center, float bottom, float springing, float width, float band, float thick, params uint[] colors)
    {
        List<Vector2> inner = Curve(arch, center, springing, width), outer = Curve(arch, center, springing, width + band * 2f);
        for (var i = 0; i + 1 < inner.Count; i++)
        {
            var color = colors[i % colors.Length];
            Vector2 a = inner[i], b = inner[i + 1], c = outer[i + 1], d = outer[i];
            if (arch == Arch.Flat) (c, d) = (c + new Vector2(0f, band), d + new Vector2(0f, band));
            Mesh.Face(Frame.Out, color, At(a, thick), At(b, thick), At(c, thick), At(d, thick));
            Mesh.Face(Up(d, c, true), color, At(d, 0f), At(c, 0f), At(c, thick), At(d, thick));
            Mesh.Face(Up(a, b, false), color, At(a, 0f), At(b, 0f), At(b, thick), At(a, thick));
        }
        if (springing <= bottom) return;
        Slab(center - width / 2f - band, bottom, center - width / 2f, springing, thick, colors[0]);
        Slab(center + width / 2f, bottom, center + width / 2f + band, springing, thick, colors[0]);
    }

    /// <summary>A thick wall with one opening that can be walked through.</summary>
    public void Archway(Arch arch, float x0, float x1, float top, float opening, float springing, float thick, uint color, uint inside)
    {
        var center = (x0 + x1) / 2f;
        var curve = Curve(arch, center, springing, opening);
        foreach (var (z, side) in new[] { (0f, 1f), (-thick, -1f) })
        {
            void Front(params Vector2[] corners) => Mesh.Face(Frame.Out * side, z == 0f ? color : inside, corners.Select(c => At(c, z)).ToArray());
            Front(new(x0, 0f), new(curve[0].X, 0f), new(curve[0].X, top), new(x0, top));
            Front(new(curve[^1].X, 0f), new(x1, 0f), new(x1, top), new(curve[^1].X, top));
            for (var i = 0; i + 1 < curve.Count; i++) Front(curve[i], curve[i + 1], new(curve[i + 1].X, top), new(curve[i].X, top));
        }
        for (var i = 0; i + 1 < curve.Count; i++)
            Mesh.Face(-Up(curve[i], curve[i + 1], true), inside, At(curve[i], 0f), At(curve[i + 1], 0f), At(curve[i + 1], -thick), At(curve[i], -thick));
        foreach (var (x, side) in new[] { (curve[0].X, 1f), (curve[^1].X, -1f) })
            Mesh.Face(Frame.Right * side, inside, Frame.At(x, 0f), Frame.At(x, springing), Frame.At(x, springing, -thick), Frame.At(x, 0f, -thick));
        foreach (var (x, side) in new[] { (x0, -1f), (x1, 1f) })
            Mesh.Face(Frame.Right * side, inside, Frame.At(x, 0f), Frame.At(x, top), Frame.At(x, top, -thick), Frame.At(x, 0f, -thick));

        // The player only bumps into the pillars and what is above the arch.
        Block(x0, 0f, curve[0].X, top, thick);
        Block(curve[^1].X, 0f, x1, top, thick);
        Block(curve[0].X, springing + Rise(arch, opening) * 0.8f, curve[^1].X, top, thick);
    }

    /// <summary>Single bricks of another shade, seen only from nearby.</summary>
    public void Bricks(float x0, float x1, float y0, float y1, uint color, float perSquareMetre = 2.6f) => Mesh.At(Detail.Near, () =>
    {
        var random = new Random(17);
        for (var i = 0; i < (x1 - x0) * (y1 - y0) * perSquareMetre; i++)
        {
            float x = x0 + (float)random.NextDouble() * Math.Max(0f, x1 - x0 - 0.36f), y = y0 + random.Next((int)((y1 - y0) / 0.11f)) * 0.11f;
            Rect(x, y, x + 0.34f, y + 0.07f, 0.012f, Paint.Shade(color, random.Next(2) == 0 ? 0.84f : 1.1f));
        }
    });

    /// <summary>Rectangular teeth on top of a wall.</summary>
    public void Battlements(float y, float height, float thick, uint color, float tooth = 0.55f)
    {
        var teeth = Math.Max(1, (int)MathF.Round((Width / tooth + 1f) / 2f));
        var step = Width / (teeth * 2 - 1);
        for (var i = 0; i < teeth; i++) Mesh.Box(Frame, step * i * 2, y, -thick, step * (i * 2 + 1), y + height, 0f, color);
    }

    /// <summary>A row of small blocks under a cornice.</summary>
    public void Brackets(float y, float height, float thick, float step, uint color)
    {
        var count = Math.Max(1, (int)(Width / step));
        for (var i = 0; i < count; i++)
        {
            var x = Width * (i + 0.5f) / count;
            Slab(x - step * 0.22f, y, x + step * 0.22f, y + height, thick, color);
        }
    }

    private Vector3 At(Vector2 p, float z) => Frame.At(p.X, p.Y, z);

    private Vector3 Up(Vector2 a, Vector2 b, bool above)
    {
        var d = b - a;
        return (Frame.Right * -d.Y + Frame.Up * d.X) * (above ? 1f : -1f);
    }

    private void Block(float x0, float y0, float x1, float y1, float thick)
    {
        // A throwaway mesh, so only the solid part is kept.
        var shape = new MapMesh();
        shape.Box(Frame, x0, y0, -thick, x1, y1, 0f, 0, true);
        for (var i = 0; i < shape.Solid.Count; i += 3) Mesh.Block(shape.Solid[i], shape.Solid[i + 1], shape.Solid[i + 2]);
    }
}
