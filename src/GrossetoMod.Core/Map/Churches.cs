using System.Numerics;
using static GrossetoMod.Core.Map.Shapes;

namespace GrossetoMod.Core.Map;

/// <summary>The churches outside the main square. Corners come from the real plan, in real metres; heights are ours.</summary>
public static class Churches
{
    public const long SanFrancescoId = 253390129, CloisterId = 485237073, MisericordiaId = 185611809, SanPietroId = 485044177, ClarisseId = 485044165;

    private static Vector2 Real(float x, float y) => new Vector2(x, y) * OldTown.Scale;

    /// <summary>Brick on a stone base, a round window, and a wooden canopy over the painted door.</summary>
    public static void SanFrancesco(MapMesh mesh)
    {
        const float eaves = 8.2f, rise = 1.9f, choirTop = 6.4f;
        var hall = new Hall(mesh, Real(33.1f, 265.6f), Real(27.7f, 3.2f), 14f * OldTown.Scale, 27.8f * OldTown.Scale, eaves, rise);
        hall.Build(Paint.ChurchBrick, Paint.ChurchBrick);
        var front = hall.Front;
        var middle = front.Width / 2f;
        StoneBase(front, 2.3f, 11);
        front.Bricks(0f, front.Width, 2.35f, eaves, Paint.ChurchBrick);
        Hall.Quoins(front, eaves, Paint.Shade(Paint.ChurchBrick, 1.1f));
        Hall.Rose(front, middle, 6.6f, 0.75f, Paint.WarmStone);
        Hall.Door(front, middle, 1.5f, 2.5f, Paint.WarmStone, Paint.DarkWood);
        // The fresco in the lunette: gold sky, the Virgin between two saints.
        front.Band(Arch.Round, middle, 2.98f, 2.98f, 1.5f, 0.2f, 0.12f, Paint.WarmStone, Paint.ChurchBrick);
        front.Fill(Arch.Round, middle, 2.98f, 2.98f, 1.5f, 0.06f, 0xD9B25F);
        foreach (var (x, height, color) in new[] { (0f, 0.52f, 0x3E5C8A), (-0.4f, 0.4f, 0x6E4F38), (0.4f, 0.4f, 0x8A4A3A) })
        {
            front.Rect(middle + x - 0.13f, 2.98f, middle + x + 0.13f, 2.98f + height * 0.7f, 0.07f, (uint)color);
            front.Fill(Arch.Round, middle + x, 2.98f + height * 0.7f, 2.98f + height * 0.8f, 0.17f, 0.075f, 0xE8C3A0);
        }
        // The canopy.
        const float deep = 0.95f;
        foreach (var side in new[] { -1f, 1f })
        {
            Vector2 low = new(middle + side * 1.35f, 3.65f), high = new(middle, 4.55f);
            Hall.Slope(front, low, high, 0.09f, deep, Paint.Tiles);
            Hall.Slope(front, low - new Vector2(0f, 0.1f), high - new Vector2(0f, 0.1f), 0.1f, 0.1f, Paint.DarkWood, deep - 0.1f);
            mesh.Rod(front.Frame.At(middle + side * 1.12f, 2.85f, 0.04f), front.Frame.At(middle + side * 1.12f, 3.68f, deep - 0.12f), 0.06f, Paint.DarkWood, 4);
            mesh.Rod(front.Frame.At(middle + side * 1.12f, 3.68f, 0f), front.Frame.At(middle + side * 1.12f, 3.68f, deep - 0.05f), 0.06f, Paint.DarkWood, 4);
        }
        mesh.At(Detail.Near, () => TownHouse.Lantern(front, 0.9f, 2.9f));
        Hall.Cross(mesh, Ground(hall.P(0f, hall.Width / 2f), eaves + rise + 0.1f), 0.9f);

        foreach (var side in new[] { hall.Right, hall.Left })
        {
            for (var i = 0; i < 4; i++) Hall.ArchedWindow(side, side.Width * (i + 0.5f) / 4f, 4.3f, 2.6f, 0.65f, Paint.WarmStone, Arch.Pointed);
            side.Brackets(eaves - 0.45f, 0.2f, 0.1f, 0.4f, Paint.DarkBrick);
            StoneBase(side, 1.4f, 12);
            side.Bricks(0f, side.Width, 1.45f, eaves, Paint.ChurchBrick, 1.6f);
        }

        List<Vector2> choir = new() { Real(62.9f, 260.9f), Real(75.1f, 263.9f), Real(72f, 280.9f), Real(71.5f, 284.3f), Real(59.2f, 282.7f), Real(60.8f, 268.8f) };
        TownHouse.Shell(mesh, choir, 0f, choirTop, Paint.Shade(Paint.ChurchBrick, 0.96f), true);
        TownHouse.TiledRoof(mesh, choir, choirTop, Paint.Tiles, Paint.DarkBrick, i => i != 4, 0.3f, 0.4f);
        foreach (var i in new[] { 0, 1, 3, 5 })
            if (Facade.Over(mesh, choir, i) is var wall) wall.Bricks(0f, wall.Width, 0f, choirTop, Paint.ChurchBrick, 1.6f);
        var back = Facade.Over(mesh, choir, 1);
        foreach (var t in new[] { 0.3f, 0.7f }) Hall.ArchedWindow(back, back.Width * t, 2.6f, 2.4f, 0.7f, Paint.WarmStone, Arch.Pointed);

        List<Vector2> tower = new() { hall.P(17.4f, -3.7f), hall.P(20.2f, -3.7f), hall.P(20.2f, -0.9f), hall.P(17.4f, -0.9f) };
        BellTower(mesh, tower, 6f, 14f, Paint.ChurchBrick, Paint.ChurchBrick, 4.6f);
    }

