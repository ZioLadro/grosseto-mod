using System.Numerics;
using static GrossetoMod.Core.Map.Shapes;

namespace GrossetoMod.Core.Map;

/// <summary>The Maremma around the town: fields, hay, farms with their cypresses, and hills that close the horizon.</summary>
public static class Country
{
    /// <summary>Half the side of the flat land. Hills begin behind it.</summary>
    public const float Fields = 420f;
    private const float Foot = 430f, Ridge = 1000f, End = 1300f;
    private const float Tile = 60f, Level = -0.05f;

    private static readonly uint[] Crops = { Paint.Wheat, Paint.Ploughed, Paint.Clover, Paint.Stubble, Paint.Clover, Paint.Vines };

    /// <summary>Height of the land far from the walls.</summary>
    public static float Height(Vector2 p)
    {
        var far = p.Length();
        if (far < Foot) return Level - 0.4f;
        var angle = MathF.Atan2(p.Y, p.X);
        // Low towards the sea, in the south-west; high towards the inland.
        var inland = 0.62f + 0.38f * MathF.Cos(angle - 0.7f);
        var shape = 0.55f + 0.2f * MathF.Sin(angle * 3f + 1f) + 0.13f * MathF.Sin(angle * 7f + far * 0.004f) + 0.12f * MathF.Sin(angle * 13f - far * 0.007f);
        var rise = Math.Clamp((far - Foot) / (Ridge - Foot), 0f, 1f);
        return Level - 0.4f + rise * rise * (3f - 2f * rise) * 125f * inland * shape;
    }

    /// <param name="near">What the player can reach, and a little more: plain grass.</param>
    public static void Build(MapMesh mesh, IReadOnlyList<Vector2> near)
    {
        var random = new Random(1335);
        // In tiles: physics does not like huge triangles.
        for (var x = -Fields; x < Fields; x += Tile)
        for (var z = -Fields; z < Fields; z += Tile)
        {
            void Piece(float x0, float z0, float x1, float z1, uint color) =>
                mesh.Face(Vector3.UnitY, color, true, Surface.Plain, new Vector3(x0, Level, z0), new Vector3(x1, Level, z0), new Vector3(x1, Level, z1), new Vector3(x0, Level, z1));
            var close = Enumerable.Range(0, 49).Any(i => Outline.Contains(near, new Vector2(x + i % 7 * Tile / 6f, z + i / 7 * Tile / 6f))) || Outline.Contains(new[] { new Vector2(x, z), new(x + Tile, z), new(x + Tile, z + Tile), new(x, z + Tile) }, near[0]);
            if (close) { Piece(x, z, x + Tile, z + Tile, Paint.Field); continue; }
            var cut = Tile * (0.35f + 0.3f * (float)random.NextDouble());
            uint one = Crops[random.Next(Crops.Length)], two = Crops[random.Next(Crops.Length)];
            if (random.Next(2) == 0) { Piece(x, z, x + cut, z + Tile, one); Piece(x + cut, z, x + Tile, z + Tile, two); }
            else { Piece(x, z, x + Tile, z + cut, one); Piece(x, z + cut, x + Tile, z + Tile, two); }
        }
        Hills(mesh);
    }

    private static void Hills(MapMesh mesh)
    {
        const int sides = 120, rings = 13;
        Vector3 At(int side, int ring)
        {
            var angle = side * 2f * MathF.PI / sides;
            var p = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (Foot - 20f + (End - Foot + 20f) * ring / rings);
            return Ground(p, Height(p));
        }
        for (var side = 0; side < sides; side++)
        for (var ring = 0; ring < rings; ring++)
        {
            Vector3 a = At(side, ring), b = At(side + 1, ring), c = At(side + 1, ring + 1), d = At(side, ring + 1);
            // Patches a few faces wide: woods above, crops below.
            var patch = new Random(side / 3 * 31 + ring / 2 * 977 + 5).Next(100);
            var high = (a.Y + c.Y) / 2f;
            var color = high > 42f || patch < 30 ? patch % 2 == 0 ? Paint.Woods : Paint.Scrub : Crops[patch % Crops.Length];
            mesh.Face(Vector3.UnitY, color, a, b, c);
            mesh.Face(Vector3.UnitY, color, a, c, d);
        }
    }

