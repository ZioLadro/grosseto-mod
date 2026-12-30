using System.Numerics;
using GrossetoMod.Core.Shops;
using static GrossetoMod.Core.Map.Shapes;

namespace GrossetoMod.Core.Map;

/// <summary>A shop of the mod: a door of the town with a counter in front of it.</summary>
public sealed record ShopFront(string Shop, MapMesh.Door Door)
{
    /// <summary>Which way a customer looks from, 0 = north, clockwise.</summary>
    public float Degrees => MathF.Atan2(Door.Out.X, Door.Out.Z) * 180f / MathF.PI;
    public Frame Frame => Frame.Standing(Door.At, Degrees);
    /// <summary>Between the door and the counter.</summary>
    public Vector3 Clerk => Frame.At(0f, 0f, 0.75f);
    public Vector3 Customer => Frame.At(0f, 0f, Shop == TownShops.Market ? 2.4f : 3f);
    /// <summary>The front of the counter, for whoever looks at it.</summary>
    public Vector3 Counter => Frame.At(0f, 1f, Shop == TownShops.Market ? 1.83f : 2.15f);
}

/// <summary>The shops of the mod in town: where they are and what they look like.</summary>
public static class Stalls
{
    private const float Half = 1.35f, Back = 1.55f, Front = 2.1f;
    // People of the game need more than a metre between the wall and the counter, or they find no way.

    /// <summary>The side streets of the Corso, near enough to be called so.</summary>
    private static readonly string[] SideStreets = { "Via Caroli", "Strada Garibaldi", "Via Goldoni", "Via Varese" };

    /// <param name="mesh">Finished: the stalls only take room that nobody uses.</param>
    public static void Build(MapMesh mesh, MapLayout layout, Rampart rampart, Lots lots)
    {
        var corso = mesh.Places.First(p => p.Name == "Corso Carducci").At;
        var keep = Ground(Outline.Center(layout.Buildings.First(b => b.Name == "Cassero Senese").Outline));
        Open(TownShops.Grocery, (d, _) => Street(d) == "Corso Carducci", 4.5f, 9f, corso);
        Open(TownShops.Furniture, (d, _) => SideStreets.Contains(Street(d)), 4.5f, 9f, corso);
        // A side street, not one of the wide ones.
        Open(TownShops.Market, (_, room) => room < 6.6f, 3.1f, 6.6f, keep);

        string Street(MapMesh.Door door) => StreetOf(layout, door);

        void Open(string shop, Func<MapMesh.Door, float, bool> wanted, float least, float most, Vector3 near) =>
            Stalls.Open(mesh, lots, rampart, shop, mesh.Doors.OrderBy(d => Vector3.DistanceSquared(d.At, near)), wanted, least);
    }

    /// <summary>After the real shops, because these are three of them: the counter stands under their sign.</summary>
    public static void AddServices(MapMesh mesh, MapLayout layout, Rampart rampart, Lots lots)
    {
        // A mural needs room in front of it.
        bool Quiet(MapMesh.Door door) => Graffiti.PaintWalls.All.All(w => Vector3.Distance(w.Stand, door.At) > 6f);
        void Under(string shop, params string[] signs) => Open(mesh, lots, rampart, shop, signs.Where(mesh.ShopDoors.ContainsKey).SelectMany(s => Along(mesh.ShopDoors[s])), (d, _) => Quiet(d), 4.5f);
        Under(TownShops.Barber, "Antica Barberia");
        Under(TownShops.Clothes, "Centro Confezioni Poli");
        Under(TownShops.Tattoo, "Asphalt Ink");
        // The street is narrow: here the police cars still get past, and it is far from the ambushes.
        var wide = new Vector3(6.85f, 0f, 120.65f);
        Open(mesh, lots, rampart, TownShops.Pawn, mesh.Doors.OrderBy(d => Vector3.DistanceSquared(d.At, wide)).ToList(), (d, _) => StreetOf(layout, d) == "Strada Vinzaglio" && Quiet(d), 4.5f);
    }

    /// <summary>In the middle of the shop, or a step to the side when the house ends there.</summary>
    private static IEnumerable<MapMesh.Door> Along(MapMesh.Door door)
    {
        var side = new Vector3(door.Out.Z, 0f, -door.Out.X);
        return new[] { 0f, 0.5f, -0.5f, 1f, -1f }.Select(x => door with { At = door.At + side * x });
    }