    /// <summary>The cloister behind the arch at the left of the church, with the well in the middle.</summary>
    public static void Cloister(MapMesh mesh, MapLayout.Lot lot, Func<Vector2, Side> looksOnto)
    {
        // The real way in is indoors: here the corner next to the church becomes an open passage.
        var outline = new List<Vector2>();
        foreach (var p in lot.Outline)
        {
            var real = p / OldTown.Scale;
            if (Vector2.Distance(real, new Vector2(24.78f, 280.59f)) < 0.5f) outline.Add(Real(24.32f, 286.3f));
            else if (Vector2.Distance(real, new Vector2(38.26f, 282.34f)) < 0.5f) outline.Add(Real(37.82f, 287.4f));
            else if (Vector2.Distance(real, new Vector2(31.21f, 281.43f)) >= 0.5f) outline.Add(p);
        }
        var style = new HouseStyle { Wall = Paint.OldBrick, Trim = Paint.Shade(Paint.OldBrick, 1.15f), Shutter = 0, UpperFloors = 1, GroundHeight = 3.7f, FloorHeight = 2.8f, Shops = false };
        // The plan still has a building where the passage is.
        Side Onto(Vector2 p) => Outline.Contains(lot.Outline, p) && !Outline.Contains(outline, p) ? Side.Street : looksOnto(p);
        TownHouse.Build(mesh, outline, style, lot.Id, Onto);

        List<Vector2> floor = new() { Real(24.9f, 280.9f), Real(31.4f, 279.9f), Real(59.2f, 282.9f), Real(56.46f, 301.34f), Real(54.81f, 312.56f), Real(35.95f, 310.61f), Real(36.94f, 298.46f), Real(37.82f, 287.4f), Real(24.32f, 286.3f) };
        TownHouse.Cap(mesh, floor, 0.03f, Paint.Shade(Paint.OldBrick, 1.02f), true);

        Vector2 north = Real(31.1f, 286.9f), south = Real(31.45f, 279.6f);
        var along = Vector2.Normalize(south - north);
        var arch = new Facade(mesh, new Frame(Ground(north), Ground(along), Vector3.UnitY, Ground(new Vector2(along.Y, -along.X))), (south - north).Length());
        arch.Archway(Arch.Round, 0f, arch.Width, 4.1f, 2.4f, 1.9f, 0.45f, Paint.OldBrick, Paint.OldDarkBrick);
        arch.Band(Arch.Round, arch.Width / 2f, 0f, 1.9f, 2.4f, 0.22f, 0.07f, Paint.WarmStone, Paint.ChurchBrick);
        arch.Slab(-0.05f, 4.1f, arch.Width + 0.05f, 4.25f, 0.6f, Paint.Tiles, from: -0.52f);

        List<Vector2> court = new() { Real(38.26f, 282.34f), Real(59.21f, 282.7f), Real(56.46f, 301.34f), Real(54.81f, 312.56f), Real(35.95f, 310.61f), Real(36.94f, 298.46f) };
        var inner = Outline.Moved(court, i => i == 0 ? 0f : -2f) ?? throw new InvalidOperationException("no room for the cloister");
        for (var i = 1; i < court.Count; i++)
        {
            var next = (i + 1) % court.Count;
            Vector3 a = Ground(court[i], 3.45f), b = Ground(court[next], 3.45f), c = Ground(inner[next], 2.8f), d = Ground(inner[i], 2.8f);
            mesh.Face(Vector3.UnitY, Paint.Tiles, a, b, c, d);
            mesh.Face(-Vector3.UnitY, Paint.Beam, a - Vector3.UnitY * 0.1f, b - Vector3.UnitY * 0.1f, c - Vector3.UnitY * 0.1f, d - Vector3.UnitY * 0.1f);
            Vector2 from = inner[i], to = inner[next], way = Vector2.Normalize(to - from);
            var f = new Frame(Ground(from), Ground(way), Vector3.UnitY, Ground(new Vector2(-way.Y, way.X)));
            var length = (to - from).Length();
            mesh.Box(f, 0f, 2.5f, -0.12f, length, 2.82f, 0.12f, Paint.Beam);
            var bays = Math.Max(1, (int)MathF.Round(length / 2.3f));
            for (var k = i == 1 ? 0 : 1; k <= bays; k++)
            {
                var x = Math.Clamp(length * k / bays, 0.17f, length - 0.17f);
                mesh.Box(f, x - 0.17f, 0f, -0.17f, x + 0.17f, 2.5f, 0.17f, Paint.ChurchBrick, true);
                mesh.Box(f, x - 0.23f, 2.32f, -0.23f, x + 0.23f, 2.5f, 0.23f, Paint.WarmStone);
            }
        }
    }

