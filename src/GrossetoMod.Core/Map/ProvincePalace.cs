using System.Numerics;

namespace GrossetoMod.Core.Map;

/// <summary>Palazzo Aldobrandeschi: pale stone below, brick above, triple windows and battlements.</summary>
public static class ProvincePalace
{
    public const long OsmId = 485044186;
    private const float Base = 4.7f, Top = 10.6f, TowerTop = 14f;

    public static void Build(MapMesh mesh, IReadOnlyList<Vector2> outline, Func<Vector2, Side> looksOnto)
    {
        TownHouse.Shell(mesh, outline, 0f, Base, Paint.WarmStone, true);
        TownHouse.Shell(mesh, outline, Base, Top, Paint.Brick, true);
        TownHouse.Cap(mesh, outline, Top, Paint.Tiles, true);
        var longest = Enumerable.Range(0, outline.Count).Where(i => Onto(outline, i, looksOnto) == Side.Square).OrderByDescending(i => Facade.Over(mesh, outline, i).Width).ToList();
        for (var i = 0; i < outline.Count; i++)
        {
            var side = Onto(outline, i, looksOnto);
            if (side == Side.Blind) continue;
            Wall(Facade.Over(mesh, outline, i), side == Side.Square && longest.Count > 0 && i == longest[0]);
        }
        if (longest.Count > 1) Tower(mesh, outline, looksOnto);
    }

    private static Side Onto(IReadOnlyList<Vector2> outline, int i, Func<Vector2, Side> looksOnto) =>
        looksOnto((outline[i] + outline[(i + 1) % outline.Count]) / 2f + Outline.OutOf(outline, i) * 0.5f);

    private static void Wall(Facade wall, bool main)
    {
        var w = wall.Width;
        for (var y = 0.5f; y < Base - 0.2f; y += 0.6f) wall.Rect(0f, y, w, y + 0.035f, 0.012f, Paint.Shade(Paint.WarmStone, 0.84f));
        wall.Slab(0f, 0f, w, 0.45f, 0.1f, Paint.Shade(Paint.Stone, 0.95f));
        wall.Slab(0f, Base - 0.1f, w, Base + 0.12f, 0.16f, Paint.Marble);
        wall.Slab(0f, Base + 3.6f, w, Base + 3.7f, 0.08f, Paint.Marble);
        Crown(wall, Top);
        if (w < 2f) return;

        var bays = Math.Max(1, (int)MathF.Round(w / 2.7f));
        if (w > 5f) foreach (var x in new[] { w * 0.12f, w * 0.88f }) TownHouse.Lantern(wall, x, 2.9f);
        // A door in the middle needs an odd number of bays.
        if (main && bays % 2 == 0) bays--;
        for (var i = 0; i < bays; i++)
        {
            var center = w * (i + 0.5f) / bays;
            if (main && i == bays / 2)
            {
                for (var step = 0; step < 2; step++) wall.Slab(center - 1.5f + step * 0.2f, step * 0.14f, center + 1.5f - step * 0.2f, (step + 1) * 0.14f, 0.9f - step * 0.35f, Paint.Stone, true);
                wall.Band(Arch.Pointed, center, 0.28f, 2.2f, 1.5f, 0.28f, 0.2f, Paint.Marble, Paint.Stone);
                wall.Fill(Arch.Pointed, center, 0.28f, 2.2f, 1.5f, 0.04f, Paint.DarkWood);
                foreach (var x in new[] { center - 0.68f, center + 0.05f })
                foreach (var y in new[] { 0.45f, 1.2f })
                    wall.Slab(x, y, x + 0.62f, y + 0.62f, 0.08f, Paint.Wood);
                // The balcony with the flags.
                wall.Slab(center - 1.5f, Base + 0.05f, center + 1.5f, Base + 0.2f, 0.9f, Paint.Marble);
                wall.Slab(center - 1.5f, Base + 0.85f, center + 1.5f, Base + 0.97f, 0.9f, Paint.Marble, from: 0.75f);
                for (var x = center - 1.42f; x < center + 1.5f; x += 0.2f) wall.Slab(x - 0.04f, Base + 0.2f, x + 0.04f, Base + 0.85f, 0.08f, Paint.Marble, from: 0.78f);
                Flag(wall, center - 1.15f, 0x2F7D46, Paint.White, 0xB8322F);
                Flag(wall, center + 1.15f, Paint.White, 0xB8322F, Paint.White);
            }
            else
            {
                wall.Band(Arch.Pointed, center, 1.3f, 2.4f, 0.85f, 0.18f, 0.1f, Paint.Marble, Paint.Stone);
                wall.Fill(Arch.Pointed, center, 1.3f, 2.4f, 0.85f, 0.04f, Paint.Glass, Surface.Window);
                wall.Slab(center - 0.65f, 1.15f, center + 0.65f, 1.3f, 0.16f, Paint.Marble);
                for (var x = center - 0.28f; x < center + 0.4f; x += 0.28f) wall.Rect(x - 0.02f, 1.3f, x + 0.02f, 2.6f, 0.06f, Paint.Iron);
            }
            // A large brick arch with three small windows inside.
            var width = Math.Min(2f, w / bays - 0.4f);
            wall.Band(Arch.Pointed, center, Base + 0.55f, Base + 1.7f, width, 0.16f, 0.1f, Paint.DarkBrick, Paint.Shade(Paint.Brick, 1.15f));
            var small = (width - 0.35f) / 3f;
            Cathedral.Lancets(wall, center, Base + 0.6f, 3, small, 1.7f);
            wall.Fill(Arch.Round, center, Base + 2.62f, Base + 2.62f, 0.4f, 0.05f, Paint.Marble);
        }
    }