    private static string StreetOf(MapLayout layout, MapMesh.Door door) => layout.Streets.MinBy(s => Streets.Distance(new(door.At.X + door.Out.X, door.At.Z + door.Out.Z), s.Line) - s.Width / 2f)!.Name;

    /// <param name="doors">The best first.</param>
    private static void Open(MapMesh mesh, Lots lots, Rampart rampart, string shop, IEnumerable<MapMesh.Door> doors, Func<MapMesh.Door, float, bool> wanted, float least)
    {
        var front = doors.Select(d => new ShopFront(shop, d))
            .FirstOrDefault(f => Room(f) is var room && room >= least && wanted(f.Door, room) && Free(mesh, f, Math.Min(room, 4f)))
            ?? throw new InvalidOperationException($"no room for the shop '{shop}'");
        // Nobody lives behind the counter, nor so close that it would be in the way.
        mesh.Doors.RemoveAll(d => Vector3.Distance(d.At, front.Door.At) < (TownShops.Services.Contains(shop) ? 2.4f : 3f));
        Add(mesh, front);

        // How far one can go from the wall before the next obstacle. Zero without a straight wall behind.
        float Room(ShopFront f)
        {
            Vector2 P(float x, float z) { var p = f.Frame.At(x, 0f, z); return new(p.X, p.Z); }
            var across = new[] { -2f, -1f, 0f, 1f, 2f };
            if (across.Any(x => !lots.Occupied(P(x, -0.25f)) || lots.Occupied(P(x, 0.25f)))) return 0f;
            for (var z = 0.3f; z < 9f; z += 0.2f)
                if (across.Any(x => lots.Occupied(P(x, z)) || rampart.Covers(P(x, z)))) return z;
            return 9f;
        }
    }

    /// <summary>The counter with what lies on it, where there is room for certain.</summary>
    public static void Add(MapMesh mesh, ShopFront front)
    {
        mesh.Fronts.Add(front);
        mesh.Places.Add(("shop " + front.Shop, front.Customer + Vector3.UnitY * 0.1f, front.Degrees + 180f));
        Draw(mesh, front);
    }

    public static string SignOf(string shop) => "shop " + shop;

    /// <summary>No car, bin, notice board or known place where the stall goes.</summary>
    private static bool Free(MapMesh mesh, ShopFront front, float depth)
    {
        var f = front.Frame;
        (float X, float Y, float Z) In(Vector3 p) => (Vector3.Dot(p - f.Origin, f.Right), p.Y - f.Origin.Y, Vector3.Dot(p - f.Origin, f.Out));
        const float half = 2.4f;
        for (var i = 0; i + 2 < mesh.Solid.Count; i += 3)
        {
            if (Vector3.DistanceSquared(mesh.Solid[i], f.Origin) > 3600f) continue;
            var (a, b, c) = (In(mesh.Solid[i]), In(mesh.Solid[i + 1]), In(mesh.Solid[i + 2]));
            if (Apart(a.X, b.X, c.X, -half, half) || Apart(a.Y, b.Y, c.Y, 0.25f, 2.6f) || Apart(a.Z, b.Z, c.Z, 0.15f, depth - 0.4f)) continue;
            return false;
        }
        return mesh.Places.All(p => Vector3.Distance(p.At, front.Customer) > 4f);

        static bool Apart(float a, float b, float c, float from, float to) => Math.Max(a, Math.Max(b, c)) < from || Math.Min(a, Math.Min(b, c)) > to;
    }

    private static void Draw(MapMesh mesh, ShopFront front)
    {
        var f = front.Frame;
        switch (front.Shop)
        {
            case TownShops.Grocery:
                Counter(mesh, f, Paint.Wood);
                Awning(mesh, f, 0x2F6B4F, Paint.White);
                Sign(mesh, f, front.Shop);
                Grocery(mesh, f);
                break;
            case TownShops.Furniture:
                Counter(mesh, f, Paint.DarkWood);
                Awning(mesh, f, 0x7A2F28, Paint.White);
                Sign(mesh, f, front.Shop);
                Furniture(mesh, f);
                break;
            // The services have a real sign on the wall: no awning, or nobody would see it.
            case TownShops.Barber:
                Counter(mesh, f, 0xE4E0D4);
                Barber(mesh, f);
                break;
            case TownShops.Clothes:
                Counter(mesh, f, Paint.Wood);
                Clothes(mesh, f);
                break;
            case TownShops.Tattoo:
                Counter(mesh, f, 0x2A2C33);
                Tattoo(mesh, f);
                break;
            case TownShops.Pawn:
                Counter(mesh, f, Paint.DarkWood);
                Awning(mesh, f, 0x22304A, 0xD8B04A);
                Sign(mesh, f, front.Shop);
                Pawn(mesh, f);
                break;
            case TownShops.Paint:
                Counter(mesh, f, Paint.Shade(0x9DA3A6, 0.9f));
                PaintDesk(mesh, f);
                break;
            default:
                Market(mesh, f);
                break;
        }
    }