    /// <summary>San Giovanni, church of the Misericordia: two orders of pilasters and broken gables.</summary>
    public static void Misericordia(MapMesh mesh)
    {
        const float low = 4.5f, high = 7.3f;
        var hall = new Hall(mesh, Real(127.67f, 119.95f), Real(17.29f, 5.93f), 9.8f * OldTown.Scale, 19.3f * OldTown.Scale, 5.3f, 1.1f);
        hall.Build(Paint.PaleYellow, Paint.PaleYellow);
        var front = hall.Front;
        float w = front.Width, left = w * 0.25f, right = w * 0.75f, middle = w / 2f;
        front.Slab(0f, 0f, w, low, 0.3f, Paint.PaleYellow, true);
        front.Slab(left, low, right, high, 0.3f, Paint.PaleYellow, from: 0.001f);
        var wall = new Facade(mesh, front.Frame.Moved(0f, 0f, 0.3f), w);
        wall.Slab(0f, 0f, w, 0.7f, 0.08f, Paint.WarmStone);
        foreach (var x in new[] { 0.22f, left, right, w - 0.22f })
        {
            wall.Slab(x - 0.18f, 0.7f, x + 0.18f, low - 0.3f, 0.1f, Paint.White);
            wall.Slab(x - 0.25f, low - 0.45f, x + 0.25f, low - 0.28f, 0.16f, Paint.White);
        }
        wall.Slab(-0.06f, low - 0.28f, w + 0.06f, low, 0.22f, Paint.White);
        foreach (var x in new[] { left + 0.2f, right - 0.2f }) wall.Slab(x - 0.16f, low, x + 0.16f, high - 0.2f, 0.1f, Paint.White);
        Hall.Door(wall, middle, 1.35f, 2.5f, Paint.WarmStone, Paint.Wood);
        Hall.Pediment(wall, middle, 3.05f, 2.1f, 0.6f, 0.28f, Paint.White, Paint.Cream);
        Hall.ArchedWindow(wall, middle, low + 0.5f, 1.6f, 0.9f, Paint.White);
        Hall.Pediment(wall, middle, high - 0.2f, right - left + 0.3f, 0.95f, 0.25f, Paint.White, Paint.PaleYellow);
        mesh.Face(-front.Frame.Out, Paint.PaleYellow, front.Frame.At(left, high - 0.1f, 0.2f), front.Frame.At(right, high - 0.1f, 0.2f), front.Frame.At(middle, high + 0.75f, 0.2f));
        // Half a gable on each side, cut towards the middle.
        foreach (var (outer, inner) in new[] { (0f, left), (w, right) })
        {
            mesh.Face(front.Frame.Out, Paint.PaleYellow, wall.Frame.At(outer, low), wall.Frame.At(inner, low), wall.Frame.At(inner, low + 0.85f));
            mesh.Face(-front.Frame.Out, Paint.PaleYellow, front.Frame.At(outer, low, 0.1f), front.Frame.At(inner, low, 0.1f), front.Frame.At(inner, low + 0.85f, 0.1f));
            Hall.Slope(wall, new Vector2(outer, low), new Vector2(inner, low + 0.85f), 0.14f, 0.35f, Paint.White, -0.2f);
        }
        mesh.At(Detail.Near, () => { foreach (var x in new[] { w * 0.13f, w * 0.87f }) TownHouse.Lantern(wall, x, 2.5f); });
        Hall.Cross(mesh, wall.Frame.At(middle, high + 0.85f, -0.1f), 0.8f);
        List<Vector2> tower = new() { hall.P(9.2f, 3.9f), hall.P(11.1f, 3.9f), hall.P(11.1f, 5.8f), hall.P(9.2f, 5.8f) };
        BellTower(mesh, tower, 5f, 9.4f, Paint.PaleYellow, Paint.White, 1.6f);
    }

