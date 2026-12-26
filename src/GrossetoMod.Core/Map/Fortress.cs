using System.Numerics;
using static GrossetoMod.Core.Map.Shapes;

namespace GrossetoMod.Core.Map;

/// <summary>
/// The citadel on its bastion: the Sienese keep, the wall with the Medici gate, the houses with the chapel
/// of Santa Barbara and the parade ground. Everything stands on the walls: draw it with the height of their top.
/// </summary>
public static class Fortress
{
    public const long KeepId = 485044160, HousesId = 485044161, ChapelId = 511851617;
    private const uint Black = 0x34383A;
    private const float WallHeight = 2.7f, WallThick = 0.5f;

    /// <summary>The inner wall of the citadel, in real metres; the gate opens in the longest stretch.</summary>
    private static readonly Vector2[] Citadel = { new(225.2f, 224f), new(235.4f, 228.8f), new(237.3f, 225.5f), new(252.3f, 198.3f), new(243.2f, 192.2f) };
    public static readonly Vector2 Gate = (Citadel[2] + Citadel[3]) / 2f * OldTown.Scale;
    /// <summary>From the gate towards the parade ground.</summary>
    public static readonly Vector2 GateInwards = Vector2.Normalize(new Vector2(Citadel[2].Y - Citadel[3].Y, Citadel[3].X - Citadel[2].X));

    public static bool Near(Vector2 p, float distance) => Streets.Distance(p, Citadel.Select(c => c * OldTown.Scale).ToList()) < distance || Vector2.Distance(p, Gate) < distance + 3f;

    /// <summary>A low, massive tower of stone under a covered terrace.</summary>
    public static void Keep(MapMesh mesh, IReadOnlyList<Vector2> outline)
    {
        const float stone = 5f, rail = 5.9f, eaves = 7.2f;
        TownHouse.Shell(mesh, outline, 0f, stone, Paint.WarmStone, true);
        TownHouse.Shell(mesh, outline, stone, rail, Paint.Brick, true);
        TownHouse.Cap(mesh, outline, rail, Paint.OldDarkBrick, true);
        TownHouse.Shell(mesh, Outline.Moved(outline, _ => -0.7f) ?? outline, rail, eaves, Paint.DarkWood, false);
        TownHouse.TiledRoof(mesh, outline, eaves, Paint.Tiles, Paint.Beam, _ => true, 0.4f, 0.35f);

        var sides = Enumerable.Range(0, outline.Count).Select(i => Facade.Over(mesh, outline, i)).ToList();
        foreach (var wall in sides)
        {
            mesh.At(Detail.Near, () => Cathedral.Rubble(wall, stone));
            wall.Slab(0f, stone - 0.06f, wall.Width, stone + 0.1f, 0.09f, Paint.Stone);
            wall.Slab(0f, rail - 0.1f, wall.Width, rail, 0.08f, Paint.WarmStone);
            var bays = Math.Max(1, (int)MathF.Round(wall.Width / 2.1f));
            for (var i = 0; i <= bays; i++)
            {
                var x = Math.Clamp(wall.Width * i / bays, 0.24f, wall.Width - 0.24f);
                mesh.Box(wall.Frame, x - 0.24f, rail, -0.48f, x + 0.24f, eaves, 0f, Paint.Brick);
            }
            if (wall.Width < 3f) continue;
            foreach (var t in new[] { 0.2f, 0.8f })
            {
                wall.Slab(wall.Width * t - 0.35f, 3.3f, wall.Width * t + 0.35f, 4.2f, 0.09f, Paint.Stone);
                wall.Rect(wall.Width * t - 0.24f, 3.4f, wall.Width * t + 0.24f, 4.1f, 0.1f, Paint.Glass, Surface.Window);
            }
        }
        // The old gate of Santa Lucia looks out of the town: a pointed arch over a low round one, in white and black.
        var wide = sides.Where(s => s.Width > 3f).ToList();
        DoubleArch(wide.MaxBy(s => s.Frame.Out.Z)!, true);
        DoubleArch(wide.MinBy(s => s.Frame.Out.Z)!, false);
    }

    private static void DoubleArch(Facade wall, bool shield)
    {
        var x = wall.Width / 2f;
        wall.Fill(Arch.Pointed, x, 0f, 1.75f, 2.1f, 0.09f, Paint.Stone);
        wall.Band(Arch.Pointed, x, 0f, 1.75f, 2.1f, 0.3f, 0.16f, Paint.Marble, Black);
        wall.Fill(Arch.Round, x, 0f, 1.15f, 1.7f, 0.11f, Paint.DarkWood);
        wall.Band(Arch.Round, x, 0f, 1.15f, 1.7f, 0.18f, 0.14f, Paint.Shade(Paint.WarmStone, 1.1f), Paint.WarmStone);
        wall.Rect(x - 0.02f, 0f, x + 0.02f, 1.95f, 0.12f, Black);
        if (!shield) return;
        // The arms of Siena: white above, black below.
        wall.Slab(x - 0.42f, 3.95f, x + 0.42f, 4.85f, 0.1f, Paint.Stone);
        wall.Rect(x - 0.34f, 4.4f, x + 0.34f, 4.78f, 0.11f, Paint.White);
        wall.Rect(x - 0.34f, 4.02f, x + 0.34f, 4.4f, 0.11f, Black);
    }