    private static void Sign(MapMesh mesh, Frame f, string shop)
    {
        // On the edge of the awning: on the wall behind it nobody would see it from the street.
        const float half = 1.05f, bottom = 2.54f, at = 2.48f;
        mesh.Box(f, -half - 0.04f, bottom - 0.04f, at - 0.05f, half + 0.04f, bottom + 2f * half / Ads.SignShape + 0.04f, at, Paint.DarkWood);
        mesh.Print(SignOf(shop), f, half, bottom, -half, bottom + 2f * half / Ads.SignShape, at + 0.006f);
    }

    private static void Counter(MapMesh mesh, Frame f, uint wood)
    {
        mesh.Box(f, -Half, 0f, Back, Half, 0.94f, Front, wood, true);
        mesh.Box(f, -Half - 0.05f, 0.94f, Back - 0.05f, Half + 0.05f, 1f, Front + 0.06f, Paint.Beam);
        mesh.At(Detail.Near, () =>
        {
            for (var i = 0; i < 4; i++)
            {
                var x = -Half + 0.08f + i * (2f * Half - 0.08f) / 4f;
                mesh.Box(f, x, 0.1f, Front, x + (2f * Half - 0.08f) / 4f - 0.08f, 0.86f, Front + 0.025f, Paint.Shade(wood, 1.12f), back: false);
            }
        });
    }

    /// <summary>A striped cloth from the wall, on two poles.</summary>
    private static void Awning(MapMesh mesh, Frame f, uint one, uint other)
    {
        const float half = 1.65f, deep = 2.45f, high = 2.95f, low = 2.5f, drop = 0.22f;
        const int stripes = 9;
        for (var i = 0; i < stripes; i++)
        {
            float x0 = -half + i * 2f * half / stripes, x1 = x0 + 2f * half / stripes;
            var color = i % 2 == 0 ? one : other;
            Vector3 a = f.At(x0, high, 0.05f), b = f.At(x1, high, 0.05f), c = f.At(x1, low, deep), d = f.At(x0, low, deep), e = f.At(x1, low - drop, deep), g = f.At(x0, low - drop, deep);
            foreach (var side in new[] { 1f, -1f })
            {
                mesh.Face(Vector3.UnitY * side, color, a, b, c, d);
                mesh.Face(f.Out * side, color, d, c, e, g);
            }
        }
        foreach (var x in new[] { -half + 0.05f, half - 0.05f }) mesh.Box(f, x - 0.03f, 0f, deep - 0.09f, x + 0.03f, low, deep - 0.03f, Paint.Iron, true);
        mesh.Light(f.At(0f, 2.35f, 1.3f));
        mesh.Turned(f.Moved(0f, 2.42f, 1.3f), Paint.LampGlass, 6, false, Surface.Lamp, new Ring(0f, 0.07f, 0.07f), new Ring(0.14f, 0.04f, 0.04f));
    }