    /// <summary>What grows and stands out there. Only to be looked at.</summary>
    public static void Furnish(MapMesh mesh, MapLayout layout, IReadOnlyList<Vector2> near, Lots lots)
    {
        var random = new Random(1766);
        float Next(float from, float to) => from + (to - from) * (float)random.NextDouble();
        float Land(Vector2 p) => Math.Max(Level, Height(p));
        bool Free(Vector2 p, float room) => !Outline.Contains(near, p) && !lots.Near(p, room) && !layout.Streets.Any(s => Vector2.Distance(p, s.Line[0]) < 150f && Streets.Distance(p, s.Line) < s.Width / 2f + 1.5f);

        // Farms, each with its row of cypresses.
        for (var i = 0; i < 16; i++)
        {
            var angle = i * 2f * MathF.PI / 16f + Next(-0.15f, 0.15f);
            var at = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * Next(330f, 760f);
            if (!Free(at, 14f)) continue;
            Vector2 across = new(MathF.Cos(angle * 5f), MathF.Sin(angle * 5f)), deep = new(-across.Y, across.X);
            float half = Next(6f, 9f), side = Next(4f, 5f);
            mesh.Rise = Land(at) - 0.6f;
            TownHouse.Build(mesh, new[] { at - across * half - deep * side, at + across * half - deep * side, at + across * half + deep * side, at - across * half + deep * side }, new HouseStyle
            {
                Wall = i % 3 == 0 ? Paint.Ochre : i % 3 == 1 ? Paint.WarmStone : Paint.Peach, UpperFloors = 1, Shutter = Paint.BrownShutter, FloorHeight = 2.7f, GroundHeight = 3f,
            }, 7000 + i, _ => Side.Street);
            mesh.Rise = 0f;
            for (var k = 0; k < 9; k++)
            {
                var tree = at + across * (half + 5f + k * 6.5f) + deep * Next(-0.5f, 0.5f);
                if (Free(tree, 2f)) Furniture.FarCypress(mesh, Ground(tree, Land(tree) - 0.2f), Next(8.5f, 11f), random);
            }
        }
        // Single trees in the fields, thicker on the hills.
        for (var i = 0; i < 900; i++)
        {
            var angle = Next(0f, 2f * MathF.PI);
            var at = new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (i % 3 == 0 ? Next(230f, Foot) : Next(Foot, 900f));
            // In groups: a slow wave says where.
            if (MathF.Sin(at.X * 0.021f) + MathF.Sin(at.Y * 0.027f + 1f) < 0.15f || !Free(at, 5f)) continue;
            var size = Next(5f, 9f);
            mesh.Grow(Plant.Leaves, Ground(at, Land(at) - 0.3f), new Vector3(size, size * Next(0.75f, 0.95f), size), Next(0f, 360f));
        }
        // Round bales of hay.
        for (var i = 0; i < 90; i++)
        {
            var at = new Vector2(Next(-Fields, Fields), Next(-Fields, Fields)) * 0.95f;
            if (!Free(at, 3f)) continue;
            var turn = Next(0f, MathF.PI);
            Vector3 along = new(MathF.Cos(turn), 0f, MathF.Sin(turn)), up = Vector3.Cross(along, Vector3.UnitY);
            mesh.Turned(new Frame(Ground(at, Level + 0.75f) - along * 0.6f, up, along, Vector3.UnitY), Paint.Hay, 10, false, new Ring(0f, 0.75f, 0.75f), new Ring(1.2f, 0.75f, 0.75f));
        }
    }
}