    /// <summary>The chapel at the end of the row of houses.</summary>
    public static void Chapel(MapMesh mesh)
    {
        var hall = new Hall(mesh, new Vector2(281.4f, 236.9f) * OldTown.Scale, new Vector2(-2.2f, 13.4f), 5.35f * OldTown.Scale, 13.5f * OldTown.Scale, 4.3f, 0.9f);
        hall.Build(Paint.Ochre, Paint.Ochre);
        var front = hall.Front;
        Hall.Door(front, front.Width / 2f, 1f, 2.1f, Paint.WarmStone, Paint.DarkWood, 1);
        Hall.Rose(front, front.Width / 2f, 3.55f, 0.36f, Paint.WarmStone);
        front.Slab(0f, 0f, front.Width, 0.35f, 0.06f, Paint.Stone);
        Hall.Cross(mesh, Ground(hall.P(0f, hall.Width / 2f), 5.3f), 0.6f);
    }

    public static readonly HouseStyle Houses = new() { Wall = Paint.Ochre, Shutter = 0, UpperFloors = 1, GroundHeight = 3f, FloorHeight = 2.4f, BayWidth = 3.2f, Shops = false, Lamp = true };

    /// <summary>Bricks laid around the well, with rays of grey stone.</summary>
    public static void ParadeGround(MapMesh mesh, IReadOnlyList<Vector2> outline, Vector2 well)
    {
        TownHouse.Cap(mesh, outline, 0.02f, Paint.Shade(Paint.OldBrick, 1.05f), true);
        for (var i = 0; i < 8; i++)
        {
            var f = Frame.Standing(Ground(well, 0.026f), i * 45f + 22.5f);
            var end = 1.5f;
            while (end < 9f && Outline.Contains(outline, well + new Vector2(f.Out.X, f.Out.Z) * (end + 0.3f))) end += 0.3f;
            mesh.Face(Vector3.UnitY, Paint.Stone, f.At(-0.14f, 0f, 1.4f), f.At(0.14f, 0f, 1.4f), f.At(0.14f, 0f, end), f.At(-0.14f, 0f, end));
        }
        for (var i = 0; i < 24; i++)
        {
            Vector3 At(int k, float r) => Ground(well + new Vector2(MathF.Cos(k * MathF.PI / 12f), MathF.Sin(k * MathF.PI / 12f)) * r, 0.03f);
            mesh.Face(Vector3.UnitY, Paint.Stone, At(i, 3.6f), At(i + 1, 3.6f), At(i + 1, 3.85f), At(i, 3.85f));
        }
    }

    public static void Walls(MapMesh mesh)
    {
        for (var i = 0; i + 1 < Citadel.Length; i++)
        {
            Vector2 a = Citadel[i] * OldTown.Scale, b = Citadel[i + 1] * OldTown.Scale, along = Vector2.Normalize(b - a);
            var wall = new Facade(mesh, new Frame(Ground(a), Ground(along), Vector3.UnitY, Ground(new Vector2(along.Y, -along.X))), (b - a).Length());
            if (i != 2) { Piece(wall, 0f, wall.Width); continue; }
            const float half = 2f, top = 4.2f, opening = 2.5f, springing = 1.8f;
            var x = wall.Width / 2f;
            Piece(wall, 0f, x - half);
            Piece(wall, x + half, wall.Width);
            wall.Archway(Arch.Round, x - half, x + half, top, opening, springing, 0.9f, Paint.OldBrick, Paint.OldDarkBrick);
            wall.Band(Arch.Round, x, 0f, springing, opening, 0.28f, 0.12f, Paint.WarmStone, Paint.Shade(Paint.WarmStone, 0.9f));
            wall.Slab(x - half - 0.08f, top, x + half + 0.08f, top + 0.18f, 1.06f, Paint.WarmStone, from: -0.98f);
            // The balls of the Medici.
            var arms = wall.Frame.Moved(x, 3.42f, 0.02f);
            mesh.Turned(new Frame(arms.Origin, arms.Right, arms.Out, -arms.Up), Paint.Marble, 10, false, new Ring(0f, 0.42f, 0.5f), new Ring(0.1f, 0.34f, 0.42f));
            for (var k = 0; k < 6; k++)
            {
                var angle = k * MathF.PI / 3f + MathF.PI / 2f;
                mesh.Turned(arms.Moved(MathF.Cos(angle) * 0.22f, MathF.Sin(angle) * 0.27f - 0.07f, 0.1f), k == 0 ? 0x3B5E8Cu : 0xA83A32u, 6, false, new Ring(0f, 0.05f, 0.05f), new Ring(0.07f, 0.08f, 0.08f), new Ring(0.14f, 0.05f, 0.05f));
            }
            mesh.At(Detail.Near, () => { foreach (var side in new[] { -1f, 1f }) TownHouse.Lantern(wall, x + side * 1.75f, 2.2f); });
        }
    }

    private static void Piece(Facade wall, float x0, float x1)
    {
        wall.Mesh.Box(wall.Frame, x0, 0f, -WallThick, x1, WallHeight, 0f, Paint.OldBrick, true);
        wall.Slab(x0 - 0.05f, WallHeight, x1 + 0.05f, WallHeight + 0.12f, WallThick + 0.16f, Paint.WarmStone, from: -WallThick - 0.08f);
        wall.Bricks(x0, x1, 0.1f, WallHeight, Paint.OldBrick);
    }
}