    private static void Grocery(MapMesh mesh, Frame f)
    {
        var random = new Random(7);
        var fruit = new uint[] { 0xB8322A, 0xD98A2B, 0x7E9E3A, 0xE0C23C };
        mesh.At(Detail.Near, () =>
        {
            for (var i = 0; i < 4; i++)
            {
                var x = -1.2f + i * 0.46f;
                Box(x, 1f, Back + 0.13f, fruit[i]);
            }
            // The scales, and jars for the cats.
            mesh.Box(f, 0.75f, 1f, Back + 0.17f, 1.05f, 1.14f, Back + 0.43f, 0x9AA0A3);
            mesh.Turned(f.Moved(0.9f, 1.14f, Back + 0.3f), 0xC9CED0, 8, false, new Ring(0f, 0.05f, 0.05f), new Ring(0.05f, 0.17f, 0.17f), new Ring(0.07f, 0.17f, 0.17f));
            for (var i = 0; i < 2; i++) mesh.Turned(f.Moved(1.2f, 1f + i * 0.13f, Back + 0.35f), i == 0 ? 0xA83A32u : 0x2E5E8Cu, 8, false, new Ring(0f, 0.055f, 0.055f), new Ring(0.12f, 0.055f, 0.055f));
        });
        // Crates close one end: the way in is on the other side.
        mesh.Place(Prop.Crate, f.At(1.85f, 0f, 0.5f), 0f + Angle(f));
        mesh.At(Detail.Near, () => Box(1.63f, 0.71f, 0.35f, fruit[1]));

        void Box(float x, float y, float z, uint color)
        {
            mesh.Box(f, x, y, z, x + 0.42f, y + 0.14f, z + 0.34f, Paint.Beam);
            for (var i = 0; i < 6; i++)
                mesh.Turned(f.Moved(x + 0.09f + i % 3 * 0.12f, y + 0.11f, z + 0.1f + i / 3 * 0.14f), Paint.Shade(color, 0.92f + random.Next(3) * 0.07f), 6, false,
                    new Ring(0f, 0.035f, 0.035f), new Ring(0.045f, 0.06f, 0.06f), new Ring(0.1f, 0.03f, 0.03f));
        }
    }

    private static void Furniture(MapMesh mesh, Frame f)
    {
        // A wardrobe closes one end, a chair stands on the other side.
        mesh.Box(f, 1.5f, 0f, 0.05f, 2.3f, 1.85f, 0.6f, Paint.Wood, true);
        mesh.At(Detail.Near, () =>
        {
            foreach (var x in new[] { 1.54f, 1.91f }) mesh.Box(f, x, 0.08f, 0.6f, x + 0.35f, 1.78f, 0.625f, Paint.Shade(Paint.Wood, 1.15f), back: false);
            foreach (var x in new[] { 1.85f, 1.93f }) mesh.Box(f, x, 0.9f, 0.625f, x + 0.02f, 1.02f, 0.65f, Paint.Bronze, back: false);
            // On the counter: a lamp, a small chest of drawers, a picture.
            mesh.Turned(f.Moved(-1f, 1f, Back + 0.25f), Paint.DarkWood, 8, false, new Ring(0f, 0.09f, 0.09f), new Ring(0.03f, 0.03f, 0.03f), new Ring(0.28f, 0.02f, 0.02f));
            mesh.Turned(f.Moved(-1f, 1.26f, Back + 0.25f), 0xE8D6A8, 8, false, Surface.Lamp, new Ring(0f, 0.16f, 0.16f), new Ring(0.2f, 0.09f, 0.09f));
            mesh.Box(f, 0.55f, 1f, Back + 0.13f, 1.05f, 1.42f, Back + 0.45f, Paint.Wood);
            for (var i = 0; i < 3; i++) mesh.Box(f, 0.58f, 1.03f + i * 0.13f, Back + 0.45f, 1.02f, 1.14f + i * 0.13f, Back + 0.465f, Paint.Shade(Paint.Wood, 1.2f), back: false);
        });
        var chair = f.Moved(-1.95f, 0f, 0.55f);
        mesh.Box(chair, -0.22f, 0.42f, -0.22f, 0.22f, 0.47f, 0.22f, Paint.Wood, true);
        mesh.Box(chair, -0.22f, 0.47f, -0.22f, 0.22f, 0.95f, -0.18f, Paint.Shade(Paint.Wood, 1.1f), true);
        mesh.At(Detail.Near, () =>
        {
            foreach (var x in new[] { -0.2f, 0.16f })
            foreach (var z in new[] { -0.2f, 0.16f })
                mesh.Box(chair, x, 0f, z, x + 0.04f, 0.42f, z + 0.04f, Paint.DarkWood);
        });
    }