    /// <summary>The oldest church: stone, a window with two lights, little arches along the gable, a round apse.</summary>
    public static void SanPietro(MapMesh mesh)
    {
        const float eaves = 5.4f, rise = 1f;
        var hall = new Hall(mesh, Real(-56.5f, 244.3f), Real(16.3f, 2.2f), 7.6f * OldTown.Scale, 12f, eaves, rise);
        hall.Build(Paint.WarmStone, Paint.Shade(Paint.White, 0.95f));
        var front = hall.Front;
        float w = front.Width, middle = w / 2f;
        StoneBase(front, 2.5f, 21);
        Hall.Door(front, middle, 1.1f, 2.2f, Paint.WarmStone, Paint.DarkWood);
        foreach (var side in new[] { -1f, 1f })
        {
            front.Slab(middle + side * 0.95f - 0.14f, 0.1f, middle + side * 0.95f + 0.14f, 2.7f, 0.12f, Paint.WarmStone);
            front.Slab(middle + side * 0.95f - 0.2f, 2.7f, middle + side * 0.95f + 0.2f, 2.88f, 0.17f, Paint.Marble);
            // Carved slabs older than the church.
            foreach (var y in new[] { 2.05f, 1.55f }) front.Slab(middle + side * 1.65f - 0.3f, y, middle + side * 1.65f + 0.3f, y + 0.34f, 0.1f, y > 2f ? Paint.Marble : Paint.Shade(Paint.WarmStone, 1.12f));
        }
        foreach (var side in new[] { -1f, 1f }) Hall.ArchedWindow(front, middle + side * 0.27f, 3.4f, 1.2f, 0.42f, Paint.Marble);
        front.Band(Arch.Round, middle, 3.4f, 4.4f, 1.15f, 0.12f, 0.1f, Paint.WarmStone);
        for (var i = 0; i < 8; i++)
        {
            var x = w * (i + 0.5f) / 8f;
            var y = eaves - 0.45f + rise * (1f - MathF.Abs(x - middle) / middle) - 0.12f;
            front.Band(Arch.Round, x, y, y, w / 8f - 0.16f, 0.08f, 0.1f, Paint.Marble);
        }
        Hall.Cross(mesh, Ground(hall.P(0f, w / 2f), eaves + rise + 0.1f), 0.7f);
        var apse = Frame.Standing(Ground(hall.P(hall.Length, w / 2f)));
        mesh.Turned(apse, Paint.WarmStone, 14, true, new Ring(0f, 1.6f, 1.6f), new Ring(4.2f, 1.6f, 1.6f));
        mesh.Turned(apse, Paint.Tiles, 14, false, new Ring(4.2f, 1.85f, 1.85f), new Ring(4.35f, 1.85f, 1.85f), new Ring(5.1f, 0.1f, 0.1f));

        var at = Real(-35.8f, 241.6f);
        const float half = 1.35f;
        List<Vector2> tower = new() { at + new Vector2(-half, -half), at + new Vector2(half, -half), at + new Vector2(half, half), at + new Vector2(-half, half) };
        BellTower(mesh, tower, 4f, 11.5f, Paint.WarmStone, Paint.ChurchBrick, 0f);
        mesh.Turned(Frame.Standing(Ground(at, 11.5f)), Paint.OldBrick, 8, false, new Ring(0f, 1.05f, 1.05f), new Ring(0.5f, 1.05f, 1.05f), new Ring(1f, 0.85f, 0.85f), new Ring(1.4f, 0.5f, 0.5f), new Ring(1.55f, 0.06f, 0.06f));
        Hall.Cross(mesh, Ground(at, 13f), 0.7f);
    }