    /// <summary>Little arches, then the battlements.</summary>
    private static void Crown(Facade wall, float top)
    {
        var w = wall.Width;
        wall.Slab(0f, top - 0.45f, w, top + 0.35f, 0.3f, Paint.Brick);
        var arches = Math.Max(1, (int)(w / 0.6f));
        for (var i = 0; i < arches; i++)
        {
            var x = w * (i + 0.5f) / arches;
            wall.Slab(x - 0.09f + w / arches / 2f, top - 0.95f, x + 0.09f + w / arches / 2f, top - 0.45f, 0.26f, Paint.Marble);
            wall.Fill(Arch.Round, x, top - 0.95f, top - 0.72f, w / arches - 0.2f, 0.02f, Paint.DarkBrick);
        }
        wall.Slab(0f, top + 0.3f, w, top + 0.4f, 0.36f, Paint.Marble);
        var teeth = new Facade(wall.Mesh, wall.Frame.Moved(0f, 0f, 0.3f), w);
        wall.Mesh.Box(teeth.Frame, 0f, top + 0.4f, -0.35f, w, top + 0.65f, 0f, Paint.Brick);
        teeth.Battlements(top + 0.65f, 0.65f, 0.35f, Paint.Brick, 0.6f);
    }

    /// <summary>The corner tower, next to the cathedral.</summary>
    private static void Tower(MapMesh mesh, IReadOnlyList<Vector2> outline, Func<Vector2, Side> looksOnto)
    {
        // The front corner furthest north.
        var corner = Enumerable.Range(0, outline.Count).Where(i => Onto(outline, i, looksOnto) == Side.Square).OrderByDescending(i => outline[i].Y).First();
        const float size = 3.4f, out_ = 0.25f;
        var a = outline[corner];
        List<Vector2> plan = new() { new(a.X - 0.7f - out_, a.Y - size), new(a.X - 0.7f + size, a.Y - size), new(a.X - 0.7f + size, a.Y + out_), new(a.X - 0.7f - out_, a.Y + out_) };
        TownHouse.Shell(mesh, plan, 0f, Base, Paint.WarmStone, true);
        TownHouse.Shell(mesh, plan, Base, TowerTop, Paint.Brick, true);
        TownHouse.Cap(mesh, plan, TowerTop, Paint.Tiles, true);
        for (var i = 0; i < plan.Count; i++)
        {
            var wall = Facade.Over(mesh, plan, i);
            wall.Slab(0f, Base - 0.1f, wall.Width, Base + 0.12f, 0.16f, Paint.Marble);
            for (var y = 0.5f; y < Base - 0.2f; y += 0.6f) wall.Rect(0f, y, wall.Width, y + 0.035f, 0.012f, Paint.Shade(Paint.WarmStone, 0.84f));
            Cathedral.Lancets(wall, wall.Width / 2f, Base + 0.7f, 2, 0.5f, 1.8f);
            Cathedral.Lancets(wall, wall.Width / 2f, Top - 0.6f, 3, 0.5f, 1.9f);
            wall.Fill(Arch.Pointed, wall.Width / 2f, 1.4f, 2.4f, 0.7f, 0.03f, Paint.Glass);
            wall.Band(Arch.Pointed, wall.Width / 2f, 1.4f, 2.4f, 0.7f, 0.14f, 0.09f, Paint.Marble);
            Crown(wall, TowerTop);
        }
    }

    private static void Flag(Facade wall, float x, params uint[] stripes)
    {
        Vector3 foot = wall.Frame.At(x, Base + 0.9f, 0.85f), tip = wall.Frame.At(x, Base + 2.4f, 1.9f);
        wall.Mesh.Rod(foot, tip, 0.025f, Paint.White);
        for (var i = 0; i < stripes.Length; i++)
        {
            Vector3 a = Vector3.Lerp(tip, foot, i * 0.22f), b = Vector3.Lerp(tip, foot, (i + 1) * 0.22f), down = wall.Frame.Up * -0.85f;
            foreach (var side in new[] { 1f, -1f }) wall.Mesh.Face(wall.Frame.Right * side, stripes[i], a, b, b + down, a + down);
        }
    }
}