    /// <summary>The striped pole, the chair, and what is needed for a shave.</summary>
    private static void Barber(MapMesh mesh, Frame f)
    {
        // Beside the counter, on a foot of its own: on the wall it would hide the window.
        var pole = f.Moved(-1.75f, 0f, 1.85f);
        mesh.Turned(pole, Paint.Iron, 10, true, new Ring(0f, 0.16f, 0.16f), new Ring(0.06f, 0.16f, 0.16f), new Ring(0.1f, 0.05f, 0.05f), new Ring(0.8f, 0.05f, 0.05f));
        mesh.Turned(pole.Moved(0f, 0.8f), 0xC8A24A, 10, false, new Ring(0f, 0.1f, 0.1f), new Ring(0.08f, 0.1f, 0.1f));
        var stripes = new uint[] { 0xB8322A, 0xF4F2EA, 0x2A4F9A, 0xF4F2EA };
        for (var i = 0; i < 12; i++) mesh.Turned(pole.Moved(0f, 0.88f + i * 0.07f), stripes[i % 4], 10, false, new Ring(0f, 0.08f, 0.08f), new Ring(0.07f, 0.08f, 0.08f));
        mesh.Turned(pole.Moved(0f, 1.72f), 0xC8A24A, 10, false, new Ring(0f, 0.1f, 0.1f), new Ring(0.07f, 0.1f, 0.1f), new Ring(0.16f, 0.03f, 0.03f));
        var chair = f.Moved(1.95f, 0f, 0.65f);
        mesh.Turned(chair, 0x9AA0A3, 12, true, new Ring(0f, 0.28f, 0.28f), new Ring(0.05f, 0.28f, 0.28f), new Ring(0.08f, 0.07f, 0.07f), new Ring(0.42f, 0.07f, 0.07f));
        mesh.Box(chair, -0.27f, 0.42f, -0.25f, 0.27f, 0.55f, 0.27f, 0x7A1F22, true);
        mesh.Box(chair, -0.25f, 0.55f, -0.27f, 0.25f, 1.15f, -0.17f, 0x7A1F22, true);
        mesh.At(Detail.Near, () =>
        {
            mesh.Box(chair, -0.13f, 1.18f, -0.26f, 0.13f, 1.34f, -0.18f, 0x7A1F22);
            foreach (var x in new[] { -0.33f, 0.27f }) mesh.Box(chair, x, 0.7f, -0.2f, x + 0.06f, 0.75f, 0.2f, 0x9AA0A3);
            foreach (var x in new[] { -0.31f, 0.29f }) mesh.Box(chair, x, 0.5f, 0.1f, x + 0.03f, 0.7f, 0.14f, 0x9AA0A3);
            // On the counter: a mirror, bottles, folded towels.
            mesh.Box(f, -1.1f, 1f, Back + 0.2f, -0.7f, 1.04f, Back + 0.32f, Paint.DarkWood);
            mesh.Box(f, -1.1f, 1.04f, Back + 0.24f, -0.7f, 1.5f, Back + 0.28f, Paint.DarkWood);
            mesh.Box(f, -1.06f, 1.08f, Back + 0.28f, -0.74f, 1.46f, Back + 0.285f, 0xC4D4DA, back: false);
            var tonics = new uint[] { 0x2E7D5B, 0xB06A24, 0x2F6FA8 };
            for (var i = 0; i < 3; i++) mesh.Turned(f.Moved(0.55f + i * 0.13f, 1f, Back + 0.3f), tonics[i], 8, false, new Ring(0f, 0.045f, 0.045f), new Ring(0.14f, 0.045f, 0.045f), new Ring(0.17f, 0.016f, 0.016f), new Ring(0.22f, 0.016f, 0.016f));
            for (var i = 0; i < 3; i++) mesh.Box(f, 0.95f, 1f + i * 0.05f, Back + 0.12f, 1.25f, 1.045f + i * 0.05f, Back + 0.4f, i == 1 ? 0xBFD4E2u : 0xF4F2EAu);
        });
    }