    /// <summary>The church of the Bigi, in brick with stone corners and a bell gable, and the red convent it belongs to.</summary>
    public static void Bigi(MapMesh mesh, MapLayout.Lot convent, Func<Vector2, Side> looksOnto)
    {
        const float eaves = 6.5f, rise = 1.4f, width = 10f;
        var along = Vector2.Normalize(new Vector2(22.81f, 8.98f));
        var corner = new Vector2(5.13f, 239.63f) - new Vector2(-along.Y, along.X) * width;
        var rest = Outline.KeepLeft(convent.Outline, corner * OldTown.Scale, -along);
        TownHouse.Build(mesh, rest, new HouseStyle { Wall = Paint.Shade(Paint.RedPlaster, 0.95f), Shutter = 0, UpperFloors = 1, GroundHeight = 3.5f, FloorHeight = 2.7f, Shops = false }, convent.Id, looksOnto);

        var hall = new Hall(mesh, corner * OldTown.Scale, along, width * OldTown.Scale, 24.5f * OldTown.Scale, eaves, rise);
        hall.Build(Paint.ChurchBrick, Paint.ChurchBrick);
        var front = hall.Front;
        var middle = front.Width / 2f;
        front.Bricks(0.6f, front.Width - 0.6f, 0f, eaves, Paint.ChurchBrick);
        hall.Left.Bricks(0f, hall.Left.Width, 0f, eaves, Paint.ChurchBrick, 1.6f);
        Hall.Quoins(front, eaves - 1.2f, Paint.WarmStone);
        Hall.Door(front, middle, 1.25f, 2.4f, Paint.WarmStone, Paint.DarkWood);
        Hall.Pediment(front, middle, 2.95f, 2f, 0.6f, 0.26f, Paint.WarmStone, Paint.ChurchBrick);
        front.Slab(middle - 0.42f, 4.6f, middle + 0.42f, 5.44f, 0.05f, Paint.WarmStone);
        front.Rect(middle - 0.3f, 4.72f, middle + 0.3f, 5.32f, 0.06f, Paint.Glass, Surface.Window);
        foreach (var x in new[] { 0.25f, 0.5f, 0.75f }) Hall.ArchedWindow(hall.Left, hall.Left.Width * x, 3.9f, 1.1f, 0.6f, Paint.DarkBrick);

        // The bell gable stands on the front.
        var y = eaves + rise - 0.35f;
        foreach (var (from, to, wide) in new[] { (y, y + 0.35f, 1.9f), (y + 0.35f, y + 1.9f, 1.5f) }) front.Slab(middle - wide / 2f, from, middle + wide / 2f, to, 0.45f, Paint.ChurchBrick, from: -0.45f);
        foreach (var z in new[] { 0.02f, -0.47f })
        {
            var side = z > 0f ? front : new Facade(mesh, new Frame(front.Frame.At(front.Width, 0f, -0.45f), -front.Frame.Right, Vector3.UnitY, -front.Frame.Out), front.Width);
            side.Fill(Arch.Round, middle, y + 0.5f, y + 1.15f, 0.75f, 0.02f, Paint.DarkWood);
            side.Band(Arch.Round, middle, y + 0.5f, y + 1.15f, 0.75f, 0.12f, 0.06f, Paint.WarmStone);
        }
        mesh.Turned(front.Frame.Moved(middle, y + 0.75f, 0.08f), Paint.Bronze, 8, false, new Ring(0f, 0.22f, 0.1f), new Ring(0.15f, 0.16f, 0.09f), new Ring(0.42f, 0.09f, 0.06f));
        Hall.Pediment(front, middle, y + 1.9f, 1.8f, 0.55f, 0.1f, Paint.WarmStone, Paint.ChurchBrick);
        mesh.Box(front.Frame, middle - 0.9f, y + 1.9f, -0.5f, middle + 0.9f, y + 2.03f, 0f, Paint.WarmStone);
        Hall.Cross(mesh, front.Frame.At(middle, y + 2.4f, -0.1f), 0.7f);
    }