    /// <summary>A rail with clothes on hangers, and shirts folded on the counter.</summary>
    private static void Clothes(MapMesh mesh, Frame f)
    {
        var cloth = new uint[] { 0x7A2F28, 0x2F4A6B, 0xD8C9A2, 0x3F6A4A, 0x4A4A52, 0xB98A3A };
        const float left = 1.55f, right = 2.35f, deep = 0.45f, high = 1.6f;
        foreach (var x in new[] { left, right - 0.04f }) mesh.Box(f, x, 0f, deep - 0.02f, x + 0.04f, high, deep + 0.02f, Paint.Iron, true);
        mesh.Box(f, left, high, deep - 0.02f, right, high + 0.04f, deep + 0.02f, Paint.Iron);
        for (var i = 0; i < 6; i++)
        {
            var x = left + 0.1f + i * 0.105f;
            mesh.Box(f, x, high - 0.75f - i % 3 * 0.12f, deep - 0.22f, x + 0.06f, high - 0.08f, deep + 0.22f, cloth[i]);
        }
        mesh.At(Detail.Near, () =>
        {
            foreach (var x in new[] { left, right - 0.04f }) mesh.Box(f, x, 0f, deep - 0.25f, x + 0.04f, 0.04f, deep + 0.25f, Paint.Iron);
            for (var pile = 0; pile < 3; pile++)
                for (var i = 0; i < 4 - pile; i++) mesh.Box(f, -1.2f + pile * 0.42f, 1f + i * 0.055f, Back + 0.1f, -0.88f + pile * 0.42f, 1.05f + i * 0.055f, Back + 0.42f, cloth[(pile + i) % 6]);
            // Two hats at the end of the counter.
            foreach (var (x, color) in new[] { (0.75f, 0xB08D57u), (1.12f, 0x3A322Cu) })
                mesh.Turned(f.Moved(x, 1f, Back + 0.27f), color, 10, false, new Ring(0f, 0.17f, 0.17f), new Ring(0.015f, 0.17f, 0.17f), new Ring(0.02f, 0.1f, 0.1f), new Ring(0.12f, 0.085f, 0.085f));
        });
    }

    /// <summary>Drawings on a board, ink, and a stool for whoever is brave.</summary>
    private static void Tattoo(MapMesh mesh, Frame f)
    {
        var stool = f.Moved(1.95f, 0f, 0.6f);
        mesh.Turned(stool, Paint.Iron, 10, true, new Ring(0f, 0.2f, 0.2f), new Ring(0.04f, 0.2f, 0.2f), new Ring(0.06f, 0.03f, 0.03f), new Ring(0.5f, 0.03f, 0.03f));
        mesh.Turned(stool.Moved(0f, 0.5f), 0x1E1F24, 12, true, new Ring(0f, 0.2f, 0.2f), new Ring(0.09f, 0.2f, 0.2f));
        mesh.At(Detail.Near, () =>
        {
            mesh.Box(f, -1.2f, 1f, Back + 0.18f, -0.5f, 1.45f, Back + 0.22f, Paint.DarkWood);
            for (var i = 0; i < 6; i++)
            {
                var (x, y) = (-1.16f + i % 3 * 0.22f, 1.04f + i / 3 * 0.2f);
                mesh.Box(f, x, y, Back + 0.22f, x + 0.18f, y + 0.17f, Back + 0.225f, 0xEFE8D6, back: false);
                mesh.Box(f, x + 0.05f, y + 0.04f, Back + 0.225f, x + 0.13f, y + 0.13f, Back + 0.229f, i % 2 == 0 ? 0x23252Cu : 0x8A2330u, back: false);
            }
            var inks = new uint[] { 0x15161A, 0xA3222A, 0x24508F, 0x2F7A4A };
            for (var i = 0; i < 4; i++) mesh.Turned(f.Moved(0.45f + i * 0.11f, 1f, Back + 0.3f), inks[i], 8, false, new Ring(0f, 0.035f, 0.035f), new Ring(0.1f, 0.035f, 0.035f), new Ring(0.13f, 0.012f, 0.012f));
            mesh.Box(f, 1f, 1f, Back + 0.17f, 1.25f, 1.09f, Back + 0.37f, 0x8C9094);
            mesh.Box(f, 1.03f, 1.02f, Back + 0.37f, 1.1f, 1.07f, Back + 0.375f, 0xC0392B, back: false);
        });
    }

    /// <summary>What other people could not keep.</summary>
    private static void Pawn(MapMesh mesh, Frame f)
    {
        // An old television on a chest closes one end.
        mesh.Box(f, 1.55f, 0f, 0.15f, 2.25f, 0.6f, 0.65f, Paint.Wood, true);
        mesh.Box(f, 1.62f, 0.6f, 0.18f, 2.18f, 1.05f, 0.6f, 0x2A2B2E, true);
        mesh.At(Detail.Near, () =>
        {
            mesh.Box(f, 1.67f, 0.66f, 0.6f, 2.05f, 1f, 0.61f, 0x4E5B57, back: false);
            foreach (var y in new[] { 0.72f, 0.84f }) mesh.Box(f, 2.09f, y, 0.6f, 2.14f, y + 0.05f, 0.625f, 0xB9BEC1, back: false);
            mesh.Box(f, 1.58f, 0.08f, 0.65f, 2.22f, 0.52f, 0.665f, Paint.Shade(Paint.Wood, 1.15f), back: false);
            // A tray of rings and watches on dark velvet.
            mesh.Box(f, -0.35f, 1f, Back + 0.12f, 0.35f, 1.04f, Back + 0.46f, Paint.DarkWood);
            mesh.Face(Vector3.UnitY, 0x3A1420, f.At(-0.32f, 1.042f, Back + 0.15f), f.At(0.32f, 1.042f, Back + 0.15f), f.At(0.32f, 1.042f, Back + 0.43f), f.At(-0.32f, 1.042f, Back + 0.43f));
            for (var i = 0; i < 10; i++)
                mesh.Turned(f.Moved(-0.26f + i % 5 * 0.13f, 1.042f, Back + 0.22f + i / 5 * 0.14f), i % 3 == 1 ? 0xC9CED0u : 0xD8B04Au, 8, false, new Ring(0f, 0.035f, 0.035f), new Ring(0.018f, 0.035f, 0.035f), new Ring(0.02f, 0.02f, 0.02f));
            // A mantel clock, a radio and the scales for the gold.
            mesh.Box(f, -1.2f, 1f, Back + 0.15f, -0.85f, 1.06f, Back + 0.4f, Paint.DarkWood);
            mesh.Box(f, -1.15f, 1.06f, Back + 0.18f, -0.9f, 1.42f, Back + 0.36f, Paint.Wood);
            mesh.Box(f, -1.11f, 1.18f, Back + 0.36f, -0.94f, 1.35f, Back + 0.365f, 0xEFE8D6, back: false);
            mesh.Box(f, -1.03f, 1.26f, Back + 0.365f, -1.02f, 1.33f, Back + 0.368f, 0x1C1D20, back: false);
            mesh.Box(f, -1.03f, 1.26f, Back + 0.365f, -0.97f, 1.27f, Back + 0.368f, 0x1C1D20, back: false);
            mesh.Box(f, 0.5f, 1f, Back + 0.15f, 0.85f, 1.2f, Back + 0.35f, 0x7A2F28);
            mesh.Box(f, 0.53f, 1.04f, Back + 0.35f, 0.68f, 1.16f, Back + 0.355f, 0xD8C9A2, back: false);
            mesh.Box(f, 0.72f, 1.07f, Back + 0.35f, 0.81f, 1.13f, Back + 0.36f, 0xB9BEC1, back: false);
            var scales = f.Moved(1.1f, 1f, Back + 0.27f);
            mesh.Turned(scales, 0xC8A24A, 10, false, new Ring(0f, 0.08f, 0.08f), new Ring(0.02f, 0.08f, 0.08f), new Ring(0.03f, 0.012f, 0.012f), new Ring(0.3f, 0.012f, 0.012f));
            mesh.Box(scales, -0.15f, 0.27f, -0.008f, 0.15f, 0.285f, 0.008f, 0xC8A24A);
            foreach (var x in new[] { -0.14f, 0.14f }) mesh.Turned(scales.Moved(x, 0.1f), 0xC8A24A, 8, false, new Ring(0f, 0.03f, 0.03f), new Ring(0.02f, 0.06f, 0.06f));
        });
    }