    /// <summary>A square tower with openings for the bells, under a pointed roof unless its height is zero.</summary>
    private static void BellTower(MapMesh mesh, List<Vector2> plan, float baseTop, float top, uint below, uint above, float spire)
    {
        TownHouse.Shell(mesh, plan, 0f, baseTop, below, true);
        TownHouse.Shell(mesh, plan, baseTop, top, above, true);
        TownHouse.Cap(mesh, plan, top, Paint.DarkBrick, true);
        for (var i = 0; i < plan.Count; i++)
        {
            var wall = Facade.Over(mesh, plan, i);
            var w = wall.Width;
            wall.Slab(-0.06f, baseTop - 0.1f, w + 0.06f, baseTop + 0.08f, 0.09f, Paint.WarmStone);
            wall.Slab(-0.06f, top - 2.7f, w + 0.06f, top - 2.55f, 0.09f, Paint.WarmStone);
            wall.Slab(-0.1f, top - 0.18f, w + 0.1f, top, 0.16f, Paint.WarmStone);
            wall.Band(Arch.Round, w / 2f, top - 2.2f, top - 1.1f, w * 0.38f, 0.1f, 0.06f, Paint.WarmStone);
            wall.Fill(Arch.Round, w / 2f, top - 2.2f, top - 1.1f, w * 0.38f, 0.03f, Paint.DarkWood);
        }
        if (spire <= 0f) return;
        var center = Outline.Center(plan);
        for (var i = 0; i < plan.Count; i++)
        {
            Vector2 a = plan[i] + (plan[i] - center) * 0.08f, b = plan[(i + 1) % plan.Count] + (plan[(i + 1) % plan.Count] - center) * 0.08f;
            mesh.Face(Ground(Outline.OutOf(plan, i)) + Vector3.UnitY * 0.3f, Paint.Tiles, Ground(a, top), Ground(b, top), Ground(center, top + spire));
        }
        Hall.Cross(mesh, Ground(center, top + spire - 0.1f), 0.8f);
    }

    /// <summary>Rows of blocks along the foot of a wall, a simple band from afar.</summary>
    private static void StoneBase(Facade wall, float height, int seed)
    {
        wall.Rect(0f, 0f, wall.Width, height, 0.015f, Paint.WarmStone);
        wall.Mesh.At(Detail.Near, () =>
        {
            var random = new Random(seed);
            for (var y = 0.02f; y < height - 0.1f; y += 0.4f)
                for (var x = 0.02f; x < wall.Width - 0.3f;)
                {
                    var next = Math.Min(wall.Width - 0.02f, x + 0.5f + (float)random.NextDouble() * 0.5f);
                    wall.Rect(x, y, next - 0.03f, Math.Min(height, y + 0.37f), 0.03f, Paint.Grain(Paint.WarmStone, random));
                    x = next;
                }
        });
    }
}