    /// <summary>A colour chart, a spray gun and a mug that was white once.</summary>
    private static void PaintDesk(MapMesh mesh, Frame f) => mesh.At(Detail.Near, () =>
    {
        var colors = new uint[] { 0xB8322A, 0xD98A2B, 0xE0C23C, 0x3F7A4A, 0x2F6FA8, 0x6B3F8A };
        mesh.Box(f, -1.15f, 1f, Back + 0.12f, -0.45f, 1.015f, Back + 0.46f, 0xF4F2EA);
        for (var i = 0; i < 6; i++) mesh.Box(f, -1.11f + i % 3 * 0.22f, 1.015f, Back + 0.15f + i / 3 * 0.15f, -0.93f + i % 3 * 0.22f, 1.02f, Back + 0.27f + i / 3 * 0.15f, colors[i]);
        mesh.Turned(f.Moved(0.75f, 1f, Back + 0.27f), 0xB9BEC1, 10, false, new Ring(0f, 0.06f, 0.06f), new Ring(0.14f, 0.06f, 0.06f), new Ring(0.16f, 0.03f, 0.03f), new Ring(0.2f, 0.03f, 0.03f));
        mesh.Box(f, 0.7f, 1.2f, Back + 0.24f, 0.96f, 1.26f, Back + 0.3f, 0x6E7478);
        mesh.Box(f, 0.9f, 1.05f, Back + 0.25f, 0.95f, 1.2f, Back + 0.29f, 0x6E7478);
        mesh.Turned(f.Moved(1.2f, 1f, Back + 0.3f), 0xD9D3C2, 10, false, new Ring(0f, 0.04f, 0.04f), new Ring(0.1f, 0.045f, 0.045f));
    });

    /// <summary>A folding table under a lamp, that can disappear in a minute.</summary>
    private static void Market(MapMesh mesh, Frame f)
    {
        const float half = 0.95f, back = 1.35f, front = 1.81f, top = 0.8f;
        mesh.Box(f, -half, top, back, half, top + 0.04f, front, 0x6E7478);
        mesh.Block(f.At(-half, 0f, front), f.At(half, 0f, front), f.At(half, top, front));
        mesh.Block(f.At(-half, 0f, front), f.At(half, top, front), f.At(-half, top, front));
        // For whoever walks: a full box, seen by nobody.
        var solid = new MapMesh();
        solid.Box(f, -half, 0f, back, half, top + 0.04f, front, 0, true);
        for (var i = 0; i < solid.Solid.Count; i += 3) mesh.Block(solid.Solid[i], solid.Solid[i + 1], solid.Solid[i + 2]);
        // A dark cloth down to the ground, with a piece of cardboard for a sign.
        mesh.Box(f, -half + 0.03f, 0.03f, front - 0.05f, half - 0.03f, top, front - 0.02f, 0x2A2C33);
        mesh.Print("shop market", f, 0.5f, 0.38f, -0.5f, 0.38f + 1f / Ads.SignShape, front + 0.005f);
        mesh.At(Detail.Near, () =>
        {
            foreach (var x in new[] { -half + 0.03f, half - 0.07f }) mesh.Box(f, x, 0f, back + 0.02f, x + 0.04f, top, back + 0.06f, Paint.Iron);
            // Boxes without a name, a gold bar, a camping lamp.
            mesh.Box(f, -0.85f, top + 0.04f, back + 0.08f, -0.5f, top + 0.26f, back + 0.36f, 0x8A6A48);
            mesh.Box(f, -0.8f, top + 0.26f, back + 0.1f, -0.55f, top + 0.4f, back + 0.32f, 0x7A5C3E);
            mesh.Box(f, -0.35f, top + 0.04f, back + 0.13f, -0.12f, top + 0.12f, back + 0.25f, 0xC09A2B);
            mesh.Box(f, 0.05f, top + 0.04f, back + 0.08f, 0.4f, top + 0.09f, back + 0.33f, 0x3D4A50);
            mesh.Turned(f.Moved(0.72f, top + 0.04f, back + 0.2f), Paint.Iron, 8, false, new Ring(0f, 0.08f, 0.08f), new Ring(0.05f, 0.08f, 0.08f));
            mesh.Turned(f.Moved(0.72f, top + 0.09f, back + 0.2f), Paint.LampGlass, 8, false, Surface.Lamp, new Ring(0f, 0.055f, 0.055f), new Ring(0.15f, 0.055f, 0.055f));
            mesh.Turned(f.Moved(0.72f, top + 0.24f, back + 0.2f), Paint.Iron, 8, false, new Ring(0f, 0.075f, 0.075f), new Ring(0.05f, 0.02f, 0.02f));
        });
        mesh.Light(f.At(0.72f, 1.25f, back + 0.23f));
        mesh.Place(Prop.Crate, f.At(1.55f, 0f, 0.42f), Angle(f) + 6f);
        mesh.Place(Prop.GarbageBag, f.At(2.25f, 0f, 0.4f), 40f);
    }

    private static float Angle(Frame f) => MathF.Atan2(f.Out.X, f.Out.Z) * 180f / MathF.PI;
}
